using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace ReturnToHome
{
    public sealed class SurveyOperation : MonoBehaviour
    {
        public SurveyRules rules;
        public ExcavationPlanet planet;
        public SurveyPilot pilot;
        public SurveyExtractor extractor;
        public ReceivingHopper hopper;
        public Transform camp, receiverWorld, homeWorld, core, mast, eye;
        public Transform[] decks, inlets, berths, vehicles, lifts;
        public WorkStation[] stations;
        public MineFleet fleet;
        public Material parcelMaterial;
        public Mesh parcelMesh;
        public int Floor {get; private set;}
        public Rig ActiveRig {get; private set;}
        public bool Ending {get; private set;}
        public double Sold {get; private set;}
        public double Credits {get; private set;}
        public readonly MineralLoad queue=new();
        readonly int[] levels=new int[18], parts=new int[12];
        readonly double[] fragmentRoll=new double[4];
        readonly List<Parcel> spills=new();
        sealed class Parcel { public Transform model; public readonly MineralLoad load=new(); }
        readonly MineralLoad batch=new();
        readonly List<Vector3> route=new();
        readonly RaycastHit[] groundHits=new RaycastHit[12];
        float transit, launchTime, noticeUntil, fade;
        Vector3 startSite, coreOrigin, destination, mastRestScale;
        WorkStation focus;
        Rig selected;
        string notice;
        public int Level(Facility f)=>levels[(int)f];
        public Transform Inlet=>inlets[Floor];
        public Vector3 Berth=>berths[Floor].position;
        public bool NearInlet(Vector3 p)=>Vector3.Distance(p,Inlet.position)<(ActiveRig==Rig.Hand?5.3f:7.5f);
        public bool CanFly=>ActiveRig==Rig.Airship;
        public Transform portalField, engines, accessLine;
        [SerializeField] Transform columnFooting;
        public Transform[] launchFins;
        float ladderBottom;
        public float LadderTop=>decks[0].position.y+1.55f;
        int groundRevision=-1, servicedFloor=-1;
        MaterialPropertyBlock portalLight;
        Renderer aperture;
        public SurveyRules.Tool Tool=>rules.tools[(int)ActiveRig];
        static Facility RigStation(Rig rig)=>rig switch {Rig.Crawler=>Facility.Crawler,Rig.Truck=>Facility.Truck,Rig.Airship=>Facility.Airship,_=>Facility.Vacuum};
        public float Power=>Mathf.Pow(1.62f,Mathf.Max(0,Level(RigStation(ActiveRig))-1));
        public int Tech=>(int)ActiveRig;
        public bool UnlimitedResources=>rules.debugUnlimitedResources && (Application.isEditor || Debug.isDebugBuild);
        void Awake()
        {
            foreach(Facility f in new[]{Facility.Portal,Facility.Vacuum,Facility.Column,Facility.Intake,Facility.Berth,Facility.Launch}) levels[(int)f]=1;
            Refresh();
            startSite=camp.position; coreOrigin=core.position; mastRestScale=mast.localScale;
            for(int i=0;i<4;i++) fragmentRoll[i]=NextDeposit();
            portalLight=new MaterialPropertyBlock(); aperture=portalField.GetComponent<Renderer>();
            foreach(var rig in vehicles) rig.gameObject.SetActive(false);
            receiverWorld.gameObject.SetActive(false);
        }
        void Refresh()
        {
            for(int i=0;i<decks.Length;i++)
            {
                decks[i].gameObject.SetActive(i<=Floor);
                inlets[i].parent.gameObject.SetActive(i==Floor);
                berths[i].parent.gameObject.SetActive(i==Floor);
            }
            foreach(var s in stations) s.Show(Level(s.kind)>0);
            hopper.SetInlet(Inlet);
        }
        public void Discover(MineralLoad load,int tech)
        {
            for(int i=0;i<4 && i<=tech;i++) Award(i,load.mass[i]*rules.partsPerVolume[i]);
        }
        void Award(int i,double chances)
        {
            // Exponential thresholds keep the chance independent of cargo packet size.
            fragmentRoll[i]-=chances;
            while(fragmentRoll[i]<0) { parts[i*3+UnityEngine.Random.Range(0,3)]++; fragmentRoll[i]+=NextDeposit(); }
        }
        static double NextDeposit()=>-Math.Log(Math.Max(.0001,UnityEngine.Random.value))+.05;
        public void Drop(MineralLoad load,Vector3 at)
        {
            if(load.Total<.000001) return;
            Parcel closest=null;
            foreach(var p in spills) if(Vector3.Distance(p.model.position,at)<6) { closest=p; break; }
            if(closest==null)
            {
                var go=new GameObject("Loose ore");
                go.transform.SetParent(planet.transform,true);
                go.transform.position=planet.Surface(at)+(at-planet.transform.position).normalized*.32f;
                go.AddComponent<MeshFilter>().sharedMesh=parcelMesh; go.AddComponent<MeshRenderer>().sharedMaterial=parcelMaterial;
                closest=new Parcel{model=go.transform}; spills.Add(closest);
            }
            load.MoveTo(closest.load,double.MaxValue);
            closest.model.localScale=Vector3.one*Mathf.Clamp(.45f+(float)Math.Log(1+closest.load.Total)*.13f,.45f,2.2f);
        }
        public void Recover(Vector3 origin,Vector3 forward,float reach,MineralLoad hold,double space)
        {
            for(int i=spills.Count-1;i>=0 && space>0;i--)
            {
                var p=spills[i]; Vector3 d=p.model.position-origin;
                if(d.magnitude>reach || (d.magnitude>2 && Vector3.Dot(d.normalized,forward)<.90f)) continue;
                double before=p.load.Total; p.load.MoveTo(hold,space); space-=before-p.load.Total;
                if(p.load.Total<=.000001) { Destroy(p.model.gameObject); spills.RemoveAt(i); }
            }
        }
        public bool LooseOreNear(Vector3 from,out Vector3 site)
        {
            site=from;
            float shortest=float.MaxValue;
            foreach(var p in spills)
            {
                float distance=(p.model.position-from).sqrMagnitude;
                if(distance>=shortest) continue;
                shortest=distance; site=p.model.position;
            }
            return shortest<float.MaxValue;
        }
        public void Deliver(MineralLoad hold,double limit)=>hold.MoveTo(queue,limit);
        public void Notify(string value) { notice=value; noticeUntil=Time.time+2.2f; }
        public Vector3 QuarrySite {get; private set;}
        public bool QuarryPlaced {get; private set;}
        public bool Placing {get; private set;}
        public void Place(Vector3 world) { QuarrySite=world; QuarryPlaced=true; Placing=false; }
        void Update()
        {
            if(Ending) { LaunchFlight(); return; }
            MoveBatch();
            var keys=Keyboard.current;
            if(!pilot.HasControl || keys==null) { focus=null; return; }
            if(keys.rKey.wasPressedThisFrame && ActiveRig!=Rig.Hand)
            {
                Dismount();
                focus=null;
                return;
            }
            if(Placing && Mouse.current!=null && Mouse.current.rightButton.wasPressedThisFrame) Placing=false;
            if(ActiveRig!=Rig.Hand) { focus=null; return; }
            focus=Physics.Raycast(eye.position,eye.forward,out var hit,5,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore)
                ? hit.collider.GetComponentInParent<WorkStation>() : null;
            if(!focus) return;
            if(focus.kind==Facility.Berth && keys.qKey.wasPressedThisFrame)
            {
                for(int i=0;i<3;i++) { selected=(Rig)(1+((int)selected%3)); if(Level(RigStation(selected))>0) break; }
            }
            if(keys.eKey.wasPressedThisFrame) Use(focus);
            if(focus.kind==Facility.Column && keys.fKey.wasPressedThisFrame) Expand();
            if(focus.kind==Facility.Quarry && Level(Facility.Quarry)>0 && keys.fKey.wasPressedThisFrame)
            { Placing=true; Notify("굴착할 지면을 조준하고 클릭"); }
        }
        void LateUpdate()
        {
            if(!Ending && (groundRevision!=planet.Revision || servicedFloor!=Floor))
            {
                groundRevision=planet.Revision; servicedFloor=Floor;
                Vector3 top=accessLine.position;
                top.y=decks[Floor].position.y;
                float bottom=TerrainHeightBelow(top);
                ladderBottom=Mathf.Min(top.y,bottom)-.25f;
                accessLine.position=top;
                accessLine.localScale=new Vector3(1,top.y-ladderBottom,1);
                UpdateColumnFooting();
                foreach(var p in spills)
                {
                    var normal=(p.model.position-planet.transform.position).normalized;
                    p.model.position=planet.Surface(p.model.position)+normal*.32f;
                }
            }
            if(ActiveRig!=Rig.Hand && !Ending)
            {
                Transform rig=vehicles[(int)ActiveRig-1];
                rig.SetPositionAndRotation(pilot.transform.position-pilot.transform.up*SurveyPilot.RigSeatHeight,pilot.transform.rotation);
            }
        }
        void UpdateColumnFooting()
        {
            if(!columnFooting) return;
            Vector3 top=decks[Floor].position;
            float nextDeck=Floor+1<decks.Length?decks[Floor+1].position.y:top.y-rules.floorSpacing;
            float bottom=Mathf.Min(nextDeck-.8f,TerrainHeightBelow(top)-1.5f);
            columnFooting.position=top;
            columnFooting.localScale=new Vector3(1,top.y-bottom,1);
        }
        float TerrainHeightBelow(Vector3 top)
        {
            int count=Physics.RaycastNonAlloc(top,Vector3.down,groundHits,RegolithField.Radius*2,
                Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);
            float nearest=float.PositiveInfinity;
            for(int i=0;i<count;i++)
            {
                RaycastHit hit=groundHits[i];
                if(planet.IsTerrain(hit.collider)) nearest=Mathf.Min(nearest,hit.distance);
            }
            return float.IsPositiveInfinity(nearest)?planet.Surface(top).y:top.y-nearest;
        }
        void Use(WorkStation s)
        {
            var f=s.kind;
            if(f==Facility.Launch)
            {
                if(planet.Unfinished>0 || planet.InitialVolume-Sold>Math.Max(.001,planet.InitialVolume*1e-11))
                { Notify("채집 가능한 지형과 미전송 화물이 남아 있습니다"); return; }
                Ending=true; Dismount(); pilot.BeginFlight(camp); core.SetParent(camp,true);
                core.gameObject.SetActive(true); planet.gameObject.SetActive(false); engines.gameObject.SetActive(true);
                if(columnFooting) columnFooting.gameObject.SetActive(false);
                mast.gameObject.SetActive(true);
                destination=homeWorld.position; launchTime=0; return;
            }
            if(f==Facility.Intake) return;
            if(f==Facility.Berth)
            {
                if(selected==Rig.Hand || Level(RigStation(selected))==0) { Notify("전용 시설에서 장비를 먼저 조립하세요"); return; }
                ActiveRig=selected; vehicles[(int)selected-1].gameObject.SetActive(true);
                pilot.Relocate(Berth+Vector3.up*1.35f,selected==Rig.Crawler?berths[Floor].parent.rotation:null);
                return;
            }
            if(Level(f)==0)
            {
                var recipe=rules.RecipeFor(f);
                if(recipe.count<=0 || (!UnlimitedResources && parts[recipe.Bin]<recipe.count))
                {Notify("발굴 부품이 부족합니다");return;}
                if(!UnlimitedResources) parts[recipe.Bin]-=recipe.count;
                levels[(int)f]=1;
                if(f==Facility.Quarry) Placing=true;
                if(f==Facility.Crawler || f==Facility.Truck || f==Facility.Airship)
                    selected=f==Facility.Crawler?Rig.Crawler:f==Facility.Truck?Rig.Truck:Rig.Airship;
            }
            else
            {
                if(Level(f)>=Cap) {Notify("다음 기지 층에서 추가 강화가 열립니다");return;}
                double cost=Cost(f);
                if(!UnlimitedResources && Credits<cost) {Notify("판매 잔액이 부족합니다");return;}
                if(!UnlimitedResources) Credits-=cost;
                levels[(int)f]++;
            }
            Refresh();
        }
        int Cap=>3+Floor*3;
        double Cost(Facility f)=>Math.Ceiling(rules.upgradeCost*Math.Pow(2.65,Level(f)-1));
        void Expand()
        {
            if(Floor>=3) return;
            float cost=rules.floorCost[Floor+1];
            if(!UnlimitedResources && Credits<cost) {Notify("층 확장 비용이 부족합니다");return;}
            if(!planet.ClearForDeck(decks[Floor+1].position,rules.deckHalfWidth))
            {Notify("다음 기반이 들어갈 기둥 둘레의 지반을 더 파세요");return;}
            if(!UnlimitedResources) Credits-=cost;
            Floor++; Refresh(); Notify("B"+Floor+" 기반 고정 완료");
        }
        public void Dismount()
        {
            if(ActiveRig==Rig.Hand) return;
            ActiveRig=Rig.Hand;
        }
        public void Blink(float value)=>fade=value;
        public bool AtLadder(Vector3 p,float range=1.25f)
        {
            Vector3 offset=p-accessLine.position;
            return Mathf.Abs(offset.x)<range && Mathf.Abs(offset.z)<range
                && p.y>=ladderBottom-1.1f && p.y<=LadderTop+.1f;
        }
        public static Vector3 ConveyorJunction(Vector3 stationOffset)
        {
            return Mathf.Abs(stationOffset.x)>Mathf.Abs(stationOffset.z)
                ? Vector3.right*(Mathf.Sign(stationOffset.x)*11) : Vector3.forward*(Mathf.Sign(stationOffset.z)*11);
        }
        void AddConveyorRoute(Vector3 deck,Vector3 station,bool inbound=false)
        {
            Vector3 rise=Vector3.up*.45f;
            Vector3 junction=deck+ConveyorJunction(station-deck)+rise;
            route.Add((inbound?station:deck)+rise);
            route.Add(junction);
            route.Add((inbound?deck:station)+rise);
        }
        void MoveBatch()
        {
            if(batch.Total==0 && queue.Total>0)
            {
                int layer=Array.FindIndex(queue.mass,m=>m>0);
                double limit=rules.beltRate*Math.Pow(2.5,Level(Facility.Column)-1)*Math.Pow(1.45,Level(Facility.Portal)-1);
                batch.mass[layer]=Math.Min(queue.mass[layer],limit); queue.mass[layer]-=batch.mass[layer];
                route.Clear();
                route.Add(Inlet.position);
                AddConveyorRoute(decks[Floor].position,Inlet.parent.position,true);
                for(int floor=Floor;floor>=0;floor--)
                {
                    Vector3 deck=decks[floor].position;
                    route.Add(deck+Vector3.up*.45f);
                    foreach(var s in stations)
                        if(s.floor==floor && Level(s.kind)>0 && (s.kind==Processor(layer) || s.kind==Facility.Separator))
                        {
                            AddConveyorRoute(deck,s.transform.position);
                            AddConveyorRoute(deck,s.transform.position,true);
                        }
                }
                var portal=Array.Find(stations,s=>s.kind==Facility.Portal).transform;
                AddConveyorRoute(decks[0].position,portal.position);
                route.Add(portalField.position);
                transit=0; receiverWorld.gameObject.SetActive(true);
            }
            portalLight.SetFloat("_Flow",batch.Total>0?1:0); aperture.SetPropertyBlock(portalLight);
            if(batch.Total==0) return;
            transit+=Time.deltaTime;
            float path=Mathf.Clamp01(transit)* (route.Count-1);
            int i=Mathf.Min((int)path,route.Count-2);
            receiverWorld.position=Vector3.Lerp(route[i],route[i+1],path-i);
            if(transit<1) return;
            for(int k=0;k<4;k++)
            {
                double mass=batch.mass[k]; if(mass==0) continue;
                Credits+=mass*rules.unitPrice[k]*(1+.35*Level(Processor(k)));
                if(Level(Facility.Separator)>0) Award(k,mass*rules.partsPerVolume[k]*.24*Level(Facility.Separator));
                Sold+=mass; batch.mass[k]=0;
            }
            receiverWorld.gameObject.SetActive(false);
            homeWorld.localScale=Vector3.one*(float)Math.Pow(125+3*Sold/(4*Math.PI),1d/3);
        }
        static Facility Processor(int layer)=>layer switch {0=>Facility.Refiner,1=>Facility.Crusher,2=>Facility.Mill,_=>Facility.Furnace};
        void LaunchFlight()
        {
            launchTime+=Time.deltaTime;
            float extension=Mathf.Clamp01(launchTime/2.5f);
            mast.localScale=new Vector3(mastRestScale.x,
                Mathf.Lerp(mastRestScale.y,(RegolithField.Radius-rules.coreRadius)/2,extension),mastRestScale.z);
            for(int i=0;i<launchFins.Length;i++) launchFins[i].localRotation=Quaternion.Euler(Mathf.Lerp(0,54,extension),i*90+45,0);
            if(launchTime<2.5f) return;
            engines.localScale=Vector3.one*Mathf.Lerp(.15f,1,Mathf.Clamp01(launchTime-2.5f));
            float t=Mathf.SmoothStep(0,1,Mathf.Clamp01((launchTime-2.5f)/10));
            camp.position=Vector3.Lerp(startSite,destination+(startSite-coreOrigin),t);
            Vector3 center=Vector3.Lerp(camp.position,core.position,t*.78f);
            pilot.transform.position=center+new Vector3(1,.29f,.73f)*Mathf.Lerp(45,550,t);
            pilot.transform.LookAt(center);
            if(t>=1 && core.gameObject.activeSelf)
            {
                core.gameObject.SetActive(false);
                double radius=homeWorld.localScale.x;
                homeWorld.localScale=Vector3.one*(float)Math.Pow(radius*radius*radius+Math.Pow(rules.coreRadius,3),1d/3);
            }
        }
        public float Blackout=>fade;
        public bool Arrived=>Ending && launchTime>=12.5f;
        public string Readout=>Time.time<noticeUntil?notice:Placing?"굴착 위치 지정  ·  클릭     취소  ·  우클릭":
            focus && ActiveRig==Rig.Hand?Prompt(focus):ActiveRig!=Rig.Hand?"R  하차":
            AtLadder(pilot.transform.position,2.15f)?"사다리   ·   Space 오르기   ·   Ctrl 내려가기":null;
        string Prompt(WorkStation s)
        {
            var f=s.kind; string name=SurveyRules.Label(f);
            if(f==Facility.Intake) return $"하역 대기  {queue.Total:N0} m³";
            if(f==Facility.Launch) return $"전송  {100*Sold/Math.Max(1,planet.InitialVolume):F2}%     ·     E  내핵 고정";
            if(f==Facility.Berth) return selected==Rig.Hand || Level(RigStation(selected))==0?"출격 지점  ·  등록 장비 없음":"Q  장비 선택     ·     E  "+SurveyRules.Label(RigStation(selected))+" 탑승";
            if(Level(f)==0)
            {
                var r=rules.RecipeFor(f);
                if(UnlimitedResources) return $"{name}     E  조립     부품 무한";
                return $"{name}     E  조립     {SurveyRules.Strata[r.layer]} {SurveyRules.Parts[(int)r.part]}  {parts[r.Bin]}/{r.count}";
            }
            string label=Level(f)<Cap?$"{name}  {Level(f)}     E  강화 {Cost(f):N0}":name+"  ·  현재 단계 최대";
            if(f==Facility.Portal) label+=Sold<1?"\n지구 발주서   /   의뢰인의 연인에게 행성 한 개 인도":$"\n목적지 누적 전송   {Sold:N0} m³";
            if(f==Facility.Column && Floor<3) label+=$"\nF  B{Floor+1} 확장   {rules.floorCost[Floor+1]:N0}";
            if(f==Facility.Quarry) label+="\nF  굴착 위치 지정";
            return label;
        }
    }
}
