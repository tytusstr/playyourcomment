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
    /// The "Day 1" reel (vertical 1080×1920, 30 fps, 17 s, one continuous camera move): three
    /// different people (picked at random from the characters) standing in the empty world. The
    /// camera drifts in from far away, circles them as they start to wander about, spirals up
    /// high to show how empty it all is, swoops back down to circle one of them, then pulls away
    /// to leave them small on the endless floor. Tools > Play Your Comment > Record Day 1 Edit.
    /// </summary>
    public class ReelDay1 : MonoBehaviour
    {
        const int Width = 1080, Height = 1920, Fps = 30;
        const float Length = 17f;
        const float StartWalking = 4.5f; // they stand still until here

        class Walker
        {
            public Transform root;
            public CharacterBody body;
            public Vector3 home, target;
            public float yaw, speed, wantSpeed, pause, startAt;
            public bool walking;
        }

        readonly List<Walker> m_Walkers = new List<Walker>();
        Camera m_Cam;
        float m_Time;

        public static void Begin(Player player, EndlessFloor floor)
        {
            player.gameObject.SetActive(false);
            var reel = new GameObject("Day 1 Reel").AddComponent<ReelDay1>();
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

        IEnumerator Record()
        {
            // Three different people, at random.
            var pool = new List<int>();
            for (int i = 0; i < CharacterBody.Characters.Length; i++) pool.Add(i);
            var picked = new List<string>();
            Vector3[] spots = { new Vector3(-1.3f, 0f, 0.4f), new Vector3(1.2f, 0f, 0.9f), new Vector3(0.1f, 0f, -0.9f) };
            float[] facing = { 25f, -40f, 175f };
            for (int i = 0; i < 3; i++)
            {
                int pick = pool[Random.Range(0, pool.Count)];
                pool.Remove(pick);
                picked.Add(CharacterBody.Characters[pick]);
                var root = new GameObject("Walker").transform;
                root.SetPositionAndRotation(spots[i], Quaternion.Euler(0f, facing[i], 0f));
                var w = new Walker { root = root, home = spots[i], yaw = facing[i], startAt = StartWalking + i * 0.7f };
                w.body = CharacterBody.Create(root, shadowOnly: false, pick);
                m_Walkers.Add(w);
            }
            Debug.Log("Day 1 reel characters: " + string.Join(", ", picked));
            for (int i = 0; i < 20; i++) { Step(1f / Fps); yield return null; }

            var rt = new RenderTexture(Width, Height, 24, GraphicsFormat.R8G8B8A8_SRGB) { antiAliasing = 4 };
            m_Cam.targetTexture = rt;
            var frame = new Texture2D(Width, Height, TextureFormat.RGBA32, false);
            string folder = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Reel"));
            Directory.CreateDirectory(folder);
            string path = Path.Combine(folder, "PlayYourComment-day1-" + System.DateTime.Now.ToString("yyyy-MM-dd-HHmmss") + ".mp4");
            var video = new VideoTrackAttributes
            {
                frameRate = new MediaRational(Fps), width = Width, height = Height,
                includeAlpha = false, bitRateMode = VideoBitrateMode.High
            };
            Time.captureFramerate = Fps;
            int frames = Mathf.RoundToInt(Length * Fps);
            m_Time = 0f;
            using (var encoder = new MediaEncoder(path, video))
            {
                for (int f = 0; f < frames; f++)
                {
                    m_Time = f / (float)Fps;
                    Step(1f / Fps);
                    PlaceCamera(m_Time);
                    yield return new WaitForEndOfFrame();
                    var was = RenderTexture.active;
                    RenderTexture.active = rt;
                    frame.ReadPixels(new Rect(0, 0, Width, Height), 0, 0, false);
                    frame.Apply(false);
                    RenderTexture.active = was;
                    encoder.AddFrame(frame);
                    if (f % Fps == 0) EditorUtility.DisplayProgressBar("Recording Day 1 reel", $"{f / Fps} of {Length:0} seconds", f / (float)frames);
                }
            }
            EditorUtility.ClearProgressBar();
            Time.captureFramerate = 0;
            Debug.Log("Reel saved: " + path);
            EditorUtility.RevealInFinder(path);
            EditorApplication.ExitPlaymode();
        }

        // ---- The three people: standing at first, then each wanders a little around their spot ----

        void Step(float dt)
        {
            foreach (var w in m_Walkers)
            {
                if (!w.walking && m_Time >= w.startAt) { w.walking = true; NewTarget(w); }
                Vector3 pos = w.root.position;
                float want = 0f;
                if (w.walking)
                {
                    if (w.pause > 0f) w.pause -= dt;
                    else
                    {
                        Vector3 to = w.target - pos;
                        to.y = 0f;
                        if (to.magnitude < 0.4f) { w.pause = Random.Range(0.6f, 1.6f); NewTarget(w); }
                        else
                        {
                            want = w.wantSpeed;
                            w.yaw = Mathf.MoveTowardsAngle(w.yaw, Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg, 120f * dt);
                        }
                    }
                }
                // Keep a little space between them.
                Vector3 push = Vector3.zero;
                foreach (var o in m_Walkers)
                {
                    if (o == w) continue;
                    Vector3 d = pos - o.root.position; d.y = 0f;
                    if (d.magnitude > 0.01f && d.magnitude < 1.1f) push += d.normalized * (1.1f - d.magnitude);
                }
                w.speed = Mathf.MoveTowards(w.speed, want, 2.5f * dt);
                Vector3 forward = Quaternion.Euler(0f, w.yaw, 0f) * Vector3.forward;
                w.root.SetPositionAndRotation(pos + forward * w.speed * dt + push * dt, Quaternion.Euler(0f, w.yaw, 0f));
                w.body.SetSpeed(w.speed);
            }
        }

        static void NewTarget(Walker w)
        {
            Vector2 p = Random.insideUnitCircle * 3.2f;
            w.target = w.home + new Vector3(p.x, 0f, p.y);
            w.wantSpeed = Random.Range(1.1f, 1.4f); // strolling
        }

        // ---- The camera: one continuous move, each part flowing into the next ----

        Vector3 Group()
        {
            Vector3 sum = Vector3.zero;
            foreach (var w in m_Walkers) sum += w.root.position;
            return sum / m_Walkers.Count;
        }

        void PlaceCamera(float t)
        {
            Vector3 c = Group();
            var shots = new[]
            {
                (from: 0f, to: 3.6f, pose: DriftIn(c, t)),
                (from: 3.6f, to: 8.2f, pose: CircleGroup(c, t)),
                (from: 8.2f, to: 11.4f, pose: SpiralUp(c, t)),
                (from: 11.4f, to: 14.4f, pose: CircleOne(t)),
                (from: 14.4f, to: Length, pose: PullAway(c, t)),
            };
            // Each part blends into the next over 1.2 s.
            Pose pose = shots[0].pose;
            float fov = Fov(0, t);
            for (int i = 1; i < shots.Length; i++)
            {
                float k = Smooth(Mathf.InverseLerp(shots[i].from - 0.6f, shots[i].from + 0.6f, t));
                pose = new Pose(Vector3.Lerp(pose.position, shots[i].pose.position, k), Quaternion.Slerp(pose.rotation, shots[i].pose.rotation, k));
                fov = Mathf.Lerp(fov, Fov(i, t), k);
            }
            // A touch of hand-held drift.
            pose.position += new Vector3(Mathf.PerlinNoise(t * 0.6f, 0.2f) - 0.5f, Mathf.PerlinNoise(0.7f, t * 0.5f) - 0.5f, 0f) * 0.05f;
            m_Cam.fieldOfView = fov;
            m_Cam.transform.SetPositionAndRotation(pose.position, pose.rotation);
        }

        static float Fov(int shot, float t)
        {
            switch (shot)
            {
                case 0: return Mathf.Lerp(34f, 44f, Smooth(Mathf.InverseLerp(0f, 3.6f, t)));
                case 1: return 46f;
                case 2: return 50f;
                case 3: return 44f;
                default: return Mathf.Lerp(48f, 56f, Smooth(Mathf.InverseLerp(14.4f, Length, t)));
            }
        }

        static Pose Look(Vector3 from, Vector3 at) => new Pose(from, Quaternion.LookRotation(at - from));

        // Low over the floor, drifting in from far away toward the three of them standing there.
        static Pose DriftIn(Vector3 c, float t)
        {
            float k = Smooth(Mathf.InverseLerp(0f, 3.6f, t));
            Vector3 pos = c + new Vector3(Mathf.Lerp(2.5f, 1.2f, k), Mathf.Lerp(0.5f, 1.2f, k), Mathf.Lerp(-24f, -7f, k));
            return Look(pos, c + Vector3.up * 1.0f);
        }

        // Circling all three at chest height as they start to wander.
        static Pose CircleGroup(Vector3 c, float t)
        {
            float k = Mathf.InverseLerp(3.6f, 8.2f, t);
            float angle = (170f + Smooth(k) * 190f) * Mathf.Deg2Rad;
            float r = Mathf.Lerp(6.8f, 4.8f, k);
            Vector3 pos = c + new Vector3(Mathf.Sin(angle), 0f, Mathf.Cos(angle)) * r + Vector3.up * Mathf.Lerp(1.2f, 1.6f, k);
            return Look(pos, c + Vector3.up * 1.05f);
        }

        // Spiralling up and out until they're small in all that empty space.
        static Pose SpiralUp(Vector3 c, float t)
        {
            float k = Smooth(Mathf.InverseLerp(8.2f, 11.4f, t));
            float angle = (360f + k * 70f) * Mathf.Deg2Rad;
            Vector3 pos = c + new Vector3(Mathf.Sin(angle), 0f, Mathf.Cos(angle)) * Mathf.Lerp(5f, 13f, k) + Vector3.up * Mathf.Lerp(1.8f, 17f, k);
            return Look(pos, c + Vector3.up * 0.4f);
        }

        // Back down, circling one of them up close.
        Pose CircleOne(float t)
        {
            Vector3 p = m_Walkers[0].root.position;
            float k = Mathf.InverseLerp(11.4f, 14.4f, t);
            float angle = (m_Walkers[0].yaw + 60f + k * 150f) * Mathf.Deg2Rad;
            Vector3 pos = p + new Vector3(Mathf.Sin(angle), 0f, Mathf.Cos(angle)) * 2.6f + Vector3.up * Mathf.Lerp(1.5f, 1.25f, k);
            return Look(pos, p + Vector3.up * 1.3f);
        }

        // Pulling away and up, leaving the three of them small on the endless floor.
        static Pose PullAway(Vector3 c, float t)
        {
            float k = Smooth(Mathf.InverseLerp(14.4f, Length, t));
            Vector3 dir = new Vector3(0.35f, 0f, -1f).normalized;
            Vector3 pos = c + dir * Mathf.Lerp(4f, 22f, k) + Vector3.up * Mathf.Lerp(1.5f, 5.5f, k);
            return Look(pos, c + Vector3.up * Mathf.Lerp(1.1f, 0.2f, k) - dir * 4f * k);
        }

        static float Smooth(float x) => x * x * (3f - 2f * x);
    }
}
#endif
