#if UNITY_EDITOR
// Editor only: this file isn't part of the website build at all.
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.Media;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.UI;
using Random = UnityEngine.Random;

namespace PlayYourComment
{
    /// <summary>
    /// The platform reel (vertical 1080×1920, 30 fps, 30 s), for Instagram. Tools > Play Your
    /// Comment > Record Platform Reel.
    ///  0–4.6 s    the world completely empty: just the endless floor
    ///  4.6–8.2    the brick platform rises out of the ground as the camera circles it
    ///  8.2–10.6   craning up and over its top
    ///  10.6–15.6  three players arrive one by one (each "[name joined]" in the chat)
    ///  15.6–26.4  they walk about, chat (one message typed out), two race down the stairs and
    ///             back, and everyone jumps on "3"
    ///  26.4–30    pulling up and away: the platform small in the endless world
    /// The chat and name tags are drawn here the way the website draws them.
    /// </summary>
    public class ReelPlatform : MonoBehaviour
    {
        const int Width = 1080, Height = 1920, Fps = 30;
        const float Length = 30f;
        const float Css = 3f; // the overlay is laid out in phone (CSS) pixels: 360 × 640
        const float RiseFrom = 4.8f, RiseTo = 7.8f;
        const float Sunk = -1.12f; // the platform starts below the floor, out of sight

        class Walker
        {
            public string name;
            public Transform root;
            public CharacterBody body;
            public float yaw, speed, y, fall;
            public bool shown, grounded = true, wander;
            public float pause;
            public Vector3 wanderTarget;
            public float wanderSpeed = 1.3f;
            public readonly Queue<(Vector3 to, float speed)> path = new Queue<(Vector3, float)>();
            public float faceYaw;
            public RectTransform tag;
            public CanvasGroup tagGroup;
        }

        readonly List<Walker> m_Walkers = new List<Walker>();
        readonly List<(float t, Action act)> m_Events = new List<(float, Action)>();
        Camera m_Cam;
        Transform m_Platform;
        float m_Time;

        public static void Begin(Player player, EndlessFloor floor)
        {
            player.gameObject.SetActive(false);
            var reel = new GameObject("Platform Reel").AddComponent<ReelPlatform>();
            var cam = new GameObject("Reel Camera");
            cam.AddComponent<AudioListener>();
            reel.m_Cam = cam.AddComponent<Camera>();
            reel.m_Cam.nearClipPlane = 0.05f;
            reel.m_Cam.farClipPlane = 450f;
            reel.m_Cam.clearFlags = CameraClearFlags.SolidColor;
            reel.m_Cam.backgroundColor = RenderSettings.fogColor;
            floor.follow = cam.transform;
            reel.StartCoroutine(reel.Record());
        }

        // ---------------------------------------------------------------- the story

        Walker m_Maya, m_Jay, m_Leo;

