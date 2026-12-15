#if UNITY_EDITOR
// Editor only: this file isn't part of the website build at all.
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.Media;
using Unity.Collections;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.UI;
using Random = UnityEngine.Random;

namespace PlayYourComment
{
    /// <summary>
    /// The platform reel (vertical 1080×1920, 30 fps, 29.5 s), for Instagram, timed to the Day 1
    /// voiceover (word times in Reel/Day1-voiceover-words.txt). The sound is Reel/Day1-audio.wav:
    /// the voiceover with the riser (Reel/Riser-viral.mp3, its quiet first 0.9 s cut) under it, so the
    /// riser's cut lands on the floor bursting in. Tools > Play Your Comment > Record Platform Reel.
    ///  0–4.05 s   completely empty while the riser builds
    ///  4.05       the floor bursts in as the riser peaks: tiles shoot up from the middle in a
    ///             ripple out to the horizon, landing with a bounce
    ///  4.4        the riser cuts (right after "...added to the website"): a camera punch
    ///  4.7–10.2   slowly turning over the empty world
    ///  10.3–12.6  the platform rises as the camera swings round it ("...a spawn platform")
    ///  12.6       Emma spawns on it ("...that you can spawn on")
    ///  13.45–14.5 her look flips through a few characters ("a few player options")
    ///  14.7–15.1  Jake and Ryan arrive as the camera pulls back
    ///  16.2       the buttons pop in ("some basic buttons")
    ///  17.45–19.7 Jake types in the chat ("a text chat so you can talk to each other")
    ///  19.9–23.6  two race down the stairs and back; "playyourcomment.com" shows as it's said
    ///  23.6–26    everyone jumps ("Comment what you want for day 2")
    ///  25.8–29.5  pulling up and away ("...don't forget to follow")
    /// The chat, buttons and name tags are drawn here the way the website draws them.
    /// </summary>
    public class ReelPlatform : MonoBehaviour
    {
        const int Width = 1080, Height = 1920, Fps = 30;
        const float Length = 29.65f;
        // Right after "...to follow": cut to black, with the snap sound (mixed into Day1-audio.wav).
        const float BlackAt = 28.585f;
        const float Css = 3f; // the overlay is laid out in phone (CSS) pixels: 360 × 640
        const float RiseFrom = 10.3f, RiseTo = 12.6f;
        // The pause after "...decide" (2.48–2.935 s of the voiceover) is cut out of the sound
        // (Day1-audio.wav) and skipped here too, so everything after it comes 0.455 s sooner, in step.
        // All the times in this file are the voiceover's own, before the cut.
        const float CutAt = 2.48f, CutLength = 0.455f;
        const float Drop = 4.05f;      // the floor bursts in, as the riser peaks...
        const float RiserEnd = 4.4f;   // ...and the riser cuts (Day1-audio.wav is mixed to this)
        const float TileReach = 120f;  // tiles out to here; the fog takes over beyond
        const float WaveTime = 0.9f;   // seconds for the ripple to reach the farthest tile
        const float TileRise = 0.55f;  // seconds for each tile to shoot up and land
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

        static bool s_Cover;

        /// <summary>The reel's cover: still pictures (1080×1920) instead of the video.</summary>
        public static void BeginCover(Player player, EndlessFloor floor) { s_Cover = true; Begin(player, floor); }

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

            // Emma spawns as the platform settles, then tries on a few looks.
            At(12.6f, () => Arrive(m_Maya, false));
            At(13.45f, () => Wear(m_Maya, 10));
            At(13.8f, () => Wear(m_Maya, 3));
            At(14.15f, () => Wear(m_Maya, 6));
            At(14.5f, () => Wear(m_Maya, 1));
            At(14.7f, () => Arrive(m_Jay, false));
            At(15.05f, () => Arrive(m_Leo, false));

            // Free to move about; the buttons pop in; Jake types in the chat.
            At(15.6f, () => m_Maya.wander = true);
            At(15.9f, () => m_Leo.wander = true);
            At(16.2f, () => m_Jay.wander = true);
            At(16.2f, ShowButtons);
            At(16.9f, () => Jump(m_Leo));
            Type(17.45f, m_Jay, "race u down the stairs");

            // The race: down the front stairs and back up again.
            At(19.9f, () => Go(m_Jay, 3.9f, new Vector3(0.5f, 0f, 3.4f), new Vector3(0.5f, 0f, 7.6f)));
            At(20.0f, () => Go(m_Leo, 3.9f, new Vector3(-0.5f, 0f, 3.4f), new Vector3(-0.5f, 0f, 7.9f)));
            At(22.4f, () => Go(m_Jay, 3.9f, new Vector3(0.5f, 0f, 3.0f), new Vector3(0.9f, 0f, 0.6f)));
            At(22.5f, () => Go(m_Leo, 3.9f, new Vector3(-0.5f, 0f, 3.0f), new Vector3(-0.3f, 0f, 1.5f)));
            At(21.9f, () => Go(m_Maya, 1.6f, new Vector3(-1.0f, 0f, 0.2f)));
            At(24.3f, () => { Face(m_Jay, 200f); Face(m_Leo, 150f); Face(m_Maya, 60f); });
            Say(23.9f, m_Leo, "67");

