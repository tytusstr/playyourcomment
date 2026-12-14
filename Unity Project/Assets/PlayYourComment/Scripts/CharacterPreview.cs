using UnityEngine;
using UnityEngine.UI;

namespace PlayYourComment
{
    /// <summary>
    /// The character shown in Settings' Character tab: your character standing on its own, far
    /// above the world, filmed by its own camera into a picture that's drawn over the game exactly
    /// where the page's stage is. The game also draws that tab's dark panel (the page leaves it
    /// see-through there), so the character sits on top of the panel, not under its tint.
    /// Drag on the stage to turn it around.
    /// </summary>
    public class CharacterPreview : MonoBehaviour
    {
        // Far above everything, so the world's camera never sees it (and on its own layer too).
        static readonly Vector3 k_Place = new Vector3(0f, 600f, 0f);
        const int Layer = 31;
        const float StartYaw = 20f; // facing you, turned a little

        Camera m_Camera;
        RenderTexture m_Texture;
        RawImage m_Image;
        RectTransform m_ImageRect;
        RawImage m_Panel;
        RectTransform m_PanelRect;
        Texture2D m_PanelTexture;
        // The page's Settings panel: rgba(20,20,22,0.78), a faint white edge, 12 px round corners.
        static readonly Color32 k_PanelColor = new Color32(14, 14, 16, 236); // (darker than the page's numbers: the game blends differently)
        static readonly Color32 k_EdgeColor = new Color32(255, 255, 255, 26);
        const float CornerCss = 12f;
        Transform m_Root;
        CharacterBody m_Body;
        float m_Yaw = StartYaw;

        public bool Shown { get; private set; }

        /// <summary>
        /// Shows character "character". "places": the stage's "x,y,w,h" and the panel's "x,y,w,h"
        /// as fractions of the game's view from the top left, then the view's width in page pixels.
        /// </summary>
        public void Show(int character, string places)
        {
            if (!TryNumbers(places, 9, out float[] v)) return;
            var r = new Rect(v[0], v[1], v[2], v[3]);
            var panel = new Rect(v[4], v[5], v[6], v[7]);
            if (r.width < 0.01f || r.height < 0.01f) return;
            if (m_Camera == null) Build();
            if (!Shown) m_Yaw = StartYaw;
            Shown = true;
            m_Image.gameObject.SetActive(true);
            m_Panel.gameObject.SetActive(true);
            m_Camera.enabled = true;
            Place(m_ImageRect, r);
            Place(m_PanelRect, panel);
            DrawPanel(Mathf.RoundToInt(Screen.width * panel.width), Mathf.RoundToInt(Screen.height * panel.height),
                CornerCss * Screen.width / Mathf.Max(v[8], 1f));
            Size(Mathf.RoundToInt(Screen.width * r.width), Mathf.RoundToInt(Screen.height * r.height));
            Wear(character);
        }

        public void Hide()
        {
            Shown = false;
            if (m_Camera == null) return;
            m_Camera.enabled = false;
            m_Image.gameObject.SetActive(false);
            m_Panel.gameObject.SetActive(false);
            if (m_Body != null) { Destroy(m_Body.gameObject); m_Body = null; }
        }

        /// <summary>Turns it by a drag of "pixels" across the stage.</summary>
        public void Turn(float pixels) => m_Yaw -= pixels * 0.9f;