        void Script()
        {
            m_Maya = AddWalker("Emma", 1, new Vector3(-1.6f, 0f, 0.1f), 8f);
            m_Jay = AddWalker("Jake", 5, new Vector3(0f, 0f, -0.5f), -6f);
            m_Leo = AddWalker("Ryan", 8, new Vector3(1.6f, 0f, 0.2f), 12f);

            // They arrive one by one. (No chat at first: just two messages later on.)
            At(10.9f, () => Arrive(m_Maya, false));
            At(12.5f, () => Arrive(m_Jay, false));
            At(14.1f, () => Arrive(m_Leo, false));

            // Free to move about.
            At(15.4f, () => m_Maya.wander = true);
            At(15.7f, () => m_Leo.wander = true);
            At(16.0f, () => m_Jay.wander = true);
            At(17.3f, () => Jump(m_Leo));
            Type(16.9f, m_Jay, "race u down the stairs");

            // The race: down the front stairs and back up again.
            At(19.4f, () => Go(m_Jay, 3.9f, new Vector3(0.5f, 0f, 3.4f), new Vector3(0.5f, 0f, 7.6f)));
            At(19.5f, () => Go(m_Leo, 3.9f, new Vector3(-0.5f, 0f, 3.4f), new Vector3(-0.5f, 0f, 7.9f)));
            At(21.9f, () => Go(m_Jay, 3.9f, new Vector3(0.5f, 0f, 3.0f), new Vector3(0.9f, 0f, 0.6f)));
            At(22.0f, () => Go(m_Leo, 3.9f, new Vector3(-0.5f, 0f, 3.0f), new Vector3(-0.3f, 0f, 1.5f)));
            At(21.4f, () => Go(m_Maya, 1.6f, new Vector3(-1.0f, 0f, 0.2f)));
            At(23.9f, () => { Face(m_Jay, 200f); Face(m_Leo, 150f); Face(m_Maya, 60f); });
            Say(23.4f, m_Leo, "67");

            // Everyone hops about, each in their own time.
            At(24.05f, () => Jump(m_Leo));
            At(24.5f, () => Jump(m_Maya));
            At(24.85f, () => Jump(m_Leo));
            At(25.05f, () => Jump(m_Jay));
            At(25.6f, () => Jump(m_Maya));
            At(25.95f, () => Jump(m_Jay));
            At(26.2f, () => { m_Maya.wander = m_Jay.wander = m_Leo.wander = true; });
        }

        // ---------------------------------------------------------------- the camera

        void PlaceCamera(float t)
        {
            var shots = new (float from, float blend, Func<float, Pose> pose)[]
            {
                (0f, 0f, Empty),
                (4.6f, 1.4f, Rise),
                (8.0f, 1.0f, SpiralIn),
                (10.6f, 1.0f, MeetThem),
                (15.6f, 1.2f, Circle),
                (19.0f, 1.2f, Race),
                (23.2f, 1.1f, Hero),
                (26.4f, 1.4f, PullAway),
            };
            float[] fovs = { 62f, 60f, 62f, 56f, 64f, 66f, 68f, 64f }; // (vertical: wide enough to feel made for a phone)
            Pose pose = shots[0].pose(t);
            float fov = fovs[0];
            for (int i = 1; i < shots.Length; i++)
            {
                float k = Smooth(Mathf.InverseLerp(shots[i].from - shots[i].blend / 2f, shots[i].from + shots[i].blend / 2f, t));
                if (k <= 0f) break;
                Pose next = shots[i].pose(t);
                pose = new Pose(Vector3.Lerp(pose.position, next.position, k), Quaternion.Slerp(pose.rotation, next.rotation, k));
                fov = Mathf.Lerp(fov, fovs[i], k);
            }
            // A touch of hand-held drift, and a little rumble while the platform rises.
            float rumble = Mathf.Sin(Mathf.Clamp01(Mathf.InverseLerp(RiseFrom, RiseTo, t)) * Mathf.PI) * 0.025f;
            pose.position += new Vector3(Mathf.PerlinNoise(t * 0.6f, 0.2f) - 0.5f, Mathf.PerlinNoise(0.7f, t * 0.5f) - 0.5f, 0f) * 0.05f
                + new Vector3(Mathf.PerlinNoise(t * 18f, 3f) - 0.5f, Mathf.PerlinNoise(5f, t * 18f) - 0.5f, 0f) * rumble;
            m_Cam.fieldOfView = fov;
            m_Cam.transform.SetPositionAndRotation(pose.position, pose.rotation);
        }

        static Pose Look(Vector3 from, Vector3 at) => new Pose(from, Quaternion.LookRotation(at - from));
        static Vector3 Around(float degrees, float radius) => new Vector3(Mathf.Sin(degrees * Mathf.Deg2Rad), 0f, Mathf.Cos(degrees * Mathf.Deg2Rad)) * radius;

        // High and far: the empty floor stretching away, slowly turning.
        static Pose Empty(float t)
        {
            float k = Mathf.InverseLerp(0f, 5f, t);
            Vector3 pos = Around(Mathf.Lerp(180f, 195f, k), 22f) + Vector3.up * 7.5f;
            return Look(pos, new Vector3(0f, 0.5f, 0f));
        }