            // Everyone hops about, each in their own time ("Comment what you want for day 2").
            At(24.45f, () => Jump(m_Leo));
            At(24.85f, () => Jump(m_Maya));
            At(25.2f, () => Jump(m_Leo));
            At(25.4f, () => Jump(m_Jay));
            At(25.9f, () => Jump(m_Maya));
            At(26.2f, () => Jump(m_Jay));
            At(26.5f, () => { m_Maya.wander = m_Jay.wander = m_Leo.wander = true; });

            // Captions, timed to the voiceover's words (force-aligned: Reel/Day1-voiceover-words.txt),
            // each up 0.04 s before its first word, and cleared in the pauses.
            Captions(
                (0.17f, "DAY 1 OF"), (0.84f, "LETTING THE"), (1.22f, "COMMENT SECTION"), (1.94f, "DECIDE"), (2.55f, null),
                (2.96f, "WHAT GETS"), (3.38f, "ADDED TO"), (3.76f, "THE WEBSITE"), (4.45f, null),
                (5.01f, "WHATEVER THE"), (5.52f, "TOP COMMENT"), (6.16f, "IS ON"), (6.42f, "THIS VIDEO"),
                (7.08f, "I WILL ADD"), (7.56f, "FOR DAY 2"), (8.25f, null),
                (8.93f, "TO SET"), (9.29f, "THINGS UP"), (9.87f, "I SET UP"), (10.35f, "A SPAWN"),
                (10.87f, "PLATFORM"), (11.6f, null), (11.77f, "THAT YOU"), (12.07f, "CAN SPAWN ON"), (12.95f, null),
                (13.42f, "A FEW"), (13.75f, "PLAYER OPTIONS"), (14.85f, null),
                (15.53f, "AND SOME"), (15.91f, "BASIC BUTTONS"), (16.9f, null),
                (17.67f, "AND A"), (17.97f, "TEXT CHAT"), (18.59f, "SO YOU CAN"), (18.99f, "TALK TO"),
                (19.35f, "EACH OTHER"), (19.95f, null),
                (20.61f, "YOU CAN"), (20.89f, "CHECK OUT"), (21.25f, "WHAT I HAVE"), (21.71f, "SO FAR AT"),
                (22.39f, "PLAYYOURCOMMENT.COM"), (24.0f, null),
                (24.16f, "COMMENT WHAT"), (24.62f, "YOU WANT"), (24.96f, "FOR DAY 2"), (25.6f, null),
                (25.74f, "AND IF YOU"), (26.12f, "WANT TO SEE"), (26.46f, "WHAT HAPPENS"), (26.92f, "NEXT"), (27.35f, null),
                (27.46f, "DON'T FORGET"), (27.90f, "TO FOLLOW"), (28.7f, null));
            At(22.41f, Confetti); // around the website's name
            At(BlackAt, () => { m_Black.gameObject.SetActive(true); m_Black.SetAsLastSibling(); });
        }

        // ---------------------------------------------------------------- the camera

        void PlaceCamera(float t)
        {
            var shots = new (float from, float blend, Func<float, Pose> pose)[]
            {
                (0f, 0f, Empty),
                (10.1f, 1.2f, Rise),
                (12.5f, 1.1f, MeetThem),
                (15.5f, 1.2f, Circle),
                (19.8f, 1.2f, Race),
                (23.7f, 1.1f, Hero),
                (25.8f, 1.4f, PullAway),
            };
            float[] fovs = { 62f, 60f, 56f, 64f, 66f, 68f, 64f }; // (vertical: wide enough to feel made for a phone)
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
            // The drop: a quick punch in and a jolt, settling over about a second.
            float since = t - RiserEnd;
            if (since > 0f)
            {
                float hit = Mathf.Exp(-since * 4.5f);
                fov -= 7f * hit * Mathf.Min(1f, since * 12f);
                pose.position += new Vector3(Mathf.PerlinNoise(t * 22f, 9f) - 0.5f, Mathf.PerlinNoise(4f, t * 22f) - 0.5f, 0f) * 0.35f * hit;
            }
            m_Cam.fieldOfView = fov;
            m_Cam.transform.SetPositionAndRotation(pose.position, pose.rotation);
        }

        static Pose Look(Vector3 from, Vector3 at) => new Pose(from, Quaternion.LookRotation(at - from));
        static Vector3 Around(float degrees, float radius) => new Vector3(Mathf.Sin(degrees * Mathf.Deg2Rad), 0f, Mathf.Cos(degrees * Mathf.Deg2Rad)) * radius;

