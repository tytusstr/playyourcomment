#if UNITY_EDITOR
// Editor only: this file isn't part of the website build at all.
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.Media;
using UnityEngine;
using UnityEngine.Experimental.Rendering;

namespace PlayYourComment
{
    /// <summary>
    /// Makes a short video for Instagram Reels / TikTok / Shorts (vertical 1080×1920, 30 fps):
    /// a crowd of players wandering the empty floor while the camera glides through a few shots.
    /// Start it with Tools > Play Your Comment > Record Reel. The video is saved to the Reel folder
    /// next to Assets, and Unity leaves Play mode when it's done.
    /// </summary>
    public class ReelDirector : MonoBehaviour
    {
        const string RequestKey = "PlayYourComment.RecordReel";
        const int Width = 1080, Height = 1920, Fps = 30;
        const float Length = 20f;   // seconds of video
        const int Crowd = 11;       // how many players wander about
        const float Area = 9f;      // they stay within this distance of the middle

        public static bool Requested => SessionState.GetInt(RequestKey, 0) != 0;
        /// <summary>0: nothing, 1: the crowd reel, 2: the Day 1 edit (ReelDay1), 3: the platform reel (ReelPlatform), 4: its cover pictures.</summary>
        public static void Request(int style) => SessionState.SetInt(RequestKey, style);

        class Walker
        {
            public Transform root;
            public CharacterBody body;
            public Vector3 target;
            public float speed, wantSpeed, pause, yaw;
        }

        readonly List<Walker> m_Walkers = new List<Walker>();
        Camera m_Cam;
        Vector3 m_Center;

        /// <summary>Called by Game instead of the normal start when a reel was asked for.</summary>
        public static void Begin(Player player, EndlessFloor floor)
        {
            int style = SessionState.GetInt(RequestKey, 0);
            Request(0);
            if (style == 2) { ReelDay1.Begin(player, floor); return; }
            if (style == 3) { ReelPlatform.Begin(player, floor); return; }
            if (style == 4) { ReelPlatform.BeginCover(player, floor); return; }
            player.gameObject.SetActive(false); // no first-person view, no footsteps
            var director = new GameObject("Reel Director").AddComponent<ReelDirector>();
            var cam = new GameObject("Reel Camera");
            cam.AddComponent<AudioListener>();
            director.m_Cam = cam.AddComponent<Camera>();
            director.m_Cam.fieldOfView = 52f;
            director.m_Cam.nearClipPlane = 0.1f;
            director.m_Cam.farClipPlane = 450f;
            director.m_Cam.clearFlags = CameraClearFlags.SolidColor;
            director.m_Cam.backgroundColor = RenderSettings.fogColor;
            floor.follow = cam.transform;
            director.StartCoroutine(director.Record());
        }

        IEnumerator Record()
        {
            Random.InitState(7); // the same reel every time (change the number for a different crowd)
            for (int i = 0; i < Crowd; i++) AddWalker();
            // Let everyone get going before the camera rolls.
            for (int i = 0; i < 90; i++) { Step(1f / Fps); yield return null; }

            var rt = new RenderTexture(Width, Height, 24, GraphicsFormat.R8G8B8A8_SRGB) { antiAliasing = 4 };
            m_Cam.targetTexture = rt;
            var frame = new Texture2D(Width, Height, TextureFormat.RGBA32, false);
            string folder = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Reel"));
            Directory.CreateDirectory(folder);
            string path = Path.Combine(folder, "PlayYourComment-reel-" + System.DateTime.Now.ToString("yyyy-MM-dd-HHmmss") + ".mp4");

            var video = new VideoTrackAttributes
            {
                frameRate = new MediaRational(Fps),
                width = Width,
                height = Height,
                includeAlpha = false,
                bitRateMode = VideoBitrateMode.High
            };
            Time.captureFramerate = Fps; // every frame is exactly 1/30 s, however long it takes to draw
            int frames = Mathf.RoundToInt(Length * Fps);
            using (var encoder = new MediaEncoder(path, video))
            {
                for (int f = 0; f < frames; f++)
                {
                    Step(1f / Fps);
                    PlaceCamera(f / (float)Fps);
                    yield return new WaitForEndOfFrame();
                    var was = RenderTexture.active;
                    RenderTexture.active = rt;
                    frame.ReadPixels(new Rect(0, 0, Width, Height), 0, 0, false);
                    frame.Apply(false);
                    RenderTexture.active = was;
                    encoder.AddFrame(frame);
                    if (f % Fps == 0) EditorUtility.DisplayProgressBar("Recording reel", $"{f / Fps} of {Length:0} seconds", f / (float)frames);
                }
            }
            EditorUtility.ClearProgressBar();
            Time.captureFramerate = 0;
            Debug.Log("Reel saved: " + path);
            EditorUtility.RevealInFinder(path);
            EditorApplication.ExitPlaymode();
        }

        // ---- The crowd: everyone strolls to a spot, sometimes stops, sometimes jogs ----

        void AddWalker()
        {
            var root = new GameObject("Walker").transform;
            Vector2 p = Random.insideUnitCircle * Area;
            root.position = new Vector3(p.x, 0f, p.y);
            var w = new Walker { root = root, yaw = Random.Range(0f, 360f) };
            w.body = CharacterBody.Create(root, shadowOnly: false, CharacterBody.RandomCharacter());
            NewTarget(w);
            m_Walkers.Add(w);
        }

