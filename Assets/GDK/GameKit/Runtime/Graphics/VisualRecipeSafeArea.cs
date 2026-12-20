using UnityEngine;

namespace Ghomash.GameKit.Visual
{
    // Direct child of screen-space overlay canvas only. Portrait slots remain authored layout, not responsive redesign.
    [RequireComponent(typeof(RectTransform))]
    public sealed class VisualRecipeSafeArea : MonoBehaviour
    {
        Rect previous; int width,height;
        void OnEnable(){width=-1;Apply();}
        void LateUpdate(){Apply();}
        void Apply()
        {
            if(Screen.width<=0 || Screen.height<=0) return;
            Rect area=Screen.safeArea;
            if(previous==area && width==Screen.width && height==Screen.height) return;
            previous=area;width=Screen.width;height=Screen.height;
            RectTransform r=(RectTransform)transform;
            r.anchorMin=new Vector2(area.xMin/width,area.yMin/height);
            r.anchorMax=new Vector2(area.xMax/width,area.yMax/height);
            r.offsetMin=Vector2.zero;r.offsetMax=Vector2.zero;
        }
    }
}
