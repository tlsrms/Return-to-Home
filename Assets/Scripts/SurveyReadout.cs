using UnityEngine;

namespace ReturnToHome
{
    [RequireComponent(typeof(SurveyOperation))]
    public sealed class SurveyReadout : MonoBehaviour
    {
        SurveyOperation operation;
        Font font;
        GUIStyle caption;
        static readonly Color ink=new(.96f,.92f,.82f);

        void Awake()
        {
            operation=GetComponent<SurveyOperation>();
            font=Font.CreateDynamicFontFromOSFont(new[]{"Malgun Gothic","Noto Sans CJK KR","Apple SD Gothic Neo","Arial"},18);
        }
        void OnGUI()
        {
            if(Event.current.type!=EventType.Repaint) return;
            caption??=new GUIStyle(GUI.skin.label){font=font,fontSize=15,alignment=TextAnchor.MiddleCenter};
            float scale=Mathf.Clamp(Screen.height/850f,.8f,1.65f);
            float w=Screen.width/scale,h=Screen.height/scale;
            var previous=GUI.matrix;
            GUI.matrix=Matrix4x4.Scale(new Vector3(scale,scale,1));
            if(!operation.Ending)
            {
                GUI.color=new Color(.97f,.89f,.74f,.8f);
                GUI.DrawTexture(new Rect(w/2-1,h/2-1,2,2),Texture2D.whiteTexture);GUI.color=Color.white;
                Line(w,h*.76f,operation.Readout);
            }
            else if(operation.Arrived) Line(w,h*.48f,"행성 인도 완료");
            if(operation.Blackout>0)
            {
                GUI.color=new Color(.025f,.021f,.026f,operation.Blackout);
                GUI.DrawTexture(new Rect(0,0,w,h),Texture2D.whiteTexture); GUI.color=Color.white;
            }
            GUI.matrix=previous;
        }
        void Line(float w,float y,string value)
        {
            if(string.IsNullOrEmpty(value)) return;
            var rect=new Rect(8,y,w-16,54);
            rect.y++;caption.normal.textColor=Color.black; GUI.Label(rect,value,caption);
            rect.y--;caption.normal.textColor=ink;GUI.Label(rect,value,caption);
        }
    }
}
