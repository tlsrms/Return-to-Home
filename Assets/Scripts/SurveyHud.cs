using System;
using UnityEngine;
using UnityEngine.UI;

namespace ReturnToHome
{
    [RequireComponent(typeof(Canvas),typeof(CanvasGroup))]
    public sealed class SurveyHud : MonoBehaviour
    {
        [Serializable]
        struct CompassMark
        {
            public RectTransform slot;
            public RawImage tick;
            public Text label;
        }

        [SerializeField] SurveyOperation operation;
        [SerializeField] Text funds, load, altitude, course;
        [SerializeField] Text[] captions;
        [SerializeField] RawImage[] cargoCells;
        [SerializeField] CompassMark[] compass;

        static readonly Color ScaleInk=new(.81f,.85f,.81f);
        static readonly Color WarmInk=new(.99f,.78f,.47f);
        static readonly Color EmptyCell=new(.22f,.28f,.28f);
        static readonly Color LoadInk=new(.44f,.79f,.73f);
        static readonly Color FullInk=new(.99f,.53f,.37f);
        static readonly string[] Directions={ "N","NE","E","SE","S","SW","W","NW" };
        const float TickDegrees=5f, PixelsPerDegree=3.9f;
        Canvas hud;
        CanvasGroup glass;
        Font captionFont, numericFont;
        float lastReading=-1;
        int lastTick=int.MinValue, lastCourse=-1;

        void Awake()
        {
            hud=GetComponent<Canvas>();
            glass=GetComponent<CanvasGroup>();
            captionFont=Font.CreateDynamicFontFromOSFont(new[]{"Malgun Gothic","Noto Sans CJK KR","Apple SD Gothic Neo","Arial"},18);
            numericFont=Font.CreateDynamicFontFromOSFont(new[]{"Consolas","Menlo","DejaVu Sans Mono","Arial"},26);
            if(captionFont)
                foreach(var caption in captions) caption.font=captionFont;
            if(numericFont)
            {
                funds.font=load.font=altitude.font=course.font=numericFont;
                foreach(var mark in compass) mark.label.font=numericFont;
            }
        }

        void OnDestroy()
        {
            if(captionFont) Destroy(captionFont);
            if(numericFont) Destroy(numericFont);
        }

        void LateUpdate()
        {
            bool visible=!operation.Ending;
            if(hud.enabled!=visible) hud.enabled=visible;
            if(!visible) return;
            glass.alpha=1-Mathf.Clamp01(operation.Blackout);
            Transform pilot=operation.pilot.transform;
            Vector3 radial=pilot.position-operation.planet.transform.position;
            Vector3 up=radial.sqrMagnitude>.01f?radial.normalized:pilot.up;
            Vector3 north=Vector3.ProjectOnPlane(operation.camp.forward,up);
            if(north.sqrMagnitude<.001f) north=Vector3.ProjectOnPlane(operation.camp.up,up);
            Vector3 facing=Vector3.ProjectOnPlane(pilot.forward,up);
            float heading=Mathf.Repeat(Vector3.SignedAngle(north,facing,up),360f);
            UpdateCompass(heading);

            float now=Time.unscaledTime;
            if(now-lastReading<.08f) return;
            double capacity=operation.extractor.CargoCapacity;
            double cargo=operation.extractor.CargoLoad;
            float fill=capacity>0?Mathf.Clamp01((float)(cargo/capacity)):0;
            funds.text=operation.UnlimitedResources?"∞":operation.Credits.ToString("N0");
            load.text=$"{cargo:N0} / {capacity:N0}";
            for(int i=0;i<cargoCells.Length;i++)
            {
                Color charge=i>=cargoCells.Length-2?FullInk:i>=cargoCells.Length-5?WarmInk:LoadInk;
                cargoCells[i].color=Color.Lerp(EmptyCell,charge,Mathf.Clamp01(fill*cargoCells.Length-i));
            }

            float height=radial.magnitude-RegolithField.SurfaceRadius(up);
            if(Mathf.Abs(height)<.05f) height=0;
            altitude.text=$"{height:0.0} m";
            lastReading=now;
        }

        void UpdateCompass(float heading)
        {
            int centerTick=Mathf.FloorToInt(heading/TickDegrees);
            int rounded=Mathf.RoundToInt(heading)%360;
            if(rounded!=lastCourse)
            {
                course.text=$"{rounded:000}°";
                lastCourse=rounded;
            }

            for(int i=0;i<compass.Length;i++)
            {
                CompassMark mark=compass[i];
                int tick=centerTick+i-compass.Length/2;
                float x=(tick*TickDegrees-heading)*PixelsPerDegree;
                mark.slot.anchoredPosition=new Vector2(x,0);
                int value=((tick%72+72)%72)*5;
                bool cardinal=value%45==0;
                bool major=value%15==0;
                float fade=1-Mathf.InverseLerp(152,197,Mathf.Abs(x));
                Color ink=cardinal && Mathf.Abs(x)<20?WarmInk:ScaleInk;
                ink.a=fade*(major?1:.58f);
                mark.tick.color=ink;
                if(centerTick!=lastTick)
                {
                    mark.tick.rectTransform.sizeDelta=new Vector2(cardinal?2:1,cardinal?11:major?7:4);
                    mark.label.enabled=cardinal;
                    if(cardinal) mark.label.text=Directions[value/45];
                }
                if(cardinal) mark.label.color=ink;
            }
            lastTick=centerTick;
        }
    }
}
