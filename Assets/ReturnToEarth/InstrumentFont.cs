using UnityEngine;
using UnityEngine.UI;

namespace ReturnToEarth
{
    internal sealed class InstrumentFont : MonoBehaviour
    {
        private Font font;

        private void Awake()
        {
            // shortcut: Hangul depends on an installed system font, bundle a licensed font when targeting systems without one.
            font = Font.CreateDynamicFontFromOSFont(new[] { "Malgun Gothic", "Apple SD Gothic Neo", "Noto Sans CJK KR",
                "Noto Sans KR", "Droid Sans Fallback", "Arial" }, 18);
            if (font == null) return;
            foreach (Text label in GetComponentsInChildren<Text>(true)) label.font = font;
        }

        private void OnDestroy()
        {
            if (font != null) Destroy(font);
        }
    }
}
