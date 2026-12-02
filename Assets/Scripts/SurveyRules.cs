using System;
using UnityEngine;
using UnityEngine.Serialization;

namespace ReturnToHome
{
    public enum Rig { Hand, Crawler, Truck, Airship }
    public enum Facility { Portal, Vacuum, Crawler, Sweeper, Refiner, Jetpack, Truck, Quarry, Separator, Crusher, Mill, Airship, Orbiter, Furnace, Launch, Column, Intake, Berth }

    [CreateAssetMenu(menuName = "Return to Home/Survey rules")]
    public sealed class SurveyRules : ScriptableObject
    {
        [Serializable] public struct Tool
        {
            public float radius, depth, reach, cargo, speed;
            public Tool(float r,float d,float range,float cap,float move)
            { radius=r; depth=d; reach=range; cargo=cap; speed=move; }
        }
        public Tool[] tools = { new(1.4f,.28f,9,65,5), new(7,2,18,1400,10),
            new(14,5,32,18000,13), new(28,10,80,150000,24) };
        public float coreRadius = 24;
        [Tooltip("Layer boundary radii before shortening the tutorial shell.")]
        public float[] referenceBoundaries = { 298, 217, 126 };
        [Min(0)] public float tutorialReduction = 60;
        public double LayerBottom(int layer,double originalSurface)
        {
            float reduction=Mathf.Clamp(tutorialReduction,0,RegolithField.Radius-referenceBoundaries[0]-1);
            // Two thirds of the removed shell thickness go to rock and one third to the deep layer.
            return layer switch {0=>originalSurface-RegolithField.Radius+referenceBoundaries[0]+reduction,
                1=>referenceBoundaries[1]+reduction/3,2=>referenceBoundaries[2],_=>coreRadius};
        }
        public float[] density = { 1, 1.5f, 2.2f, 3 };
        public float[] unitPrice = { 1, 2, 4, 8 };
        public float[] floorCost = { 0, 1200, 22000, 320000 };
        public float[] partsPerVolume = { .035f, .003f, .00024f, .00008f };
        public float beltRate = 32;
        public float upgradeCost = 70;
        public float floorSpacing = 10;
        [FormerlySerializedAs("deckRadius")]
        public float deckHalfWidth = 16;
        [Tooltip("에디터와 개발 빌드에서 조립 부품과 잔액을 무한으로 사용합니다.")]
        public bool debugUnlimitedResources;
        public enum Part { Bearing, Winding, Plate }
        [Serializable] public struct Recipe
        {
            public Facility facility;
            [Range(0,3)] public int layer;
            public Part part;
            [Min(1)] public int count;
            public Recipe(Facility f,int l,Part p,int n) {facility=f;layer=l;part=p;count=n;}
            public int Bin=>layer*3+(int)part;
        }
        public Recipe[] assembly = {
            new(Facility.Refiner,0,Part.Plate,2),new(Facility.Crawler,0,Part.Bearing,3),new(Facility.Sweeper,0,Part.Winding,4),
            new(Facility.Jetpack,0,Part.Winding,4),new(Facility.Truck,0,Part.Plate,7),new(Facility.Quarry,0,Part.Bearing,9),
            new(Facility.Separator,0,Part.Winding,5),new(Facility.Crusher,0,Part.Bearing,6),new(Facility.Mill,1,Part.Plate,3),
            new(Facility.Airship,1,Part.Winding,8),new(Facility.Orbiter,1,Part.Bearing,11),new(Facility.Furnace,1,Part.Plate,6) };
        public Recipe RecipeFor(Facility kind)=>Array.Find(assembly,r=>r.facility==kind);
        public static readonly string[] Parts={"베어링","코일","결합판"};
        static readonly string[] Labels={ "전송 포탈","휴대용 청소기","굴착차","로봇청소기","정제기","제트팩","트럭","굴착기 · 운송 드론","분리기","파쇄기","미분쇄기","비행선","궤도선","열분쇄기","내핵 발사 장치","중앙 기둥","공용 흡입구","출격 지점" };
        public static string Label(Facility f) => Labels[(int)f];
        public static readonly string[] Strata = { "표면층","암석층","심층","외핵","내핵" };
        public static readonly Color[] Stone = { new(.78f,.51f,.35f),new(.49f,.31f,.27f),new(.31f,.35f,.43f),new(.68f,.32f,.19f),new(.24f,.23f,.29f) };
    }

    public sealed class MineralLoad
    {
        public readonly double[] mass = new double[4];
        public double Total => mass[0]+mass[1]+mass[2]+mass[3];
        public void MoveTo(MineralLoad target,double limit)
        {
            double total=Total;
            if (total<=0 || limit<=0) return;
            double share=Math.Min(1,limit/total);
            for(int i=0;i<4;i++) { double amount=mass[i]*share; mass[i]-=amount; target.mass[i]+=amount; }
        }
    }
}