        // Still far enough to see the whole platform as it comes up out of the ground.
        Pose Rise(float t)
        {
            float k = Mathf.InverseLerp(4.6f, 8.4f, t);
            Vector3 pos = Around(Mathf.Lerp(195f, 225f, k), Mathf.Lerp(22f, 18f, Smooth(k))) + Vector3.up * Mathf.Lerp(7.5f, 6.8f, k);
            return Look(pos, new Vector3(0f, m_Platform.position.y * 0.5f + 0.5f, 0f));
        }

        // Spinning round it while closing in, ending at the front, just above the top.
        static Pose SpiralIn(float t)
        {
            float k = Smooth(Mathf.InverseLerp(7.5f, 11f, t));
            Vector3 pos = Around(Mathf.Lerp(225f, 360f, k), Mathf.Lerp(18f, 5.5f, k)) + Vector3.up * Mathf.Lerp(6.8f, 2.7f, k);
            return Look(pos, new Vector3(0f, Mathf.Lerp(0.5f, 1.7f, k), 0f));
        }

        // Sliding along in front of them as each one arrives.
        Pose MeetThem(float t)
        {
            float[] at = { 10.6f, 12.2f, 13.8f, 15.2f };
            Walker[] who = { m_Maya, m_Jay, m_Leo };
            int i = t < at[1] ? 0 : t < at[2] ? 1 : 2;
            float k = Smooth(Mathf.InverseLerp(at[i] + 0.9f, at[i + 1], t)); // hold on each, then slide to the next
            Vector3 a = HeadOf(who[i]);
            Vector3 b = i < 2 ? HeadOf(who[i + 1]) : (HeadOf(m_Maya) + HeadOf(m_Leo)) / 2f;
            Vector3 head = Vector3.Lerp(a, b, k);
            float side = Mathf.Lerp(-0.35f, 0.35f, Mathf.InverseLerp(10.6f, 15.2f, t));
            float back = i < 2 ? 3.2f : Mathf.Lerp(3.2f, 5f, k);
            Vector3 pos = head + new Vector3(side, 0.1f, back);
            return Look(pos, head + new Vector3(0f, 0.55f, 0f)); // (heads low enough to clear the chat)
        }

        // Circling the three of them as they start moving about.
        Pose Circle(float t)
        {
            float k = Mathf.InverseLerp(15.6f, 19.5f, t);
            Vector3 c = Group();
            Vector3 pos = c + Around(Mathf.Lerp(10f, 75f, Smooth(k)), 5.6f) + Vector3.up * 2.1f;
            return Look(pos, c + Vector3.up * 1.75f);
        }

        // Beside the stairs, following the two racing down and back up.
        Pose Race(float t)
        {
            Vector3 mid = (m_Jay.root.position + m_Leo.root.position) / 2f;
            Vector3 pos = new Vector3(3.6f, Mathf.Max(1.7f, mid.y + 1.5f), mid.z - 1.6f);
            return Look(pos, mid + Vector3.up * 1.6f);
        }

        // Low on the platform, looking up at them jumping.
        Pose Hero(float t)
        {
            float k = Mathf.InverseLerp(23.2f, 26.8f, t);
            Vector3 c = Group();
            Vector3 pos = c + Around(Mathf.Lerp(-10f, 20f, k), 4.6f) + Vector3.up * 0.8f;
            return Look(pos, c + Vector3.up * 1.9f);
        }

        // Pulling up and away until the platform is small in the endless world.
        Pose PullAway(float t)
        {
            float k = Smooth(Mathf.InverseLerp(26.4f, Length, t));
            Vector3 c = Group();
            Vector3 pos = c + Around(Mathf.Lerp(20f, 55f, k), Mathf.Lerp(4.5f, 24f, k)) + Vector3.up * Mathf.Lerp(1.6f, 10f, k);
            return Look(pos, c + Vector3.up * Mathf.Lerp(1.8f, 1.2f, k));
        }

