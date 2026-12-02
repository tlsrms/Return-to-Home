using System;
using UnityEngine;

namespace ReturnToHome
{
    public sealed class MineFleet : MonoBehaviour
    {
        public SurveyOperation operation;
        public Transform drill, drone, ship, bit, impeller;
        readonly MineralLoad hopper=new(), freight=new(), orbital=new(), yield=new();
        Vector3 orbitAxis=new Vector3(.24f,1,.36f).normalized, orbitDirection=Vector3.forward;
        float tick;
        bool hauling, landing, targeted;

        void Update()
        {
            if(operation.Ending) return;
            float dt=Time.deltaTime;
            bool pulse=Time.time>=tick;
            if(pulse) tick=Time.time+.36f;
            int level=operation.Level(Facility.Quarry);
            bool deployed=level>0 && operation.QuarryPlaced;
            drill.gameObject.SetActive(deployed); drone.gameObject.SetActive(deployed);
            if(deployed) Quarry(level,dt,pulse);
            level=operation.Level(Facility.Orbiter);
            ship.gameObject.SetActive(level>0);
            if(level>0) Orbit(level,dt,pulse);
        }
        ExcavationPlanet Planet=>operation.planet;
        Vector3 Dock=>operation.Inlet.position;
        Vector3 Up(Vector3 p)=>(p-Planet.transform.position).normalized;
        void Sample(Vector3 site,int layer,int equipment,float brush,float depth,double space,MineralLoad dest)
        {
            Planet.Cut(site,brush,depth,layer,yield,space);
            operation.Discover(yield,equipment); yield.MoveTo(dest,double.MaxValue);
        }
        bool Travel(Transform unit,Vector3 goal,float speed,float above,bool flying)
        {
            var center=Planet.transform.position;
            var up=Up(unit.position);
            var dir=Up(goal);
            float angular=Vector3.Angle(up,dir)*Mathf.Deg2Rad;
            var step=Vector3.RotateTowards(up,dir,speed*Time.deltaTime/Mathf.Max(24,(unit.position-center).magnitude),0);
            var ground=Planet.Surface(center+step*RegolithField.Radius);
            bool near=angular<.05f;
            Vector3 target=flying?center+step*(Mathf.Max((ground-center).magnitude+above,near?(goal-center).magnitude:RegolithField.Radius+above)):ground+step*above;
            if(near) target=goal;
            Vector3 movement=target-unit.position;
            unit.position=Vector3.MoveTowards(unit.position,target,Time.deltaTime*speed);
            var heading=Vector3.ProjectOnPlane(movement,step);
            if(heading.sqrMagnitude>.001f) unit.rotation=Quaternion.LookRotation(heading,step);
            return Vector3.Distance(unit.position,goal)<1.2f;
        }
        void Quarry(int level,float dt,bool pulse)
        {
            Vector3 site=Planet.Surface(operation.QuarrySite), up=Up(site);
            drill.position=site; drill.rotation=Quaternion.FromToRotation(Vector3.up,up);
            double cap=1600*Math.Pow(1.85,level-1);
            if(pulse && hopper.Total<cap && Planet.LayerAt(site)<4)
                Sample(site,3,1,8+level*1.1f,2*level,cap-hopper.Total,hopper);
            bit.Rotate(Vector3.up,dt*85,Space.Self);
            impeller.Rotate(Vector3.up,dt*300,Space.Self);
            if(hauling)
            {
                if(Travel(drone,Dock+Vector3.up,21+level,14,true))
                {operation.Deliver(freight,cap);hauling=false;}
            }
            else if(Travel(drone,site+up*2.7f,21+level,14,true) && hopper.Total>0 && (hopper.Total>=cap*.22 || Planet.LayerAt(site)==4))
            { hopper.MoveTo(freight,cap); hauling=true; }
        }
        void Orbit(int level,float dt,bool pulse)
        {
            double cap=180000*Math.Pow(1.8,level-1);
            if(landing)
            {
                if(Travel(ship,Dock+Vector3.up*3,95+level*6,65,true))
                {operation.Deliver(orbital,cap); landing=false; orbitAxis=Quaternion.AngleAxis(23,Vector3.forward)*orbitAxis;}
                return;
            }
            if(!targeted) orbitDirection=Quaternion.AngleAxis(dt*(3+level*.4f),orbitAxis)*orbitDirection;
            Vector3 center=Planet.transform.position;
            Vector3 goal=center+orbitDirection*(RegolithField.Radius+54);
            ship.position=Vector3.MoveTowards(ship.position,goal,(95+level*6)*dt);
            ship.rotation=Quaternion.LookRotation(Vector3.Cross(orbitAxis,orbitDirection),orbitDirection);
            if(!pulse || Vector3.Distance(ship.position,goal)>18) return;
            Vector3 site=Planet.Surface(goal);
            if(Planet.Unfinished==0)
            {
                if(operation.LooseOreNear(site,out var loose))
                {
                    if(Vector3.Distance(loose,site)>18) {orbitDirection=Up(loose);targeted=true;return;}
                    operation.Recover(site,(loose-site).normalized,22,orbital,cap-orbital.Total);
                    if(orbital.Total<cap-.001 && operation.LooseOreNear(site,out loose)) {orbitDirection=Up(loose);targeted=true;return;}
                }
                landing=orbital.Total>0;return;
            }
            if(Planet.LayerAt(site)==4)
            {
                if(!Planet.WorkPoint(site,60,3,out site)) {landing=orbital.Total>0;return;}
                orbitDirection=Up(site); targeted=true; return;
            }
            Sample(site,3,3,18+level*3,5*level,cap-orbital.Total,orbital);
            if(targeted && Planet.LayerAt(site)==4) targeted=false;
            if(cap-orbital.Total<.001 || Planet.Unfinished==0) landing=true;
        }
    }
}
