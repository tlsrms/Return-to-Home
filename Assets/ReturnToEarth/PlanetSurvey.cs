using System;
using UnityEngine;
using Random = System.Random;

namespace ReturnToEarth
{
    internal sealed class PlanetSurvey : MonoBehaviour
    {
        [SerializeField] private Transform world, operatorRoot, shadow, terrain;
        [SerializeField] private Transform leftBoot, rightBoot;
        [SerializeField] private Transform[] rigs, intakes, scouts, props;
        [SerializeField] private Mesh[] scrapMeshes;
        private int activeCount;
        private bool[] shaking;
        private readonly Vector3[] scoutCenters = new Vector3[4];
        private readonly int[] activeScouts = new int[4];
        private int scoutCount;
        private int[] ids;
        private Vector3[] rest;
        // 0 = on the surface, 1 = player intake, 2..5 = automated intake, -1 = emptied.
        private int[] owner;
        private float[] pull;
        private SalvageEconomy economy;
        private Gear gear;
        private float power, speed;
        private Vector3 facing;
        private float stridePhase, strideAngle;
        private float ground, elapsed, contactUntil;
        private static readonly Color[] Crust = {
            Color.white, new Color(1.20f, .98f, .79f), new Color(.79f, .84f, .98f),
            new Color(.83f, 1.12f, 1.20f), new Color(1.02f, .83f, 1.18f), new Color(.86f, 1.11f, 1.02f)
        };
        public SurveyLoad Load { get; private set; }
        public int ToolIndex { get; private set; }
        public float BatteryDuration { get; private set; }
        public float TimeLeft { get; private set; }
        public string Contact { get; private set; } = "";
        private static float SurfaceSize(Scrap scrap) => .26f + .15f * scrap.Weight;

        public void Depart(SalvageEconomy run, int trip)
        {
            economy = run;
            economy.BeginSurvey();
            Load = new SurveyLoad(run.Capacity);
            ToolIndex = run.Tool;
            gear = run.Gear;
            power = run.Power;
            speed = run.Speed;
            BatteryDuration = TimeLeft = run.Endurance;
            int planet = run.Planet;
            ground = Catalog.Radii[planet - 1];
            world.localPosition = Vector3.up * (11 - ground);
            terrain.localScale = Vector3.one * (ground / 11);
            var tint = new MaterialPropertyBlock();
            tint.SetVector("_SurveyTint", Crust[planet - 1]);
            terrain.GetComponent<MeshRenderer>().SetPropertyBlock(tint);
            facing = operatorRoot.forward;
            operatorRoot.localPosition = new Vector3(0, 11.04f + (ToolIndex == 3 ? .45f : 0), 0);
            shadow.localScale = new Vector3(.43f, 1, .49f) * (1 + .22f * ToolIndex);
            for (int i = 0; i < rigs.Length; i++) rigs[i].gameObject.SetActive(i == ToolIndex);
            activeCount = Catalog.Population[planet - 1];
            Debug.Assert(props.Length >= activeCount, this);
            ids = new int[activeCount];
            owner = new int[activeCount];
            shaking = new bool[activeCount];
            pull = new float[activeCount];
            rest = new Vector3[activeCount];
            var random = new Random(7813 + trip * 173 + planet * 41);
            var choices = new int[100];
            int weight = 0;
            for (int id = 0; id < Catalog.Scrap.Length; id++)
            {
                Scrap scrap = Catalog.Scrap[id];
                if (scrap.Tier != planet) continue;
                Array.Fill(choices, id, weight, scrap.Chance);
                weight += scrap.Chance;
            }
            Debug.Assert(weight == choices.Length && rigs.Length == Catalog.Tools.Length &&
                intakes.Length == rigs.Length && scouts.Length == Catalog.Collectors.Length, this);
            world.localRotation = Quaternion.AngleAxis(random.Next(360), Vector3.up);
            for (int i = 0; i < props.Length; i++)
            {
                props[i].gameObject.SetActive(i < activeCount);
                if (i >= activeCount) continue;
                ids[i] = choices[random.Next(choices.Length)];
                Scrap s = Catalog.Scrap[ids[i]];
                Transform p = props[i];
                Vector3 normal = p.localPosition.normalized;
                Mesh mesh = scrapMeshes[s.Mesh];
                float size = SurfaceSize(s);
                p.GetComponent<MeshFilter>().sharedMesh = mesh;
                p.localScale = Vector3.one * size;
                rest[i] = normal * (ground + .025f - mesh.bounds.min.y * size);
                p.localPosition = rest[i];
            }
            UpdateScouts();
        }