        Vector3 HeadOf(Walker w) => new Vector3(w.root.position.x, BrickPlatform.Top + 1.55f, w.root.position.z);

        Vector3 Group()
        {
            Vector3 sum = Vector3.zero;
            foreach (var w in m_Walkers) sum += w.root.position;
            sum /= m_Walkers.Count;
            return new Vector3(sum.x, BrickPlatform.Top, sum.z); // (level: the camera mustn't hop when they jump)
        }

        static float Smooth(float x) => x * x * (3f - 2f * x);

        // ---------------------------------------------------------------- recording

        IEnumerator Record()
        {
            Random.InitState(11); // the same reel every time
            m_Platform = GameObject.Find("Brick Platform").transform;
            SetPlatform(Sunk);

            var rt = new RenderTexture(Width, Height, 24, GraphicsFormat.R8G8B8A8_SRGB) { antiAliasing = 4 };
            m_Cam.targetTexture = rt;
            BuildOverlay();
            Script();
            m_Events.Sort((a, b) => a.t.CompareTo(b.t));
            for (int i = 0; i < 10; i++) yield return null;

            var frame = new Texture2D(Width, Height, TextureFormat.RGBA32, false);
            string folder = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Reel"));
            Directory.CreateDirectory(folder);
            string path = Path.Combine(folder, "PlayYourComment-platform-" + DateTime.Now.ToString("yyyy-MM-dd-HHmmss") + ".mp4");
            var video = new VideoTrackAttributes
            {
                frameRate = new MediaRational(Fps), width = Width, height = Height,
                includeAlpha = false, bitRateMode = VideoBitrateMode.High
            };
            Time.captureFramerate = Fps;
            int frames = Mathf.RoundToInt(Length * Fps);
            using (var encoder = new MediaEncoder(path, video))
            {
                for (int f = 0; f < frames; f++)
                {
                    m_Time = f / (float)Fps;
                    Tick(1f / Fps);
                    yield return new WaitForEndOfFrame();
                    var was = RenderTexture.active;
                    RenderTexture.active = rt;
                    frame.ReadPixels(new Rect(0, 0, Width, Height), 0, 0, false);
                    frame.Apply(false);
                    RenderTexture.active = was;
                    encoder.AddFrame(frame);
                    if (f % Fps == 0) EditorUtility.DisplayProgressBar("Recording platform reel", $"{f / Fps} of {Length:0} seconds", f / (float)frames);
                }
            }
            EditorUtility.ClearProgressBar();
            Time.captureFramerate = 0;
            Debug.Log("Reel saved: " + path);
            EditorApplication.ExitPlaymode();
        }

        void Tick(float dt)
        {
            while (m_Events.Count > 0 && m_Events[0].t <= m_Time) { var e = m_Events[0]; m_Events.RemoveAt(0); e.act(); }
            float k = Mathf.InverseLerp(RiseFrom, RiseTo, m_Time);
            SetPlatform(Mathf.Lerp(Sunk, 0f, 1f - (1f - k) * (1f - k) * (1f - k))); // eases to a stop
            foreach (var w in m_Walkers) Move(w, dt);
            PlaceCamera(m_Time);
            UpdateTyping();
            UpdateTags();
        }

        void SetPlatform(float y)
        {
            m_Platform.position = new Vector3(0f, y, 0f);
            Physics.SyncTransforms();
        }

        // ---------------------------------------------------------------- the players

        Walker AddWalker(string name, int character, Vector3 spot, float yaw)
        {
            var root = new GameObject("Walker " + name).transform;
            var w = new Walker { name = name, root = root, yaw = yaw, faceYaw = yaw, y = BrickPlatform.Top };
            root.SetPositionAndRotation(new Vector3(spot.x, w.y, spot.z), Quaternion.Euler(0f, yaw, 0f));
            w.body = CharacterBody.Create(root, shadowOnly: false, character);
            root.gameObject.SetActive(false);
            m_Walkers.Add(w);
            return w;
        }

        void At(float t, Action act) => m_Events.Add((t, act));

