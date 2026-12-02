using UnityEngine;
using UnityEngine.InputSystem;

namespace ReturnToHome
{
    public sealed class SurveyExtractor : MonoBehaviour
    {
        [SerializeField] SurveyPilot pilot;
        public SurveyOperation operation;
        [SerializeField] Transform eye, tool, nozzle, cargoGauge, bearing, brushMark;
        [SerializeField] Transform crawlerCutter, crawlerCargoGauge;
        [SerializeField] ExcavationPlanet planet;
        [SerializeField] ReceivingHopper hopper;
        [SerializeField] AudioSource motor;
        [SerializeField] ParticleSystem grains;
        readonly MineralLoad[] holds={new(),new(),new(),new()};
        readonly MineralLoad cut=new();
        const float Pulse = .10f;
        readonly ParticleSystem.Particle[] particles = new ParticleSystem.Particle[96];
        Vector3 restPosition, destination;
        float nextPulse, motorLevel, unloadGrains;
        bool unloading;
        public double CargoLoad=>holds[(int)operation.ActiveRig].Total;
        public double CargoCapacity=>operation.Tool.cargo*operation.Power;

        void Awake()
        {
            restPosition = tool.localPosition;
            destination = nozzle.position;
            grains.Play();
        }

        void Update()
        {
            float dt = Time.deltaTime;
            if(operation.Ending) { motor.Stop(); brushMark.gameObject.SetActive(false); return; }
            var gear=operation.Tool;
            var hold=holds[(int)operation.ActiveRig];
            float power=operation.Power;
            double capacity=gear.cargo*power;
            float reach=gear.reach*Mathf.Pow(power,.22f);
            float brushRadius=gear.radius*Mathf.Pow(power,.32f);
            bool crawler=operation.ActiveRig==Rig.Crawler;
            bool placing=operation.Placing;
            var mouse=Mouse.current;
            Vector3 origin=eye.position;
            Vector3 direction=eye.forward;
            Vector3 intake=nozzle.position;
            if(crawler && crawlerCutter)
            {
                Transform driver=pilot.transform;
                intake=driver.TransformPoint(crawlerCutter.localPosition-Vector3.up*SurveyPilot.RigSeatHeight);
                if(!placing)
                {
                    origin=intake;
                    direction=driver.rotation*crawlerCutter.localRotation*Vector3.forward;
                }
            }
            if(tool.gameObject.activeSelf==crawler) tool.gameObject.SetActive(!crawler);
            bool receiving = operation.NearInlet(pilot.transform.position);
            bool firing=pilot.HasControl && !receiving && (crawler && !placing || mouse!=null && mouse.leftButton.isPressed);
            bool aimed = Physics.Raycast(origin,direction,out RaycastHit hit,reach,
                Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore) && planet.IsTerrain(hit.collider);
            brushMark.gameObject.SetActive(aimed && pilot.HasControl);
            if (aimed)
            {
                brushMark.SetPositionAndRotation(hit.point + hit.normal * .035f, Quaternion.FromToRotation(Vector3.up,hit.normal));
                brushMark.localScale=Vector3.one*Mathf.Sqrt(brushRadius/operation.rules.tools[0].radius);
            }

            if(placing && aimed && firing && mouse!=null && mouse.leftButton.wasPressedThisFrame)
            { operation.Place(hit.point); nextPulse=Time.time+.4f; }
            if(firing && !placing) operation.Recover(origin,direction,reach,hold,capacity-hold.Total);
            if (firing && aimed && !placing && Time.time >= nextPulse)
            {
                nextPulse = Time.time + (operation.ActiveRig==Rig.Hand?.065f:Pulse);
                int layer=planet.LayerAt(hit.point);
                Plane? frontLimit=crawler && crawlerCutter?new Plane(pilot.transform.forward,intake):null;
                double taken=planet.Cut(hit.point,brushRadius,gear.depth*power,3,cut,frontLimit:frontLimit);
                operation.Discover(cut,operation.Tech);
                cut.MoveTo(hold,capacity-hold.Total);
                operation.Drop(cut,hit.point);
                if (taken > .001f)
                {
                    SetFlow(false);
                    Emit(hit.point + hit.normal * .1f, layer==0?5:14,SurveyRules.Stone[layer],layer==0?.14f:.042f);
                }
            }
            bool transferring = receiving && hold.Total > 0;
            if (transferring)
            {
                float moved = hopper.Receive((float)hold.Total,dt,Mathf.Max(1,(float)capacity/65));
                operation.Deliver(hold,moved);
                SetFlow(true);
                unloadGrains += moved * 4;
                int count = Mathf.FloorToInt(unloadGrains);
                if (count > 0) { Emit(intake,count,new Color(.74f,.52f,.38f)); unloadGrains -= count; }
            }
            destination = unloading ? hopper.Inlet.position : intake;
            PullGrains(dt);
            motorLevel = Mathf.MoveTowards(motorLevel, transferring || (firing && (!crawler || aimed)) ? 1 : 0, dt * 5);
            motor.volume = motorLevel * .26f;
            motor.pitch = Mathf.Lerp(.78f,unloading ? .92f : 1.08f,motorLevel);
            if (motorLevel > 0 && !motor.isPlaying) motor.Play();
            else if (motorLevel <= 0 && motor.isPlaying) motor.Stop();
            tool.localPosition = restPosition + new Vector3(0,Mathf.Sin(Time.time * 2.1f) * .0016f,
                -motorLevel * (.009f + .0016f * Mathf.Sin(Time.time * 47)));
            float fill=Mathf.Clamp((float)(hold.Total/capacity),.008f,1);
            Transform gauge=crawler && crawlerCargoGauge?crawlerCargoGauge:cargoGauge;
            gauge.localScale=new Vector3(fill,1,1);
            var target=hopper.Inlet.position;
            if(planet.Unfinished==0 && hold.Total<.001 && operation.LooseOreNear(bearing.position,out var ore)) target=ore;
            Vector3 home = bearing.parent.InverseTransformDirection(target - bearing.position);
            bearing.localRotation = Quaternion.Euler(0,Mathf.Atan2(home.x,home.z) * Mathf.Rad2Deg,0);
        }

        void SetFlow(bool toHopper)
        {
            if (unloading == toHopper) return;
            grains.Clear();
            unloading = toHopper;
        }

        void Emit(Vector3 source, int count, Color color,float size=.085f)
        {
            for (int i = 0; i < count; i++)
            {
                var grain = new ParticleSystem.EmitParams {
                    position = source + Random.insideUnitSphere * (unloading ? .025f : .25f),
                    velocity = Random.insideUnitSphere * .8f,
                    startSize = Random.Range(size*.35f,size),
                    startLifetime = .85f, startColor = Color.Lerp(color,Color.white,Random.value * .26f),
                    rotation3D = Random.insideUnitSphere * 170
                };
                grains.Emit(grain,1);
            }
        }

        void PullGrains(float dt)
        {
            int count = grains.GetParticles(particles);
            for (int i = 0; i < count; i++)
            {
                Vector3 delta = destination - particles[i].position;
                float distance = delta.magnitude;
                if (distance < .12f) { particles[i].remainingLifetime = 0; continue; }
                float age = particles[i].startLifetime - particles[i].remainingLifetime;
                float rate = Mathf.Min(1,dt * (4 + 32 * age));
                particles[i].position += delta * rate;
            }
            grains.SetParticles(particles,count);
        }
    }
}