        static void NewTarget(Walker w)
        {
            Vector2 p = Random.insideUnitCircle * Area;
            w.target = new Vector3(p.x, 0f, p.y);
            float r = Random.value;
            w.wantSpeed = r < 0.15f ? 2.9f : r < 0.25f ? 2.1f : Random.Range(1.2f, 1.5f); // mostly walking
            w.pause = Random.value < 0.3f ? Random.Range(0.8f, 2.5f) : 0f;
        }

        void Step(float dt)
        {
            Vector3 sum = Vector3.zero;
            foreach (var w in m_Walkers)
            {
                Vector3 pos = w.root.position;
                Vector3 to = w.target - pos;
                float want = w.wantSpeed;
                if (w.pause > 0f) { w.pause -= dt; want = 0f; }
                else if (to.magnitude < 0.6f) { NewTarget(w); }

                // Don't walk into each other.
                Vector3 push = Vector3.zero;
                foreach (var o in m_Walkers)
                {
                    if (o == w) continue;
                    Vector3 d = pos - o.root.position;
                    float m = d.magnitude;
                    if (m > 0.01f && m < 1.2f) push += d / m * (1.2f - m);
                }

                Vector3 dir = (to.normalized + push * 1.5f);
                dir.y = 0f;
                if (want > 0f && dir.sqrMagnitude > 0.0001f)
                {
                    float targetYaw = Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg;
                    w.yaw = Mathf.MoveTowardsAngle(w.yaw, targetYaw, 140f * dt);
                }
                w.speed = Mathf.MoveTowards(w.speed, want, 3f * dt);
                Vector3 forward = Quaternion.Euler(0f, w.yaw, 0f) * Vector3.forward;
                w.root.SetPositionAndRotation(pos + forward * w.speed * dt + push * dt, Quaternion.Euler(0f, w.yaw, 0f));
                w.body.SetSpeed(w.speed);
                sum += w.root.position;
            }
            Vector3 center = sum / Mathf.Max(1, m_Walkers.Count);
            m_Center = m_Center == Vector3.zero ? center : Vector3.Lerp(m_Center, center, 1f - Mathf.Exp(-0.8f * dt));
        }

        // ---- The camera: three shots that flow into each other ----
        //  0–7 s   low and close, circling through the crowd at about waist height
        //  6–13 s  rising up and out until the whole crowd is small on the endless floor
        // 12–20 s  swooping back down behind one player and following them, horizon ahead

        void PlaceCamera(float t)
        {
            Pose a = LowOrbit(t), b = Crane(t), c = Follow(t);
            float ab = Smooth(Mathf.InverseLerp(5.5f, 8f, t));
            float bc = Smooth(Mathf.InverseLerp(11.5f, 14.5f, t));
            Vector3 pos = Vector3.Lerp(Vector3.Lerp(a.position, b.position, ab), c.position, bc);
            Quaternion rot = Quaternion.Slerp(Quaternion.Slerp(a.rotation, b.rotation, ab), c.rotation, bc);
            m_Cam.transform.SetPositionAndRotation(pos, rot);
            m_Cam.fieldOfView = Mathf.Lerp(Mathf.Lerp(48f, 40f, ab), 58f, bc);
        }

        Pose LowOrbit(float t)
        {
            float angle = (25f + t * 16f) * Mathf.Deg2Rad;
            float radius = Mathf.Lerp(7.5f, 5.5f, t / 7f);
            Vector3 pos = m_Center + new Vector3(Mathf.Sin(angle), 0f, Mathf.Cos(angle)) * radius + Vector3.up * Mathf.Lerp(0.9f, 1.3f, t / 7f);
            return new Pose(pos, Quaternion.LookRotation(m_Center + Vector3.up * 1.1f - pos));
        }

        Pose Crane(float t)
        {
            float k = Smooth(Mathf.InverseLerp(6f, 13f, t));
            float angle = (25f + 6f * 16f + (t - 6f) * 7f) * Mathf.Deg2Rad;
            float radius = Mathf.Lerp(6f, 17f, k);
            Vector3 pos = m_Center + new Vector3(Mathf.Sin(angle), 0f, Mathf.Cos(angle)) * radius + Vector3.up * Mathf.Lerp(1.5f, 13f, k);
            return new Pose(pos, Quaternion.LookRotation(m_Center + Vector3.up * 0.6f - pos));
        }

        Pose Follow(float t)
        {
            var w = m_Walkers[0];
            Quaternion heading = Quaternion.Euler(0f, w.yaw, 0f);
            float k = Smooth(Mathf.InverseLerp(14f, 20f, t));
            // Just behind and above the shoulder, easing back and up to show the floor going on forever.
            Vector3 offset = heading * new Vector3(0.7f, Mathf.Lerp(1.9f, 2.6f, k), Mathf.Lerp(-2.6f, -4.2f, k));
            Vector3 pos = w.root.position + offset;
            Vector3 look = w.root.position + heading * Vector3.forward * 6f + Vector3.up * 1.2f;
            return new Pose(pos, Quaternion.LookRotation(look - pos));
        }

        static float Smooth(float x) => x * x * (3f - 2f * x);

        void Awake()
        {
            // Walker 0 is the one the last shot follows: make sure they're walking, not jogging.
            StartCoroutine(KeepLeadWalking());
        }

        IEnumerator KeepLeadWalking()
        {
            while (true)
            {
                if (m_Walkers.Count > 0) { m_Walkers[0].wantSpeed = 1.4f; m_Walkers[0].pause = 0f; }
                yield return null;
            }
        }
    }
}
#endif