        void Arrive(Walker w, bool chat)
        {
            w.shown = true;
            w.root.gameObject.SetActive(true);
            if (chat) AddLine(1, w.name, "");
        }

        static void Go(Walker w, float speed, params Vector3[] points)
        {
            w.path.Clear();
            foreach (var p in points) w.path.Enqueue((p, speed));
        }

        static void Face(Walker w, float yaw) { w.faceYaw = yaw; w.wander = false; w.pause = 0f; }

        static void Jump(Walker w)
        {
            if (!w.grounded) return;
            w.fall = -6.5f; // the game's jump: about a 1 m hop
            w.grounded = false;
        }

        float Ground(Vector3 p)
        {
            if (Physics.Raycast(new Vector3(p.x, 6f, p.z), Vector3.down, out var hit, 12f)) return Mathf.Max(0f, hit.point.y);
            return 0f;
        }

        void Move(Walker w, float dt)
        {
            if (!w.shown) return;
            Vector3 pos = w.root.position;
            float want = 0f;
            Vector3 to = Vector3.zero;
            if (w.path.Count > 0)
            {
                var (target, speed) = w.path.Peek();
                to = target - pos; to.y = 0f;
                if (to.magnitude < 0.2f) { w.path.Dequeue(); to = Vector3.zero; }
                else want = speed;
            }
            else if (w.wander)
            {
                if (w.pause > 0f) w.pause -= dt;
                else
                {
                    if (w.wanderTarget == Vector3.zero) NewWanderTarget(w);
                    to = w.wanderTarget - pos; to.y = 0f;
                    if (to.magnitude < 0.3f) { w.pause = Random.Range(0.4f, 1.3f); NewWanderTarget(w); to = Vector3.zero; }
                    else want = w.wanderSpeed;
                }
            }
            // Keep a little space between them.
            Vector3 push = Vector3.zero;
            foreach (var o in m_Walkers)
            {
                if (o == w || !o.shown) continue;
                Vector3 d = pos - o.root.position; d.y = 0f;
                if (d.magnitude > 0.01f && d.magnitude < 0.9f) push += d.normalized * (0.9f - d.magnitude);
            }
            float turn = want > 2.5f ? 420f : 220f;
            if (want > 0f && to.sqrMagnitude > 0.0001f) w.yaw = Mathf.MoveTowardsAngle(w.yaw, Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg, turn * dt);
            else if (!w.wander && w.path.Count == 0) w.yaw = Mathf.MoveTowardsAngle(w.yaw, w.faceYaw, 200f * dt);
            w.speed = Mathf.MoveTowards(w.speed, want, 9f * dt);
            Vector3 forward = Quaternion.Euler(0f, w.yaw, 0f) * Vector3.forward;
            Vector3 next = pos + forward * w.speed * dt + push * dt;

            // Up and down: steps up the stairs, falls off edges, jumps like the game (gravity 20).
            float ground = Ground(next);
            if (w.grounded)
            {
                if (ground > w.y - 0.35f) w.y = Mathf.MoveTowards(w.y, ground, 4f * dt + Mathf.Max(0f, ground - w.y));
                else w.grounded = false;
            }
            if (!w.grounded)
            {
                w.fall += 20f * dt;
                w.y -= w.fall * dt;
                if (w.y <= ground && w.fall > 0f) { w.y = ground; w.fall = 0f; w.grounded = true; }
            }
            next.y = w.y;
            w.root.SetPositionAndRotation(next, Quaternion.Euler(0f, w.yaw, 0f));
            w.body.SetSpeed(w.speed);
        }

        static void NewWanderTarget(Walker w)
        {
            Vector2 p = Random.insideUnitCircle * 2.4f;
            w.wanderTarget = new Vector3(p.x, 0f, p.y);
            w.wanderSpeed = Random.value < 0.2f ? 3.9f : 1.6f; // sometimes a little sprint
        }

        // ---------------------------------------------------------------- the overlay (as the website draws it)

