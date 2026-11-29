using UnityEngine;

namespace ReturnToEarth
{
    internal sealed class OutpostView : MonoBehaviour
    {
        private const float Pitch = 1.85f;
        private const int SegmentCount = 4;

        [SerializeField] private Transform[] stations, belts, carriers;
        [SerializeField] private Transform selection, lander;

        private SalvageEconomy economy;
        private Vector3[][] paths;

        public Transform Lander => lander;
        private static Vector3 Cell(int x, int z) => new Vector3((x - 2) * Pitch, 0, (z - 1.5f) * Pitch);

        public void Initialize(SalvageEconomy runEconomy)
        {
            economy = runEconomy;
            Debug.Assert(stations.Length == economy.Machines.Length &&
                belts.Length == economy.Belts.Length && carriers.Length == belts.Length, this);
            paths = new Vector3[belts.Length][];
            for (int i = 0; i < belts.Length; i++)
            {
                Debug.Assert(belts[i].childCount == SegmentCount, belts[i]);
                paths[i] = new Vector3[SegmentCount + 1];
            }
            Rebuild();
        }

        public void Rebuild()
        {
            for (int i = 0; i < stations.Length; i++)
            {
                Machine machine = economy.Machines[i];
                stations[i].gameObject.SetActive(machine.Installed);
                stations[i].localPosition = Cell(machine.X, machine.Z);
            }
            for (int i = 0; i < belts.Length; i++)
            {
                Belt belt = economy.Belts[i];
                belts[i].gameObject.SetActive(belt.Connected);
                carriers[i].gameObject.SetActive(false);
                if (!belt.Connected) continue;
                Vector3 a = stations[(int)belt.From].localPosition + Vector3.up * .09f;
                Vector3 b = stations[(int)belt.To].localPosition + Vector3.up * .09f;
                // Run long spans down the aisles so moving a machine cannot bury a belt under another one.
                float side = a.x < b.x ? 1 : -1, end = a.z < b.z ? -1 : 1;
                Vector3 p = a + Vector3.right * side * (Pitch * .5f - (i % 6) * .018f);
                Vector3 q = b + Vector3.forward * end * (Pitch * .5f - (i % 6) * .018f);
                Vector3[] path = paths[i];
                path[0] = a;
                path[1] = p;
                path[2] = new Vector3(p.x, a.y, q.z);
                path[3] = q;
                path[4] = b;
                for (int j = 1; j < path.Length; j++)
                {
                    Vector3 start = path[j - 1], finish = path[j], delta = finish - start;
                    Transform segment = belts[i].GetChild(j - 1);
                    bool visible = delta.sqrMagnitude >= .0001f;
                    segment.gameObject.SetActive(visible);
                    if (!visible) continue;
                    segment.localPosition = (start + finish) / 2;
                    segment.localRotation = Quaternion.LookRotation(delta);
                    segment.localScale = new Vector3(1, 1, delta.magnitude + .08f);
                }
            }
        }

        public void Animate(float dt, float sinceTick)
        {
            for (int i = 0; i < belts.Length; i++)
            {
                Belt belt = economy.Belts[i];
                bool moving = belt.Connected && belt.Amount > 0;
                carriers[i].gameObject.SetActive(moving);
                if (!moving) continue;
                float fraction = Mathf.Clamp01((belt.Elapsed + sinceTick) / belt.Duration);
                Vector3[] path = paths[i];
                float total = 0;
                for (int j = 1; j < path.Length; j++) total += Vector3.Distance(path[j-1], path[j]);
                float remaining = fraction * total;
                for (int j = 1; j < path.Length; j++)
                {
                    float length = Vector3.Distance(path[j-1], path[j]);
                    if (remaining <= length || j == path.Length - 1)
                    {
                        carriers[i].localPosition = Vector3.MoveTowards(path[j-1], path[j], remaining) + Vector3.up * .12f;
                        break;
                    }
                    remaining -= length;
                }
            }
        }

        public void Highlight(int x, int z)
        {
            selection.gameObject.SetActive(x >= 0);
            if (x >= 0) selection.localPosition = Cell(x, z);
        }

        public bool Pick(Camera camera, Vector2 mouse, out int x, out int z)
        {
            Ray ray = camera.ScreenPointToRay(mouse);
            if (Physics.Raycast(ray, out RaycastHit hit, 80))
            {
                for (int i = 0; i < stations.Length; i++)
                    if (hit.transform == stations[i])
                    {
                        x = economy.Machines[i].X; z = economy.Machines[i].Z;
                        return true;
                    }
            }
            x = z = -1;
            if (!new Plane(Vector3.up, Vector3.zero).Raycast(ray, out float distance)) return false;
            Vector3 point = ray.GetPoint(distance);
            x = Mathf.RoundToInt(point.x / Pitch + 2);
            z = Mathf.RoundToInt(point.z / Pitch + 1.5f);
            return x >= 0 && x < SalvageEconomy.Width && z >= 0 && z < SalvageEconomy.Depth;
        }
    }
}
