using UnityEngine;
using UnityEngine.UI;

namespace PlayYourComment
{
    /// <summary>
    /// The character shown in Settings' Character tab: your character standing on its own, far
    /// above the world, filmed by its own camera into a picture that's drawn over the game exactly
    /// where the page's (see-through) stage is. Drag on the stage to turn it around.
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
        Transform m_Root;
        CharacterBody m_Body;
        float m_Yaw = StartYaw;

        public bool Shown { get; private set; }

        /// <summary>Shows character "character" in "rect": the stage's "x,y,w,h" as fractions of the game's view, from the top left.</summary>
        public void Show(int character, string rect)
        {
            if (!TryRect(rect, out Rect r)) return;
            if (m_Camera == null) Build();
            if (!Shown) m_Yaw = StartYaw;
            Shown = true;
            m_Image.gameObject.SetActive(true);
            m_Camera.enabled = true;
            m_ImageRect.anchorMin = new Vector2(r.x, 1f - r.y - r.height);
            m_ImageRect.anchorMax = new Vector2(r.x + r.width, 1f - r.y);
            Size(Mathf.RoundToInt(Screen.width * r.width), Mathf.RoundToInt(Screen.height * r.height));
            Wear(character);
        }

        public void Hide()
        {
            Shown = false;
            if (m_Camera == null) return;
            m_Camera.enabled = false;
            m_Image.gameObject.SetActive(false);
            if (m_Body != null) { Destroy(m_Body.gameObject); m_Body = null; }
        }

        /// <summary>Turns it by a drag of "pixels" across the stage.</summary>
        public void Turn(float pixels) => m_Yaw -= pixels * 0.6f;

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

        static bool TryRect(string text, out Rect rect)
        {
            rect = default;
            var p = (text ?? "").Split(',');
            if (p.Length != 4) return false;
            var v = new float[4];
            for (int i = 0; i < 4; i++)
                if (!float.TryParse(p[i], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out v[i])) return false;
            rect = new Rect(Mathf.Clamp01(v[0]), Mathf.Clamp01(v[1]), Mathf.Clamp01(v[2]), Mathf.Clamp01(v[3]));
            return rect.width > 0.01f && rect.height > 0.01f;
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
            if (m_Texture != null) { m_Texture.Release(); Destroy(m_Texture); }
        }
    }
}