        RectTransform m_Canvas, m_ChatList, m_ChatRow;
        Text m_InputText;
        Font m_Font;
        Sprite m_Round6, m_Round8, m_Round2;
        readonly List<RectTransform> m_Lines = new List<RectTransform>();
        const float ChatLeft = 14f, ChatTop = 14f, ChatWidth = 300f, ChatFont = 15f, LineGap = 5f;

        void BuildOverlay()
        {
            m_Font = Font.CreateDynamicFontFromOSFont(new[] { "Helvetica Neue", "Helvetica", "Arial" }, 48);
            m_Round2 = RoundSprite(2); m_Round6 = RoundSprite(6); m_Round8 = RoundSprite(8);
            var go = new GameObject("Reel Overlay", typeof(RectTransform));
            var canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = m_Cam;
            canvas.planeDistance = 0.2f;
            var scaler = go.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ConstantPixelSize;
            scaler.scaleFactor = Css;
            m_Canvas = (RectTransform)go.transform;

            m_ChatList = Panel("Chat", m_Canvas, new Vector2(0f, 1f));
            m_ChatList.anchoredPosition = new Vector2(ChatLeft, -ChatTop);
            m_ChatList.sizeDelta = new Vector2(ChatWidth, 0f);

            // The chat box, open while someone types: [ message......... ] [Send]
            m_ChatRow = Panel("Chat row", m_Canvas, new Vector2(0f, 1f));
            m_ChatRow.sizeDelta = new Vector2(ChatWidth, 40f);
            var input = Box("Input", m_ChatRow, m_Round8, new Color(13 / 255f, 15 / 255f, 18 / 255f, 0.72f));
            input.anchorMin = new Vector2(0f, 0f); input.anchorMax = new Vector2(0f, 1f); input.pivot = new Vector2(0f, 0.5f);
            input.sizeDelta = new Vector2(ChatWidth - 70f, 0f);
            input.anchoredPosition = Vector2.zero;
            var border = input.gameObject.AddComponent<Outline>();
            border.effectColor = new Color(1f, 1f, 1f, 0.14f); border.effectDistance = new Vector2(0.4f, -0.4f);
            m_InputText = Label("Typed", input, 16f, FontStyle.Normal, Color.white);
            var tr = m_InputText.rectTransform;
            tr.anchorMin = Vector2.zero; tr.anchorMax = Vector2.one; tr.offsetMin = new Vector2(12f, 0f); tr.offsetMax = new Vector2(-8f, 0f);
            m_InputText.alignment = TextAnchor.MiddleLeft;
            var send = Box("Send", m_ChatRow, m_Round8, new Color(1f, 1f, 1f, 0.9f));
            send.anchorMin = new Vector2(1f, 0f); send.anchorMax = new Vector2(1f, 1f); send.pivot = new Vector2(1f, 0.5f);
            send.sizeDelta = new Vector2(62f, 0f); send.anchoredPosition = Vector2.zero;
            var sendText = Label("Send", send, 15f, FontStyle.Bold, new Color(26 / 255f, 26 / 255f, 31 / 255f));
            sendText.text = "Send";
            sendText.alignment = TextAnchor.MiddleCenter;
            sendText.rectTransform.anchorMin = Vector2.zero; sendText.rectTransform.anchorMax = Vector2.one;
            sendText.rectTransform.offsetMin = sendText.rectTransform.offsetMax = Vector2.zero;
            m_ChatRow.gameObject.SetActive(false);
        }

        RectTransform Panel(string name, Transform parent, Vector2 anchor)
        {
            var rt = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
            rt.SetParent(parent, false);
            rt.anchorMin = rt.anchorMax = rt.pivot = anchor;
            return rt;
        }

        RectTransform Box(string name, Transform parent, Sprite sprite, Color color)
        {
            var rt = Panel(name, parent, new Vector2(0f, 1f));
            var img = rt.gameObject.AddComponent<Image>();
            img.sprite = sprite; img.type = Image.Type.Sliced; img.pixelsPerUnitMultiplier = Css; img.color = color;
            return rt;
        }