        public void Advance(Vector2 input, float dt)
        {
            TimeLeft = Mathf.Max(0, TimeLeft - dt);
            elapsed += dt;
            if (elapsed > contactUntil) Contact = "";
            Vector3 move = new Vector3(input.x, 0, input.y);
            if (move.sqrMagnitude > .0001f)
            {
                facing = move.normalized;
                operatorRoot.rotation = Quaternion.LookRotation(facing);
                Vector3 axis = Vector3.Cross(Vector3.up, facing);
                world.rotation = Quaternion.AngleAxis(-move.magnitude * speed * dt / ground * Mathf.Rad2Deg, axis) * world.rotation;
            }
            if (ToolIndex == 0)
            {
                stridePhase += move.magnitude * speed * dt * 3.1f;
                float stride = move.magnitude * Mathf.Sin(stridePhase) * 24;
                strideAngle = Mathf.MoveTowards(strideAngle, stride, dt * 360);
                leftBoot.localRotation = Quaternion.Euler(strideAngle, 0, 0);
                rightBoot.localRotation = Quaternion.Euler(-strideAngle, 0, 0);
            }
            Vector3 inlet = intakes[ToolIndex].position;
            UpdateScouts();
            Vector3 foot = world.InverseTransformPoint(Vector3.up * 11);
            Vector3 localFacing = world.InverseTransformDirection(facing);
            Vector3 localUp = world.InverseTransformDirection(Vector3.up);
            float halfAngle = Mathf.Cos(gear.Angle * .5f * Mathf.Deg2Rad);
            float rangeSquared = gear.Range * gear.Range;
            for (int i = 0; i < activeCount; i++)
            {
                if (owner[i] < 0) continue;
                Transform p = props[i];
                Scrap s = Catalog.Scrap[ids[i]];
                if (owner[i] == 0)
                {
                    Vector3 delta = rest[i] - foot;
                    Vector3 tangent = Vector3.ProjectOnPlane(delta, localUp);
                    bool inCone = delta.sqrMagnitude <= rangeSquared &&
                        (tangent.sqrMagnitude < .001f || Vector3.Dot(tangent.normalized, localFacing) >= halfAngle);
                    if (inCone && s.Power <= power && s.Weight + Load.Load <= Load.Capacity) owner[i] = 1;
                    else
                    {
                        if (inCone && s.Power > power)
                        {
                            shaking[i] = true;
                            p.localPosition = rest[i] + p.localRotation * Vector3.right * (.025f * Mathf.Sin(elapsed * 28 + i));
                            if (elapsed >= contactUntil) Contact = "흡입력 " + s.Power + " 필요";
                        }
                        else if (shaking[i]) { p.localPosition = rest[i]; shaking[i] = false; }
                        for (int k = 0; k < scoutCount; k++)
                        {
                            int b = activeScouts[k];
                            Gear bot = Catalog.Collectors[b];
                            if (s.Power > economy.AutomationPower(b)) continue;
                            if ((rest[i] - scoutCenters[b]).sqrMagnitude <= bot.Range * bot.Range) { owner[i] = 2 + b; break; }
                        }
                    }
                }
                if (owner[i] <= 0) continue;
                Vector3 target = owner[i] == 1 ? inlet : scouts[owner[i] - 2].position;
                pull[i] = Mathf.Min(1, pull[i] + dt * 3.3f);
                float travel = pull[i] * pull[i];
                Vector3 start = world.TransformPoint(rest[i]);
                Vector3 up = world.TransformDirection(rest[i].normalized);
                p.position = Vector3.Lerp(start, target, travel) + up * (.65f * travel * (1 - travel));
                p.localScale = Vector3.one * (SurfaceSize(s) * (1 - .86f * travel * travel));
                if (pull[i] < 1) continue;
                if (owner[i] == 1 && !Load.TryCollect(ids[i]))
                {
                    p.localPosition = rest[i];
                    p.localScale = Vector3.one * SurfaceSize(s);
                    pull[i] = 0;
                    owner[i] = 0;
                    continue;
                }
                if (owner[i] > 1) economy.AutoCollect(owner[i] - 2, ids[i]);
                else { Contact = s.Name + "  +1"; contactUntil = elapsed + .65f; }
                owner[i] = -1;
                p.gameObject.SetActive(false);
            }
        }

        private void UpdateScouts()
        {
            scoutCount = 0;
            for (int b = 0; b < scouts.Length; b++)
            {
                bool deployed = economy.Deployed[b] == economy.Planet;
                if (scouts[b].gameObject.activeSelf != deployed) scouts[b].gameObject.SetActive(deployed);
                if (!deployed) continue;
                activeScouts[scoutCount++] = b;
                float t = b * 1.7f + elapsed * Catalog.Collectors[b].Speed / ground;
                Vector3 n = new Vector3(Mathf.Sin(t), Mathf.Cos(t) * Mathf.Cos(t * .28f), Mathf.Cos(t) * Mathf.Sin(t * .28f)).normalized;
                float altitude = b >= 2 ? 1.3f : .18f;
                scoutCenters[b] = n * (ground + altitude);
                scouts[b].localPosition = scoutCenters[b];
                scouts[b].localRotation = Quaternion.FromToRotation(Vector3.up, n);
            }
        }
    }
}