        // High and far, slowly turning and sinking as the floor spreads out and stretches away.
        static Pose Empty(float t)
        {
            float k = Smooth(Mathf.InverseLerp(0f, 10.6f, t));
            Vector3 pos = Around(Mathf.Lerp(150f, 200f, k), Mathf.Lerp(24f, 22f, k)) + Vector3.up * Mathf.Lerp(11f, 7.5f, k);
            return Look(pos, new Vector3(0f, 0.5f, 0f));
        }

        // Swinging round the platform and closing in as it comes up out of the ground.
        Pose Rise(float t)
        {
            float k = Smooth(Mathf.InverseLerp(10.1f, 13f, t));
            Vector3 pos = Around(Mathf.Lerp(200f, 335f, k), Mathf.Lerp(22f, 8.5f, k)) + Vector3.up * Mathf.Lerp(7.5f, 4f, k);
            return Look(pos, new Vector3(0f, Mathf.Lerp(m_Platform.position.y * 0.5f + 0.5f, 1.8f, k), 0f));
        }

        // In front of Emma as she spawns and tries on looks, then easing back as the others arrive.
        Pose MeetThem(float t)
        {
            float k = Smooth(Mathf.InverseLerp(14.3f, 15.6f, t));
            Vector3 all = (HeadOf(m_Maya) + HeadOf(m_Jay) + HeadOf(m_Leo)) / 3f;
            Vector3 head = Vector3.Lerp(HeadOf(m_Maya), all, k);
            float side = Mathf.Lerp(-0.3f, 0.3f, Mathf.InverseLerp(12.5f, 15.6f, t));
            // Low and back enough to see her whole body standing on the platform, rising to the
            // old framing (heads low enough to clear the chat) as the others arrive.
            Vector3 pos = head + new Vector3(side, Mathf.Lerp(-0.3f, 0.1f, k), Mathf.Lerp(3.6f, 5.2f, k));
            return Look(pos, head + new Vector3(0f, Mathf.Lerp(-0.6f, 0.55f, k), 0f));
        }

        // Circling the three of them as they start moving about.
        Pose Circle(float t)
        {
            float k = Mathf.InverseLerp(15.5f, 19.9f, t);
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
            float k = Mathf.InverseLerp(23.7f, 27f, t);
            Vector3 c = Group();
            Vector3 pos = c + Around(Mathf.Lerp(-10f, 20f, k), 4.6f) + Vector3.up * 0.8f;
            return Look(pos, c + Vector3.up * 1.9f);
        }

        // Pulling up and away until the platform is small in the endless world.
        Pose PullAway(float t)
        {
            float k = Smooth(Mathf.InverseLerp(25.8f, Length, t));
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
            m_FogStart = RenderSettings.fogStartDistance;
            m_FogEnd = RenderSettings.fogEndDistance;
            m_Platform = GameObject.Find("Brick Platform").transform;
            SetPlatform(Sunk);

            var rt = new RenderTexture(Width, Height, 24, GraphicsFormat.R8G8B8A8_SRGB) { antiAliasing = 4 };
            m_Cam.targetTexture = rt;
            BuildTiles();
            BuildOverlay();
            BuildButtons();
            BuildCaption();
            Script();
            m_Events.Sort((a, b) => a.t.CompareTo(b.t));
            for (int i = 0; i < 10; i++) yield return null;

            var frame = new Texture2D(Width, Height, TextureFormat.RGBA32, false);
            string folder = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Reel"));
            Directory.CreateDirectory(folder);
            if (s_Cover) { yield return Cover(rt, frame, folder); yield break; }
            string path = Path.Combine(folder, "PlayYourComment-platform-" + DateTime.Now.ToString("yyyy-MM-dd-HHmmss") + ".mp4");
            var video = new VideoTrackAttributes
            {
                frameRate = new MediaRational(Fps), width = Width, height = Height,
                includeAlpha = false, bitRateMode = VideoBitrateMode.High
            };
            Time.captureFramerate = Fps;
            int frames = Mathf.RoundToInt((Length - CutLength) * Fps);
            float[] voice = LoadVoiceover(out int rate);
            var audio = new AudioTrackAttributes { sampleRate = new MediaRational(rate), channelCount = 1, language = "en" };
            int perFrame = rate / Fps;
            using (var encoder = voice != null ? new MediaEncoder(path, video, audio) : new MediaEncoder(path, video))
            using (var samples = new NativeArray<float>(perFrame, Allocator.Persistent))
            {
                for (int f = 0; f < frames; f++)
                {
                    m_Time = f / (float)Fps;
                    if (m_Time >= CutAt) m_Time += CutLength; // (the cut pause)
                    Tick(1f / Fps);
                    yield return new WaitForEndOfFrame();
                    var was = RenderTexture.active;
                    RenderTexture.active = rt;
                    frame.ReadPixels(new Rect(0, 0, Width, Height), 0, 0, false);
                    frame.Apply(false);
                    RenderTexture.active = was;
                    encoder.AddFrame(frame);
                    if (voice != null)
                    {
                        var chunk = samples;
                        for (int i = 0; i < perFrame; i++) { int at = f * perFrame + i; chunk[i] = at < voice.Length ? voice[at] : 0f; }
                        encoder.AddSamples(chunk);
                    }
                    if (f % Fps == 0) EditorUtility.DisplayProgressBar("Recording platform reel", $"{f / Fps} of {Length:0} seconds", f / (float)frames);
                }
            }
            EditorUtility.ClearProgressBar();
            Time.captureFramerate = 0;
            RenderSettings.fogStartDistance = m_FogStart;
            RenderSettings.fogEndDistance = m_FogEnd;
            Debug.Log("Reel saved: " + path + (voice != null ? " (with the voiceover)" : " (no voiceover found)"));
            EditorApplication.ExitPlaymode();
        }