        Text Label(string name, Transform parent, float size, FontStyle style, Color color, bool shadow = false)
        {
            var rt = Panel(name, parent, new Vector2(0f, 1f));
            var t = rt.gameObject.AddComponent<Text>();
            t.font = m_Font; t.fontSize = Mathf.RoundToInt(size); t.fontStyle = style; t.color = color;
            t.horizontalOverflow = HorizontalWrapMode.Overflow; t.verticalOverflow = VerticalWrapMode.Overflow;
            t.alignment = TextAnchor.UpperLeft;
            t.raycastTarget = false;
            if (shadow)
            {
                var s = rt.gameObject.AddComponent<Shadow>();
                s.effectColor = new Color(0f, 0f, 0f, 0.55f); s.effectDistance = new Vector2(0.5f, -0.5f);
            }
            return t;
        }

        static Sprite RoundSprite(int radiusCss)
        {
            int r = Mathf.RoundToInt(radiusCss * Css);
            int size = r * 2 + 4;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            var px = new Color32[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float dx = Mathf.Max(0f, Mathf.Max(r - (x + 0.5f), (x + 0.5f) - (size - r)));
                    float dy = Mathf.Max(0f, Mathf.Max(r - (y + 0.5f), (y + 0.5f) - (size - r)));
                    float a = Mathf.Clamp01(r + 0.5f - Mathf.Sqrt(dx * dx + dy * dy));
                    px[y * size + x] = new Color32(255, 255, 255, (byte)(a * 255));
                }
            tex.SetPixels32(px); tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(r + 1, r + 1, r + 1, r + 1));
        }

        // A chat line: kind 0 "name:  text", kind 1 "[name joined]".
        void AddLine(int kind, string name, string text)
        {
            bool odd = m_Lines.Count % 2 == 1;
            var line = Box("Line", m_ChatList, m_Round6, odd ? new Color(31 / 255f, 32 / 255f, 36 / 255f, 0.66f) : new Color(61 / 255f, 64 / 255f, 69 / 255f, 0.62f));
            var style = kind == 1 ? FontStyle.Italic : FontStyle.Normal;
            var color = kind == 1 ? new Color(1f, 1f, 1f, 0.82f) : Color.white;
            string before = kind == 1 ? "[" : "";
            string after = kind == 1 ? " joined]" : ":  " + text;
            var t = Label("Text", line, ChatFont, style, color, shadow: true);
            t.text = before + name + after;
            float textWidth = t.preferredWidth, lineH = Mathf.Ceil(ChatFont * 1.3f);
            t.rectTransform.anchoredPosition = new Vector2(8f, -3f);
            t.rectTransform.sizeDelta = new Vector2(textWidth + 2f, lineH);
            line.sizeDelta = new Vector2(ChatWidth, lineH + 7f);

            // The name is underlined.
            float x0 = Measure(before, style), x1 = Measure(before + name, style);
            var under = Panel("Underline", line, new Vector2(0f, 1f));
            var img = under.gameObject.AddComponent<Image>();
            img.color = color; img.raycastTarget = false;
            under.anchoredPosition = new Vector2(8f + x0 + (kind == 1 ? 1f : 0f), -3f - lineH + 0.5f);
            under.sizeDelta = new Vector2(x1 - x0, 1.5f);

            m_Lines.Add(line);
            LayoutChat();
        }

        Text m_Measure;
        float Measure(string s, FontStyle style)
        {
            if (m_Measure == null) { m_Measure = Label("Measure", m_Canvas, ChatFont, FontStyle.Normal, Color.clear); }
            m_Measure.fontStyle = style;
            m_Measure.text = s.Replace(" ", " ");
            return s.Length == 0 ? 0f : m_Measure.preferredWidth;
        }