        public void Wear(int character)
        {
            if (!Shown) return;
            if (m_Body != null && m_Body.Character == character) return;
            if (m_Body != null) Destroy(m_Body.gameObject);
            m_Body = CharacterBody.Create(m_Root, shadowOnly: false, character);
            if (m_Body == null) return;
            foreach (var t in m_Body.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = Layer;
            foreach (var r in m_Body.GetComponentsInChildren<Renderer>()) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        void LateUpdate()
        {
            if (!Shown || m_Root == null) return;
            m_Root.rotation = Quaternion.Euler(0f, m_Yaw, 0f);
        }

        static bool TryNumbers(string text, int count, out float[] v)
        {
            v = new float[count];
            var p = (text ?? "").Split(',');
            if (p.Length != count) return false;
            for (int i = 0; i < count; i++)
            {
                if (!float.TryParse(p[i], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out v[i])) return false;
                if (!float.IsFinite(v[i])) return false;
                if (i < 8) v[i] = Mathf.Clamp01(v[i]);
            }
            return true;
        }

        static void Place(RectTransform t, Rect r)
        {
            t.anchorMin = new Vector2(r.x, 1f - r.y - r.height);
            t.anchorMax = new Vector2(r.x + r.width, 1f - r.y);
            t.offsetMin = t.offsetMax = Vector2.zero;
        }

        // The panel's picture: dark, see-through a little, round corners, a faint edge.
        void DrawPanel(int width, int height, float radius)
        {
            width = Mathf.Clamp(width, 8, 2048);
            height = Mathf.Clamp(height, 8, 2048);
            if (m_PanelTexture != null && m_PanelTexture.width == width && m_PanelTexture.height == height) return;
            if (m_PanelTexture != null) Destroy(m_PanelTexture);
            m_PanelTexture = new Texture2D(width, height, TextureFormat.RGBA32, false) { name = "Settings Panel", wrapMode = TextureWrapMode.Clamp };
            var pixels = new Color32[width * height];
            radius = Mathf.Clamp(radius, 1f, Mathf.Min(width, height) * 0.5f);
            for (int y = 0; y < height; y++)
                for (int x = 0; x < width; x++)
                {
                    // Distance inside the rounded edge (negative outside).
                    float px = x + 0.5f, py = y + 0.5f;
                    float cx = Mathf.Clamp(px, radius, width - radius), cy = Mathf.Clamp(py, radius, height - radius);
                    float inside = radius - Vector2.Distance(new Vector2(px, py), new Vector2(cx, cy));
                    if (px > radius && px < width - radius || py > radius && py < height - radius)
                        inside = Mathf.Min(Mathf.Min(px, width - px), Mathf.Min(py, height - py));
                    float cover = Mathf.Clamp01(inside + 0.5f);
                    Color32 c = inside < 1.5f ? k_EdgeColor.Over(k_PanelColor) : k_PanelColor;
                    c.a = (byte)(c.a * cover);
                    pixels[y * width + x] = c;
                }
            m_PanelTexture.SetPixels32(pixels);
            m_PanelTexture.Apply(false, true);
            m_Panel.texture = m_PanelTexture;
        }

        void Build()
        {
            m_Root = new GameObject("Preview Character").transform;
            m_Root.SetParent(transform, false);
            m_Root.position = k_Place;

            var camGo = new GameObject("Preview Camera");
            camGo.transform.SetParent(transform, false);
            m_Camera = camGo.AddComponent<Camera>();
            m_Camera.cullingMask = 1 << Layer;
            m_Camera.clearFlags = CameraClearFlags.SolidColor;
            m_Camera.backgroundColor = new Color(0f, 0f, 0f, 0f); // see-through around the character
            m_Camera.fieldOfView = 30f;
            m_Camera.nearClipPlane = 0.1f;
            m_Camera.farClipPlane = 20f;
            m_Camera.allowHDR = false;
            m_Camera.allowMSAA = false;
            // Whole body, from a little above the waist.
            m_Camera.transform.position = k_Place + new Vector3(0f, 1.0f, 4.1f);
            m_Camera.transform.rotation = Quaternion.LookRotation(k_Place + new Vector3(0f, 0.9f, 0f) - m_Camera.transform.position);
            var data = camGo.GetComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>()
                ?? camGo.AddComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>();
            data.renderPostProcessing = false;
            data.renderShadows = false;

            var canvasGo = new GameObject("Preview Canvas");
            canvasGo.transform.SetParent(transform, false);
            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 50;
            var panelGo = new GameObject("Panel", typeof(RectTransform));
            panelGo.transform.SetParent(canvasGo.transform, false);
            m_Panel = panelGo.AddComponent<RawImage>();
            m_Panel.raycastTarget = false;
            m_PanelRect = (RectTransform)panelGo.transform;
            var imageGo = new GameObject("Preview", typeof(RectTransform));
            imageGo.transform.SetParent(canvasGo.transform, false);
            m_Image = imageGo.AddComponent<RawImage>();
            m_Image.raycastTarget = false;
            m_ImageRect = (RectTransform)imageGo.transform;
            m_ImageRect.offsetMin = m_ImageRect.offsetMax = Vector2.zero;

            // The world's camera never draws the preview's layer.
            foreach (var cam in Camera.allCameras) if (cam != m_Camera) cam.cullingMask &= ~(1 << Layer);
        }

        void Size(int width, int height)
        {
            width = Mathf.Clamp(width, 16, 1024);
            height = Mathf.Clamp(height, 16, 1024);
            if (m_Texture != null && m_Texture.width == width && m_Texture.height == height) return;
            if (m_Texture != null) { m_Camera.targetTexture = null; m_Texture.Release(); Destroy(m_Texture); }
            m_Texture = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32) { name = "Character Preview" };
            m_Camera.targetTexture = m_Texture;
            m_Camera.aspect = (float)width / height;
            m_Image.texture = m_Texture;
        }

        void OnDestroy()
        {
            if (m_PanelTexture != null) Destroy(m_PanelTexture);
            if (m_Texture != null) { m_Texture.Release(); Destroy(m_Texture); }
        }
    }

    static class Color32Over
    {
        /// <summary>"top" laid over "under".</summary>
        public static Color32 Over(this Color32 top, Color32 under)
        {
            float a = top.a / 255f, b = under.a / 255f, outA = a + b * (1f - a);
            if (outA <= 0f) return default;
            byte Mix(byte t, byte u) => (byte)Mathf.RoundToInt((t * a + u * b * (1f - a)) / outA);
            return new Color32(Mix(top.r, under.r), Mix(top.g, under.g), Mix(top.b, under.b), (byte)Mathf.RoundToInt(outA * 255f));
        }
    }
}