        // Reel/Day1-audio.wav: plain 16-bit PCM, mono (the voiceover with the riser mixed in).
        static float[] LoadVoiceover(out int rate)
        {
            rate = 48000;
            string file = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Reel", "Day1-audio.wav"));
            if (!File.Exists(file)) return null;
            byte[] b = File.ReadAllBytes(file);
            int pos = 12, channels = 1, bits = 16;
            while (pos + 8 <= b.Length)
            {
                string id = System.Text.Encoding.ASCII.GetString(b, pos, 4);
                int size = BitConverter.ToInt32(b, pos + 4);
                if (id == "fmt ") { channels = BitConverter.ToInt16(b, pos + 10); rate = BitConverter.ToInt32(b, pos + 12); bits = BitConverter.ToInt16(b, pos + 22); }
                if (id == "data")
                {
                    if (bits != 16 || channels != 1) { Debug.LogError("The voiceover must be 16-bit mono."); return null; }
                    size = Mathf.Min(size, b.Length - pos - 8);
                    var v = new float[size / 2];
                    for (int i = 0; i < v.Length; i++) v[i] = BitConverter.ToInt16(b, pos + 8 + i * 2) / 32768f;
                    return v;
                }
                pos += 8 + size + (size & 1);
            }
            return null;
        }

        void Tick(float dt)
        {
            while (m_Events.Count > 0 && m_Events[0].t <= m_Time) { var e = m_Events[0]; m_Events.RemoveAt(0); e.act(); }
            float k = Mathf.InverseLerp(RiseFrom, RiseTo, m_Time);
            SetPlatform(Mathf.Lerp(Sunk, 0f, 1f - (1f - k) * (1f - k) * (1f - k))); // eases to a stop
            foreach (var w in m_Walkers) Move(w, dt);
            PlaceCamera(m_Time);
            BurstGround(m_Time);
            SweepFog(m_Time);
            UpdateTyping();
            UpdateTags();
            UpdatePops();
            UpdateCaption();
            UpdateConfetti(dt);
        }

        void SetPlatform(float y)
        {
            m_Platform.position = new Vector3(0f, y, 0f);
            Physics.SyncTransforms();
        }

        // Nothing at first; on the riser's cut the floor bursts in. Every 4 m tile of it (out to
        // TileReach) shoots up from below in a ripple from the middle, overshoots a touch and
        // settles; then the real endless floor takes over (it lines up with them exactly) and the
        // fog's edge sweeps on out to the horizon.
        Renderer m_Floor;
        readonly List<(Transform tile, float at)> m_Tiles = new List<(Transform, float)>();
        float m_FogStart, m_FogEnd;
        bool m_Burst, m_Settled;

        void BuildTiles()
        {
            m_Floor = GameObject.Find("Floor Picture").GetComponent<Renderer>();
            m_Floor.enabled = false;
            m_Platform.gameObject.SetActive(false); // (it would show through the missing floor)
            var mesh = new Mesh { name = "Reel Tile" };
            float t = EndlessFloor.Tile;
            mesh.vertices = new[] { new Vector3(0, 0, 0), new Vector3(0, 0, t), new Vector3(t, 0, t), new Vector3(t, 0, 0) };
            mesh.uv = new[] { new Vector2(0, 0), new Vector2(0, 1), new Vector2(1, 1), new Vector2(1, 0) };
            mesh.normals = new[] { Vector3.up, Vector3.up, Vector3.up, Vector3.up };
            mesh.triangles = new[] { 0, 1, 2, 0, 2, 3 };
            mesh.RecalculateBounds();
            var parent = new GameObject("Reel Tiles").transform;
            int n = Mathf.CeilToInt(TileReach / t);
            for (int x = -n; x < n; x++)
                for (int z = -n; z < n; z++)
                {
                    Vector3 corner = new Vector3(x * t, 0f, z * t);
                    float d = new Vector2(corner.x + t / 2f, corner.z + t / 2f).magnitude;
                    if (d > TileReach) continue;
                    var go = new GameObject("Tile", typeof(MeshFilter), typeof(MeshRenderer));
                    go.transform.SetParent(parent, false);
                    go.transform.position = corner;
                    go.GetComponent<MeshFilter>().sharedMesh = mesh;
                    var r = go.GetComponent<MeshRenderer>();
                    r.sharedMaterial = m_Floor.sharedMaterial;
                    r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    go.SetActive(false);
                    // A little randomness in when each one goes, so the ring isn't too perfect.
                    float at = Drop + WaveTime * Mathf.Pow(d / TileReach, 0.75f) + Random.Range(0f, 0.06f);
                    m_Tiles.Add((go.transform, at));
                }
            RenderSettings.fogEndDistance = TileReach + 5f; // (the tiles' edge stays hidden in the fog)
        }