        // Stacks the lines from the top; at most 200 px of them show, the oldest fading out (like the site).
        void LayoutChat()
        {
            const float MaxHeight = 200f;
            float total = 0f;
            for (int i = 0; i < m_Lines.Count; i++) total += m_Lines[i].sizeDelta.y + (i > 0 ? LineGap : 0f);
            float y = Mathf.Min(0f, MaxHeight - total);
            foreach (var line in m_Lines)
            {
                line.anchoredPosition = new Vector2(0f, -y);
                float top = y, bottom = y + line.sizeDelta.y;
                float alpha = total <= MaxHeight ? 1f : Mathf.Clamp01((top + bottom) / 2f / 62f + 0.15f);
                var group = line.GetComponent<CanvasGroup>();
                if (group == null) group = line.gameObject.AddComponent<CanvasGroup>();
                group.alpha = alpha;
                line.gameObject.SetActive(bottom > 0f);
                y += line.sizeDelta.y + LineGap;
            }
            m_ChatBottom = Mathf.Min(total, MaxHeight);
        }
        float m_ChatBottom;

        // Someone else's message just appears.
        void Say(float t, Walker w, string text) => At(t, () => AddLine(0, w.name, text));

        // This one is typed out in the chat box first (as on the screen of whoever sends it).
        void Type(float t, Walker w, string text)
        {
            At(t, () => { m_Typing = text; m_TypingFrom = m_Time; m_TypingWho = w; });
        }
        string m_Typing;
        float m_TypingFrom;
        Walker m_TypingWho;
        const float PerLetter = 0.075f;

        void UpdateTyping()
        {
            if (m_Typing == null) { m_ChatRow.gameObject.SetActive(false); return; }
            float e = m_Time - m_TypingFrom;
            int letters = Mathf.Clamp(Mathf.FloorToInt((e - 0.25f) / PerLetter), 0, m_Typing.Length);
            bool caret = Mathf.Repeat(e, 1f) < 0.55f || letters < m_Typing.Length;
            m_ChatRow.gameObject.SetActive(true);
            m_ChatRow.anchoredPosition = new Vector2(ChatLeft, -(ChatTop + m_ChatBottom + 8f));
            m_InputText.text = m_Typing.Substring(0, letters) + (caret ? "|" : "");
            if (e > 0.25f + m_Typing.Length * PerLetter + 0.35f)
            {
                AddLine(0, m_TypingWho.name, m_Typing);
                m_Typing = null;
                m_ChatRow.gameObject.SetActive(false);
            }
        }

        void UpdateTags()
        {
            foreach (var w in m_Walkers)
            {
                if (w.tag == null)
                {
                    w.tag = Box("Tag " + w.name, m_Canvas, m_Round2, new Color(0f, 0f, 0f, 0.28f));
                    w.tag.anchorMin = w.tag.anchorMax = Vector2.zero;
                    w.tag.pivot = new Vector2(0.5f, 0f);
                    w.tag.SetSiblingIndex(0); // under the chat
                    var label = Label("Name", w.tag, 13f, FontStyle.Normal, new Color(1f, 1f, 1f, 0.92f));
                    label.text = w.name;
                    float width = label.preferredWidth;
                    label.rectTransform.anchoredPosition = new Vector2(6f, -2f);
                    label.rectTransform.sizeDelta = new Vector2(width + 2f, 16f);
                    w.tag.sizeDelta = new Vector2(width + 12f, 21f);
                    w.tagGroup = w.tag.gameObject.AddComponent<CanvasGroup>();
                }
                Vector3 v = m_Cam.WorldToViewportPoint(w.root.position + Vector3.up * 2.05f);
                bool show = w.shown && v.z > 0.3f && v.z < 60f;
                w.tag.gameObject.SetActive(show);
                if (!show) continue;
                w.tag.anchoredPosition = new Vector2(v.x * Width / Css, v.y * Height / Css);
                float scale = Mathf.Clamp(6f / Mathf.Max(v.z, 1f), 0.55f, 1.15f);
                w.tag.localScale = Vector3.one * scale;
                w.tagGroup.alpha = v.z > 40f ? Mathf.Max(0f, 1f - (v.z - 40f) / 20f) : 1f;
            }
        }
    }
}
#endif
