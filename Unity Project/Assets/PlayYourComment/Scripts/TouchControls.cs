using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace PlayYourComment
{
    /// <summary>
    /// Phone controls: a joystick that appears wherever your thumb lands on the left half of the
    /// screen, and the right half turns finger drags into looking around.
    /// </summary>
    public class TouchControls : MonoBehaviour
    {
        public VirtualJoystick Joystick { get; private set; }
        public TouchLookPad LookPad { get; private set; }

        public static TouchControls Create()
        {
            EnsureEventSystem();

            var canvasGo = new GameObject("Touch Controls", typeof(RectTransform));
            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 10;
            var scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1080f, 1920f);
            scaler.matchWidthOrHeight = 0.5f;
            canvasGo.AddComponent<GraphicRaycaster>();
            var controls = canvasGo.AddComponent<TouchControls>();

            // Right half: look around.
            var look = Zone("Look Area", canvasGo.transform, new Vector2(0.5f, 0f), new Vector2(1f, 1f));
            controls.LookPad = look.gameObject.AddComponent<TouchLookPad>();

            // Left half: the joystick (resting low on the left until you touch).
            var zone = Zone("Joystick Area", canvasGo.transform, new Vector2(0f, 0f), new Vector2(0.5f, 1f));
            var circle = CircleSprite();

            var baseGo = new GameObject("Joystick", typeof(RectTransform), typeof(CanvasGroup));
            var baseRect = (RectTransform)baseGo.transform;
            baseRect.SetParent(zone, false);
            baseRect.anchorMin = baseRect.anchorMax = Vector2.zero;
            baseRect.sizeDelta = new Vector2(260f, 260f);
            baseRect.anchoredPosition = new Vector2(240f, 330f);
            var ring = baseGo.AddComponent<Image>();
            ring.sprite = circle;
            ring.color = new Color(1f, 1f, 1f, 0.22f);
            ring.raycastTarget = false;

            var knobGo = new GameObject("Knob", typeof(RectTransform));
            var knob = (RectTransform)knobGo.transform;
            knob.SetParent(baseRect, false);
            knob.sizeDelta = new Vector2(120f, 120f);
            var knobImage = knobGo.AddComponent<Image>();
            knobImage.sprite = circle;
            knobImage.color = new Color(1f, 1f, 1f, 0.7f);
            knobImage.raycastTarget = false;

            controls.Joystick = zone.gameObject.AddComponent<VirtualJoystick>();
            controls.Joystick.baseRect = baseRect;
            controls.Joystick.knob = knob;
            controls.Joystick.radius = 110f;
            return controls;
        }

        // An invisible area of the screen that receives touches.
        static RectTransform Zone(string name, Transform parent, Vector2 min, Vector2 max)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var rect = (RectTransform)go.transform;
            rect.SetParent(parent, false);
            rect.anchorMin = min;
            rect.anchorMax = max;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            var hit = go.AddComponent<Image>();
            hit.color = new Color(0f, 0f, 0f, 0f);
            return rect;
        }

        static void EnsureEventSystem()
        {
            if (EventSystem.current != null) return;
            var go = new GameObject("Event System");
            go.AddComponent<EventSystem>();
            var module = go.AddComponent<InputSystemUIInputModule>();
            module.AssignDefaultActions();
        }

        // A smooth white disc (soft edge), made once.
        static Sprite s_Circle;
        static Sprite CircleSprite()
        {
            if (s_Circle != null) return s_Circle;
            const int n = 128;
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { name = "Circle", wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[n * n];
            float r = n / 2f;
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(r, r));
                    byte a = (byte)(Mathf.Clamp01(r - d) * 255f);
                    px[y * n + x] = new Color32(255, 255, 255, a);
                }
            tex.SetPixels32(px);
            tex.Apply(false, true);
            s_Circle = Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 100f);
            return s_Circle;
        }
    }
}