        void BurstGround(float t)
        {
            if (m_Settled) return;
            bool all = true;
            foreach (var (tile, at) in m_Tiles)
            {
                float k = (t - at) / TileRise;
                if (k < 1f) all = false;
                if (k <= 0f) { if (tile.gameObject.activeSelf) tile.gameObject.SetActive(false); continue; }
                if (!tile.gameObject.activeSelf) tile.gameObject.SetActive(true);
                k = Mathf.Min(1f, k);
                float b = k - 1f; // ease out with a bounce over the top
                float up = 1f + 2.70158f * b * b * b + 1.70158f * b * b;
                Vector3 p = tile.position;
                tile.position = new Vector3(p.x, Mathf.LerpUnclamped(-3.5f, 0f, up), p.z);
                // and a quick tumble flat
                tile.rotation = Quaternion.Euler(Mathf.Lerp(-35f, 0f, Smooth(k)), 0f, 0f);
            }
            if (all && t > Drop)
            {
                // Swap to the real floor (identical) and let the fog sweep on out to the horizon.
                m_Settled = true;
                m_Floor.enabled = true;
                Destroy(m_Tiles[0].tile.parent.gameObject);
                m_Platform.gameObject.SetActive(true);
                Physics.SyncTransforms();
                m_SettledAt = t;
            }
        }
        float m_SettledAt = -1f;

        void SweepFog(float t)
        {
            if (m_SettledAt < 0f) return;
            float k = Smooth(Mathf.Clamp01((t - m_SettledAt) / 1.4f));
            RenderSettings.fogEndDistance = Mathf.Lerp(TileReach + 5f, m_FogEnd, k);
            RenderSettings.fogStartDistance = m_FogStart;
        }

        // Swaps someone's look (the character picker in Settings).
        static void Wear(Walker w, int character)
        {
            var body = CharacterBody.Create(w.root, shadowOnly: false, character);
            if (body == null) return;
            Destroy(w.body.gameObject);
            w.body = body;
            w.body.SetSpeed(w.speed);
        }

        // ---------------------------------------------------------------- the cover

