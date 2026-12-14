using UnityEngine;

namespace PlayYourComment
{
    /// <summary>
    /// Your footsteps: a step sound every stride while you walk on the ground (longer strides
    /// when running). Sounds: Resources/Footsteps (Kenney Impact Sounds, CC0).
    /// </summary>
    public class Footsteps : MonoBehaviour
    {
        const float WalkStride = 0.8f;  // metres between steps (a real walking step)
        const float RunStride = 1.45f;  // (a sprinting step)
        const float Volume = 0.45f;

        AudioSource m_Source;
        AudioClip[] m_Clips;
        float m_Travelled;
        int m_Last = -1;

        // Sprinting: a step each time one of your character's feet comes down (so the sound
        // lands with the animation). Its feet and how high each is (above the character's root).
        Transform m_Root, m_LeftFoot, m_RightFoot;
        readonly Foot m_Left = new Foot(), m_Right = new Foot();
        bool m_SaidFeet;
        class Foot { public float low = float.MaxValue, high = float.MinValue; public bool raised; }

        /// <summary>Times the sprinting steps from this character's feet ("Bip01 L Foot" / "Bip01 R Foot").</summary>
        public void FollowFeet(Transform body)
        {
            m_Root = body;
            foreach (var t in body.GetComponentsInChildren<Transform>())
            {
                if (t.name.EndsWith("L Foot")) m_LeftFoot = t;
                else if (t.name.EndsWith("R Foot")) m_RightFoot = t;
            }
            if (m_LeftFoot == null || m_RightFoot == null) Debug.LogWarning("Footsteps: feet not found on " + body.name);
        }

        // True when this foot has just come down (it was clearly up, and now it's at the bottom of its swing).
        bool Landed(Transform foot, Foot f)
        {
            float y = m_Root.InverseTransformPoint(foot.position).y;
            float dt = Time.deltaTime;
            f.low = Mathf.Min(y, f.low + 0.25f * dt);   // the lowest and highest it's been lately
            f.high = Mathf.Max(y, f.high - 0.25f * dt);
            float range = f.high - f.low;
            if (range < 0.05f) return false;
            if (y > f.low + 0.45f * range) f.raised = true;
            else if (f.raised && y < f.low + 0.12f * range) { f.raised = false; return true; }
            return false;
        }

        public static Footsteps Create(GameObject player)
        {
            var steps = player.AddComponent<Footsteps>();
            steps.m_Clips = Resources.LoadAll<AudioClip>("Footsteps");
            steps.m_Source = player.AddComponent<AudioSource>();
            steps.m_Source.playOnAwake = false;
            steps.m_Source.spatialBlend = 0f; // your own feet: not placed in 3D
            return steps;
        }

        /// <summary>Called every frame with how fast you're moving along the ground.</summary>
        // Landing from a jump or a fall makes a step too.
        bool m_WasGrounded = true;
        float m_AirTime;

        public void Step(float speed, bool grounded, float walkSpeed, float runSpeed)
        {
            if (!grounded) m_AirTime += Time.deltaTime;
            else
            {
                if (!m_WasGrounded && m_AirTime > 0.15f)
                {
                    Play(0.9f);
                    m_Travelled = 0f;
                    m_Left.raised = m_Right.raised = false; // (no second step from the feet a moment later)
                }
                m_AirTime = 0f;
            }
            m_WasGrounded = grounded;

            // (Always watch the feet, so they're ready the moment a sprint starts.)
            bool leftDown = m_LeftFoot != null && Landed(m_LeftFoot, m_Left);
            bool rightDown = m_RightFoot != null && Landed(m_RightFoot, m_Right);
            // Walking or sprinting: a step each time a foot comes down, so the sound matches the animation.
            bool sprinting = speed > 0.2f && m_LeftFoot != null && m_RightFoot != null;
            if (sprinting)
            {
                if (grounded && (leftDown || rightDown)) { Play(Mathf.Lerp(0.7f, 1f, Mathf.InverseLerp(walkSpeed, runSpeed, speed))); if (!m_SaidFeet) { m_SaidFeet = true; Debug.Log("Footsteps: steps timed by the feet"); } }
                m_Travelled = 0f;
                return;
            }
            if (!grounded || speed < 0.2f)
            {
                // Standing still: the next move starts with a step soon.
                m_Travelled = Mathf.Min(m_Travelled, WalkStride * 0.6f);
                return;
            }
            float stride = Mathf.Lerp(WalkStride, RunStride, Mathf.InverseLerp(walkSpeed, runSpeed, speed));
            m_Travelled += speed * Time.deltaTime;
            if (m_Travelled < stride) return;
            m_Travelled -= stride;
            Play(Mathf.Lerp(0.7f, 1f, Mathf.InverseLerp(walkSpeed, runSpeed, speed))); // louder when sprinting
        }

        void Play(float loudness)
        {
            if (m_Clips == null || m_Clips.Length == 0) return;
            int i = Random.Range(0, m_Clips.Length);
            if (i == m_Last && m_Clips.Length > 1) i = (i + 1) % m_Clips.Length; // never the same twice
            m_Last = i;
            m_Source.pitch = Random.Range(0.92f, 1.08f);
            m_Source.PlayOneShot(m_Clips[i], Volume * loudness);
        }
    }
}
