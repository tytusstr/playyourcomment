using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace PlayYourComment
{
    /// <summary>
    /// Phone controls: a joystick that appears wherever your thumb lands on the left half of the
    /// screen, the right half turns finger drags into looking around, and a small button on the
    /// right jumps, and the one above it sprints: tap it, and you sprint while your thumb is on
    /// the joystick; let go of the joystick and it switches off again.
    /// </summary>
    public class TouchControls : MonoBehaviour
    {
        public VirtualJoystick Joystick { get; private set; }
        public TouchLookPad LookPad { get; private set; }
        bool m_Jump;

        /// <summary>True once after the jump button is pressed.</summary>
        public bool TakeJump() { bool j = m_Jump; m_Jump = false; return j; }
        /// <summary>True while a finger is on the jump button (keeps jumping).</summary>
        public bool JumpHeld => m_JumpFingers > 0;
        int m_JumpFingers;
        /// <summary>True while sprinting: the sprint button was tapped and your thumb is on the joystick.</summary>
        public bool Sprinting => m_SprintArmed && Joystick != null && Joystick.Held;
        bool m_SprintArmed, m_SprintStarted;
        Image m_SprintBack;

        // Where the buttons sit (heights from the bottom). The joystick's bottom is level with the
        // jump button's bottom; held sideways everything sits a little lower (the screen is short).
        RectTransform m_JumpRect, m_SprintRect;
        bool? m_Sideways;

        void Layout()
        {
            bool sideways = Screen.width > Screen.height;
            if (m_Sideways == sideways) return;
            m_Sideways = sideways;
            float jump = sideways ? 300f : 400f;                    // jump button's centre (150 tall)
            m_JumpRect.anchoredPosition = new Vector2(-200f, jump);
            m_SprintRect.anchoredPosition = new Vector2(-200f, jump + 185f);
            Joystick.SetRest(new Vector2(240f, jump - 75f + 130f));  // joystick 260 tall: same bottom as jump
        }

        void Update()
        {
            Layout();
            // Sprinting ends when your thumb leaves the joystick (tap the button again to sprint again).
            if (!m_SprintArmed) return;
            if (Joystick.Held) m_SprintStarted = true;
            else if (m_SprintStarted) SetSprint(false);
        }

        /// <summary>In the car: no jump or sprint (the stick drives and steers).</summary>
        public void SetDriving(bool driving)
        {
            m_JumpRect.gameObject.SetActive(!driving);
            m_SprintRect.gameObject.SetActive(!driving);
            if (driving) { SetSprint(false); m_JumpFingers = 0; m_Jump = false; }
        }

        void SetSprint(bool on)
        {
            m_SprintArmed = on;
            m_SprintStarted = on && Joystick.Held;
            m_SprintBack.color = new Color(1f, 1f, 1f, on ? 0.5f : 0.22f);
        }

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
            baseRect.anchoredPosition = new Vector2(240f, 455f); // (placed by Layout)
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

            // Bottom right: the jump button (on top of the look area, so it takes its own touches).
            var jumpGo = new GameObject("Jump", typeof(RectTransform));
            var jumpRect = (RectTransform)jumpGo.transform;
            jumpRect.SetParent(canvasGo.transform, false);
            jumpRect.anchorMin = jumpRect.anchorMax = new Vector2(1f, 0f);
            jumpRect.sizeDelta = new Vector2(150f, 150f);
            controls.m_JumpRect = jumpRect;
            var jumpBack = jumpGo.AddComponent<Image>();
            jumpBack.sprite = circle;
            jumpBack.color = new Color(1f, 1f, 1f, 0.22f);
            var arrowGo = new GameObject("Arrow", typeof(RectTransform));
            var arrow = (RectTransform)arrowGo.transform;
            arrow.SetParent(jumpRect, false);
            arrow.sizeDelta = new Vector2(70f, 70f);
            var arrowImage = arrowGo.AddComponent<Image>();
            arrowImage.sprite = ChevronSprite();
            arrowImage.color = new Color(1f, 1f, 1f, 0.85f);
            arrowImage.raycastTarget = false;
            jumpGo.AddComponent<JumpButton>().controls = controls;

            // Above it: sprint (brighter while waiting for, or on, the joystick).
            var sprintGo = new GameObject("Sprint", typeof(RectTransform));
            var sprintRect = (RectTransform)sprintGo.transform;
            sprintRect.SetParent(canvasGo.transform, false);
            sprintRect.anchorMin = sprintRect.anchorMax = new Vector2(1f, 0f);
            sprintRect.sizeDelta = new Vector2(150f, 150f);
            controls.m_SprintRect = sprintRect;
            controls.m_SprintBack = sprintGo.AddComponent<Image>();
            controls.m_SprintBack.sprite = circle;
            controls.m_SprintBack.color = new Color(1f, 1f, 1f, 0.22f);
            var manGo = new GameObject("Runner", typeof(RectTransform));
            var man = (RectTransform)manGo.transform;
            man.SetParent(sprintRect, false);
            man.sizeDelta = new Vector2(84f, 84f);
            var manImage = manGo.AddComponent<Image>();
            manImage.sprite = RunnerSprite();
            manImage.color = new Color(1f, 1f, 1f, 0.85f);
            manImage.raycastTarget = false;
            sprintGo.AddComponent<SprintButton>().controls = controls;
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

        /// <summary>Presses the jump button the moment a finger touches it.</summary>
        class JumpButton : MonoBehaviour, IPointerDownHandler, IPointerUpHandler
        {
            public TouchControls controls;
            public void OnPointerDown(PointerEventData e) { controls.m_Jump = true; controls.m_JumpFingers++; }
            public void OnPointerUp(PointerEventData e) => controls.m_JumpFingers = Mathf.Max(0, controls.m_JumpFingers - 1);
            void OnDisable() => controls.m_JumpFingers = 0;
        }

        /// <summary>Tapped: sprint while your thumb is on the joystick (tapped again: never mind).</summary>
        class SprintButton : MonoBehaviour, IPointerDownHandler
        {
            public TouchControls controls;
            public void OnPointerDown(PointerEventData e) => controls.SetSprint(!controls.m_SprintArmed);
        }

        // A little running man (head and stick limbs), white with soft edges, made once.
        static Sprite s_Runner;
        static Sprite RunnerSprite()
        {
            if (s_Runner != null) return s_Runner;
            const int n = 96;
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { name = "Runner", wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[n * n];
            Vector2 V(float x, float y) => new Vector2(x, y);
            // Limbs as joined lines: body, front arm, back arm, front leg, back leg.
            var lines = new[]
            {
                (V(55, 66), V(45, 44)),
                (V(54, 63), V(64, 53)), (V(64, 53), V(74, 59)),
                (V(53, 63), V(41, 59)), (V(41, 59), V(34, 49)),
                (V(45, 44), V(57, 33)), (V(57, 33), V(53, 16)),
                (V(45, 44), V(35, 32)), (V(35, 32), V(21, 30)),
            };
            Vector2 head = V(60, 78);
            const float half = 5f, headRadius = 7.5f;
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    var p = new Vector2(x + 0.5f, y + 0.5f);
                    float d = Vector2.Distance(p, head) - headRadius + half;
                    foreach (var (a, b) in lines) d = Mathf.Min(d, SegmentDistance(p, a, b));
                    px[y * n + x] = new Color32(255, 255, 255, (byte)(Mathf.Clamp01(half - d + 0.5f) * 255f));
                }
            tex.SetPixels32(px);
            tex.Apply(false, true);
            s_Runner = Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 100f);
            return s_Runner;
        }

        // An upward arrowhead (^), white with soft edges, made once.
        static Sprite s_Chevron;
        static Sprite ChevronSprite()
        {
            if (s_Chevron != null) return s_Chevron;
            const int n = 96;
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { name = "Chevron", wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[n * n];
            Vector2 top = new Vector2(n * 0.5f, n * 0.72f), left = new Vector2(n * 0.18f, n * 0.38f), right = new Vector2(n * 0.82f, n * 0.38f);
            const float half = 6.5f; // half the stroke width
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    var p = new Vector2(x + 0.5f, y + 0.5f);
                    float d = Mathf.Min(SegmentDistance(p, left, top), SegmentDistance(p, right, top));
                    px[y * n + x] = new Color32(255, 255, 255, (byte)(Mathf.Clamp01(half - d + 0.5f) * 255f));
                }
            tex.SetPixels32(px);
            tex.Apply(false, true);
            s_Chevron = Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 100f);
            return s_Chevron;
        }

        static float SegmentDistance(Vector2 p, Vector2 a, Vector2 b)
        {
            Vector2 ab = b - a;
            float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude);
            return Vector2.Distance(p, a + ab * t);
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
