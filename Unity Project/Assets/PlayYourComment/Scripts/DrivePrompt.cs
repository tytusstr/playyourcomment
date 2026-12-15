using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace PlayYourComment
{
    /// <summary>
    /// The small pill near the bottom of the screen by the car: "E  Drive" / "E  Get out" on a
    /// computer, a button to tap on a phone. Also shows the driving keys for a moment once you're in.
    /// </summary>
    public class DrivePrompt : MonoBehaviour, IPointerDownHandler
    {
        Text m_Text, m_Help;
        CanvasGroup m_Group, m_HelpGroup;
        RectTransform m_Pill;
        bool m_Phone;
        bool m_Tapped;
        float m_HelpUntil;

        /// <summary>True once after the pill is tapped / clicked.</summary>
        public bool TakeTap() { bool t = m_Tapped; m_Tapped = false; return t; }
        public void OnPointerDown(PointerEventData e) => m_Tapped = true;

        public static DrivePrompt Create(bool phone)
        {
            var canvasGo = new GameObject("Drive Prompt", typeof(RectTransform));
            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 11; // (above the phone's touch areas, so it gets its own taps)
            var scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = phone ? new Vector2(1080f, 1920f) : new Vector2(1600f, 900f);
            scaler.matchWidthOrHeight = phone ? 0.5f : 1f;
            canvasGo.AddComponent<GraphicRaycaster>();
            var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

            var pillGo = new GameObject("Pill", typeof(RectTransform), typeof(CanvasGroup));
            var pill = (RectTransform)pillGo.transform;
            pill.SetParent(canvasGo.transform, false);
            pill.anchorMin = pill.anchorMax = new Vector2(0.5f, 0f);
            pill.pivot = new Vector2(0.5f, 0f);
            pill.anchoredPosition = new Vector2(0f, phone ? 150f : 70f);
            pill.sizeDelta = phone ? new Vector2(300f, 110f) : new Vector2(210f, 48f);
            var back = pillGo.AddComponent<Image>();
            back.sprite = RoundSprite();
            back.type = Image.Type.Sliced;
            back.color = new Color(13 / 255f, 15 / 255f, 18 / 255f, 0.62f);
            var prompt = pillGo.AddComponent<DrivePrompt>();
            prompt.m_Pill = pill;
            prompt.m_Canvas = canvas;
            prompt.m_Phone = phone;
            prompt.m_Group = pillGo.GetComponent<CanvasGroup>();
            prompt.m_Group.alpha = 0f;
            prompt.m_Group.blocksRaycasts = false;

            var textGo = new GameObject("Text", typeof(RectTransform));
            var tr = (RectTransform)textGo.transform;
            tr.SetParent(pill, false);
            tr.anchorMin = Vector2.zero; tr.anchorMax = Vector2.one; tr.offsetMin = tr.offsetMax = Vector2.zero;
            prompt.m_Text = textGo.AddComponent<Text>();
            prompt.m_Text.font = font;
            prompt.m_Text.fontSize = phone ? 44 : 20;
            prompt.m_Text.alignment = TextAnchor.MiddleCenter;
            prompt.m_Text.color = new Color(1f, 1f, 1f, 0.95f);
            prompt.m_Text.raycastTarget = false;

            // The driving keys, once, just above (computer only: on a phone the stick does it all).
            var helpGo = new GameObject("Help", typeof(RectTransform), typeof(CanvasGroup));
            var hr = (RectTransform)helpGo.transform;
            hr.SetParent(canvasGo.transform, false);
            hr.anchorMin = hr.anchorMax = new Vector2(0.5f, 0f);
            hr.pivot = new Vector2(0.5f, 0f);
            hr.anchoredPosition = new Vector2(0f, phone ? 290f : 130f);
            hr.sizeDelta = new Vector2(phone ? 900f : 600f, phone ? 60f : 30f);
            prompt.m_Help = helpGo.AddComponent<Text>();
            prompt.m_Help.font = font;
            prompt.m_Help.fontSize = phone ? 36 : 17;
            prompt.m_Help.alignment = TextAnchor.MiddleCenter;
            prompt.m_Help.color = new Color(1f, 1f, 1f, 0.85f);
            prompt.m_Help.raycastTarget = false;
            var shadow = helpGo.AddComponent<Shadow>();
            shadow.effectColor = new Color(0f, 0f, 0f, 0.5f);
            prompt.m_HelpGroup = helpGo.GetComponent<CanvasGroup>();
            prompt.m_HelpGroup.alpha = 0f;
            prompt.m_HelpGroup.blocksRaycasts = false;
            prompt.m_Help.text = phone ? "Stick: drive and steer" : "W / S  drive and brake     A / D  steer";
            return prompt;
        }

        /// <summary>Shows the pill (near a car, or in one) or hides it.</summary>
        public void Show(bool shown, bool inCar)
        {
            m_Text.text = m_Phone ? (inCar ? "Get out" : "Drive") : (inCar ? "E   Get out" : "E   Drive");
            float target = shown ? 1f : 0f;
            m_Group.alpha = Mathf.MoveTowards(m_Group.alpha, target, Time.unscaledDeltaTime * 6f);
            m_Group.blocksRaycasts = shown;
            if (!shown) m_Tapped = false;
            float help = Time.unscaledTime < m_HelpUntil ? 1f : 0f;
            m_HelpGroup.alpha = Mathf.MoveTowards(m_HelpGroup.alpha, help, Time.unscaledDeltaTime * 2.5f);
        }

        /// <summary>Shows the driving keys for a few seconds.</summary>
        public void ShowHelp() => m_HelpUntil = Time.unscaledTime + 5f;

        /// <summary>Hidden altogether (e.g. while Settings' character picture is open).</summary>
        public void SetVisible(bool visible) => m_Canvas.enabled = visible;
        Canvas m_Canvas;

        static Sprite s_Round;
        static Sprite RoundSprite()
        {
            if (s_Round != null) return s_Round;
            const int n = 64; const float r = 24f;
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { name = "Pill", wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float dx = Mathf.Max(0f, Mathf.Abs(x + 0.5f - n / 2f) - (n / 2f - r));
                    float dy = Mathf.Max(0f, Mathf.Abs(y + 0.5f - n / 2f) - (n / 2f - r));
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    px[y * n + x] = new Color32(255, 255, 255, (byte)(Mathf.Clamp01(r - d + 0.5f) * 255f));
                }
            tex.SetPixels32(px);
            tex.Apply(false, true);
            s_Round = Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(r, r, r, r));
            return s_Round;
        }
    }
}