        // Plays the story up to everyone standing on the risen platform, hides the overlay, then for
        // each camera angle turns the three players nearly (not quite) toward the camera and saves a picture.
        IEnumerator Cover(RenderTexture rt, Texture2D frame, string folder)
        {
            Time.captureFramerate = Fps;
            for (int f = 0; m_Time < 15.4f; f++) { m_Time = f / (float)Fps; Tick(1f / Fps); yield return null; }
            foreach (Transform child in m_Canvas) child.gameObject.SetActive(false); // (no chat, buttons or tags)
            // A big "DAY 1" near the top, inside the 3:4 part Instagram shows on the profile grid.
            var title = Label("Cover title", m_Canvas, 92f, FontStyle.Normal, new Color(1f, 0.13f, 0.16f)); // bright red
            title.font = AssetDatabase.LoadAssetAtPath<Font>("Assets/PlayYourComment/Editor/ReelFonts/Montserrat-ExtraBold.ttf");
            title.text = "DAY 1";
            title.alignment = TextAnchor.MiddleCenter;
            title.horizontalOverflow = HorizontalWrapMode.Overflow;
            title.verticalOverflow = VerticalWrapMode.Overflow;
            var tt = title.rectTransform;
            tt.anchorMin = tt.anchorMax = new Vector2(0.5f, 1f);
            tt.pivot = new Vector2(0.5f, 0.5f);
            tt.sizeDelta = new Vector2(340f, 110f);
            tt.anchoredPosition = new Vector2(0f, -165f);
            title.gameObject.AddComponent<ReelCaptionStroke>();
            title.gameObject.AddComponent<Shadow>().effectColor = new Color(0f, 0f, 0f, 0.35f);
            var angles = new (float around, float dist, float height, float lookUp, float fov)[]
            {
                (-28f, 16.5f, 0.6f, 1.3f, 40f),  // low and further out: the side and the whole staircase
                (-28f, 16.5f, 0.1f, 1.4f, 40f),  // lower still
                (-28f, 16.5f, 1.4f, 1.3f, 40f),  // the last one
            };
            float[] offsets = { 22f, -16f, 27f }; // each looks a little to one side of the camera
            string stamp = DateTime.Now.ToString("yyyy-MM-dd-HHmmss");
            for (int a = 0; a < angles.Length; a++)
            {
                var v = angles[a];
                // Side by side as the camera sees them (none hiding another), slightly staggered.
                Vector3 side = Quaternion.Euler(0f, v.around + 90f, 0f) * Vector3.forward, back = -Around(v.around, 1f);
                float[] across = { -1.45f, 0.05f, 1.4f }, deep = { 0.2f, 0.7f, -0.1f };
                for (int i = 0; i < m_Walkers.Count && i < across.Length; i++)
                {
                    Vector3 spot = side * across[i] + back * deep[i];
                    m_Walkers[i].root.position = new Vector3(spot.x, m_Walkers[i].root.position.y, spot.z);
                }
                Vector3 c = Group();
                Vector3 pos = c + Around(v.around, v.dist) + Vector3.up * v.height;
                m_Cam.fieldOfView = v.fov;
                m_Cam.transform.SetPositionAndRotation(pos, Quaternion.LookRotation(c + Vector3.up * v.lookUp - pos));
                for (int i = 0; i < m_Walkers.Count; i++)
                {
                    var w = m_Walkers[i];
                    Vector3 to = pos - w.root.position;
                    Face(w, Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg + offsets[i % offsets.Length]);
                }
                for (int i = 0; i < 45; i++)
                {
                    foreach (var w in m_Walkers) Move(w, 1f / Fps);
                    yield return null;
                }
                yield return new WaitForEndOfFrame();
                var was = RenderTexture.active;
                RenderTexture.active = rt;
                frame.ReadPixels(new Rect(0, 0, Width, Height), 0, 0, false);
                frame.Apply(false);
                RenderTexture.active = was;
                string path = Path.Combine(folder, $"PlayYourComment-cover-{stamp}-{a + 1}.png");
                File.WriteAllBytes(path, frame.EncodeToPNG());
                Debug.Log("Cover saved: " + path);
            }
            Time.captureFramerate = 0;
            RenderSettings.fogStartDistance = m_FogStart;
            RenderSettings.fogEndDistance = m_FogEnd;
            s_Cover = false;
            Debug.Log("Covers done");
            EditorApplication.ExitPlaymode();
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

        RectTransform m_Canvas, m_ChatList, m_ChatRow, m_Black;
        Text m_InputText;
        Font m_Font;
        Sprite m_Round6, m_Round8, m_Round2;
        readonly List<RectTransform> m_Lines = new List<RectTransform>();
        const float ChatLeft = 14f, ChatTop = 14f, ChatWidth = 280f, ChatFont = 15f, LineGap = 5f;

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

            m_Black = Panel("Black", m_Canvas, new Vector2(0.5f, 0.5f));
            m_Black.anchorMin = Vector2.zero; m_Black.anchorMax = Vector2.one; m_Black.offsetMin = m_Black.offsetMax = Vector2.zero;
            m_Black.gameObject.AddComponent<Image>().color = Color.black;
            m_Black.gameObject.SetActive(false);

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

        // ---- The buttons (settings in the top right, "3 online" in the bottom left) and the address

        RectTransform m_Gear, m_Online;
        readonly List<(RectTransform rt, float from, bool show)> m_Pops = new List<(RectTransform, float, bool)>();

        void BuildButtons()
        {
            var dark = new Color(20 / 255f, 20 / 255f, 22 / 255f, 0.42f);
            m_Gear = Box("Settings button", m_Canvas, RoundSprite(10), dark);
            m_Gear.anchorMin = m_Gear.anchorMax = m_Gear.pivot = new Vector2(1f, 1f);
            m_Gear.sizeDelta = new Vector2(40f, 40f);
            m_Gear.anchoredPosition = new Vector2(-14f, -14f);
            Edge(m_Gear);
            var icon = Panel("Gear", m_Gear, new Vector2(0.5f, 0.5f));
            icon.sizeDelta = new Vector2(18f, 18f);
            var img = icon.gameObject.AddComponent<Image>();
            img.sprite = GearSprite(); img.color = new Color(1f, 1f, 1f, 0.92f); img.raycastTarget = false;

            m_Online = Box("Online count", m_Canvas, m_Round8, dark);
            m_Online.anchorMin = m_Online.anchorMax = m_Online.pivot = new Vector2(0f, 0f);
            m_Online.anchoredPosition = new Vector2(14f, 14f);
            Edge(m_Online);
            var dot = Box("Dot", m_Online, RoundSprite(4), new Color(52 / 255f, 199 / 255f, 89 / 255f));
            dot.anchorMin = dot.anchorMax = dot.pivot = new Vector2(0f, 0.5f);
            dot.sizeDelta = new Vector2(7f, 7f); dot.anchoredPosition = new Vector2(9f, 0f);
            var count = Label("Count", m_Online, 12f, FontStyle.Bold, new Color(1f, 1f, 1f, 0.92f));
            count.text = "3 online";
            count.rectTransform.anchorMin = count.rectTransform.anchorMax = count.rectTransform.pivot = new Vector2(0f, 0.5f);
            count.rectTransform.anchoredPosition = new Vector2(23f, 0f);
            count.rectTransform.sizeDelta = new Vector2(count.preferredWidth + 2f, 14f);
            count.alignment = TextAnchor.MiddleLeft;
            m_Online.sizeDelta = new Vector2(23f + count.preferredWidth + 10f, 26f);

            m_Gear.gameObject.SetActive(false); m_Online.gameObject.SetActive(false);
        }

        static void Edge(RectTransform rt)
        {
            var o = rt.gameObject.AddComponent<Outline>();
            o.effectColor = new Color(1f, 1f, 1f, 0.14f); o.effectDistance = new Vector2(0.4f, -0.4f);
        }

        void ShowButtons() { Pop(m_Gear, true); Pop(m_Online, true); }
        void Pop(RectTransform rt, bool show) { m_Pops.Add((rt, m_Time, show)); if (show) rt.gameObject.SetActive(true); }

        // A quick springy pop in (or shrink away).
        void UpdatePops()
        {
            for (int i = m_Pops.Count - 1; i >= 0; i--)
            {
                var (rt, from, show) = m_Pops[i];
                float k = Mathf.Clamp01((m_Time - from) / (show ? 0.35f : 0.2f));
                float b = k - 1f; // (ease out with a little overshoot)
                float s = show ? 1f + 2.70158f * b * b * b + 1.70158f * b * b : 1f - Smooth(k);
                rt.localScale = Vector3.one * Mathf.Max(0.001f, s);
                var g = rt.GetComponent<CanvasGroup>();
                if (g == null) g = rt.gameObject.AddComponent<CanvasGroup>();
                g.alpha = show ? Mathf.Min(1f, k * 3f) : 1f - k;
                if (k >= 1f) { if (!show) rt.gameObject.SetActive(false); m_Pops.RemoveAt(i); }
            }
        }

        // The website's settings icon (a 24-unit drawing): a ring, a small ring and eight teeth.
        static Sprite GearSprite()
        {
            const int n = 72;
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            var px = new Color32[n * n];
            float unit = n / 24f;
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float ux = (x + 0.5f) / unit - 12f, uy = (y + 0.5f) / unit - 12f;
                    float r = Mathf.Sqrt(ux * ux + uy * uy);
                    float d = Mathf.Min(Mathf.Abs(r - 6.2f) - 0.85f, Mathf.Abs(r - 2.4f) - 0.85f);
                    // Teeth: short thick strokes from r 6.8 to 9.4 at every 45 degrees.
                    float ang = Mathf.Atan2(uy, ux);
                    float nearest = Mathf.Round(ang / (Mathf.PI / 4f)) * (Mathf.PI / 4f);
                    float along = r * Mathf.Cos(ang - nearest), across = Mathf.Abs(r * Mathf.Sin(ang - nearest));
                    float capped = Mathf.Max(across - 1.3f, Mathf.Max(6.8f - along, along - 9.4f));
                    d = Mathf.Min(d, capped);
                    float a = Mathf.Clamp01(0.5f - d * unit);
                    px[y * n + x] = new Color32(255, 255, 255, (byte)(a * 255));
                }
            tex.SetPixels32(px); tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 100f);
        }

        // ---- Captions: bold white words with a thick black edge, a few at a time, as in viral videos

        Text m_Caption;
        float m_CaptionFrom = -1f;
        const float CaptionSize = 24f, CaptionWidth = 324f, CaptionY = 250f; // (CSS px; 250 up from the bottom of 640)

        void BuildCaption()
        {
            var font = AssetDatabase.LoadAssetAtPath<Font>("Assets/PlayYourComment/Editor/ReelFonts/Montserrat-ExtraBold.ttf");
            m_Caption = Label("Caption", m_Canvas, CaptionSize, FontStyle.Normal, Color.white);
            if (font != null) m_Caption.font = font; else Debug.LogError("Caption font not found.");
            var rt = m_Caption.rectTransform;
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = new Vector2(0f, CaptionY);
            m_Caption.alignment = TextAnchor.MiddleCenter;
            m_Caption.gameObject.AddComponent<ReelCaptionStroke>();
            m_Caption.gameObject.SetActive(false);
        }

        void Captions(params (float at, string text)[] lines)
        {
            foreach (var (at, text) in lines) At(at, () => ShowCaption(text));
        }

        void ShowCaption(string text)
        {
            if (text == null) { m_Caption.gameObject.SetActive(false); return; }
            m_Caption.gameObject.SetActive(true);
            m_Caption.text = text;
            float w = m_Caption.preferredWidth;
            m_Caption.rectTransform.sizeDelta = new Vector2(w + 20f, CaptionSize * 1.6f);
            m_CaptionFit = Mathf.Min(1f, CaptionWidth / Mathf.Max(1f, w)); // (long ones shrink to fit)
            m_CaptionFrom = m_Time;
        }
        float m_CaptionFit = 1f;

        void UpdateCaption()
        {
            if (m_Caption == null || !m_Caption.gameObject.activeSelf) return;
            // A quick pop: from a little smaller, just past full size, then settled.
            float k = Mathf.Clamp01((m_Time - m_CaptionFrom) / 0.14f);
            float b = k - 1f;
            float pop = Mathf.Lerp(0.8f, 1f, 1f + 2.2f * b * b * b + 1.2f * b * b);
            m_Caption.rectTransform.localScale = Vector3.one * pop * m_CaptionFit;
        }

        // ---- Confetti: a burst of little paper pieces from round the website's name

        class Piece { public RectTransform rt; public Image img; public Vector2 pos, vel; public float spin, angle, flip, life, age; }
        readonly List<Piece> m_Confetti = new List<Piece>();
        RectTransform m_ConfettiLayer;

        void Confetti()
        {
            if (m_ConfettiLayer == null)
            {
                m_ConfettiLayer = Panel("Confetti", m_Canvas, new Vector2(0.5f, 0f));
                m_ConfettiLayer.SetSiblingIndex(m_Caption.transform.GetSiblingIndex()); // (behind the words)
            }
            Color[] colors =
            {
                new Color(1f, 0.83f, 0.16f), new Color(1f, 0.33f, 0.47f), new Color(0.2f, 0.78f, 1f),
                new Color(0.36f, 0.9f, 0.45f), new Color(1f, 0.55f, 0.15f), new Color(0.66f, 0.45f, 1f), Color.white,
            };
            float half = Mathf.Min(CaptionWidth, m_Caption.preferredWidth * m_CaptionFit) / 2f;
            for (int i = 0; i < 90; i++)
            {
                // From along the words, flying out and up, then fluttering down.
                float x = Random.Range(-half, half);
                float side = Mathf.Sign(x == 0f ? 1f : x);
                Vector2 dir = new Vector2(x / half * 0.9f + Random.Range(-0.35f, 0.35f), Random.Range(0.55f, 1.25f)).normalized;
                var rt = Panel("Piece", m_ConfettiLayer, new Vector2(0.5f, 0.5f));
                bool square = Random.value < 0.3f;
                rt.sizeDelta = square ? new Vector2(5f, 5f) : new Vector2(Random.Range(3.5f, 5f), Random.Range(8f, 11f));
                var img = rt.gameObject.AddComponent<Image>();
                img.color = colors[Random.Range(0, colors.Length)];
                img.raycastTarget = false;
                m_Confetti.Add(new Piece
                {
                    rt = rt, img = img,
                    pos = new Vector2(x, CaptionY + Random.Range(-10f, 10f)),
                    vel = dir * Random.Range(170f, 430f) + new Vector2(side * 30f, 0f),
                    spin = Random.Range(-540f, 540f), angle = Random.Range(0f, 360f),
                    flip = Random.Range(0f, 10f), life = Random.Range(1.5f, 2.2f),
                });
            }
        }

        void UpdateConfetti(float dt)
        {
            for (int i = m_Confetti.Count - 1; i >= 0; i--)
            {
                var p = m_Confetti[i];
                p.age += dt;
                if (p.age > p.life) { Destroy(p.rt.gameObject); m_Confetti.RemoveAt(i); continue; }
                p.vel += new Vector2(0f, -560f) * dt;               // gravity
                p.vel *= Mathf.Exp(-2.6f * dt);                      // air
                p.vel.y = Mathf.Max(p.vel.y, -95f);                  // paper falls slowly
                p.pos += p.vel * dt + new Vector2(Mathf.Sin(p.age * 7f + p.flip) * 22f * dt, 0f);
                p.angle += p.spin * dt;
                p.rt.anchoredPosition = p.pos;
                p.rt.localRotation = Quaternion.Euler(0f, 0f, p.angle);
                p.rt.localScale = new Vector3(Mathf.Cos(p.age * 9f + p.flip), 1f, 1f); // tumbling
                var c = p.img.color; c.a = Mathf.Clamp01((p.life - p.age) / 0.45f); p.img.color = c;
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
