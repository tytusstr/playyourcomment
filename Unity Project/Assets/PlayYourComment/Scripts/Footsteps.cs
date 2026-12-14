using UnityEngine;

namespace PlayYourComment
{
    /// <summary>
    /// Your footsteps: a step sound every stride while you walk on the ground (longer strides
    /// when running). Sounds: Resources/Footsteps (Kenney Impact Sounds, CC0).
    /// </summary>
    public class Footsteps : MonoBehaviour
    {
        const float WalkStride = 0.72f; // metres between steps (a real walking step)
        const float RunStride = 1.45f;  // (a sprinting step)
        const float Volume = 0.45f;

        AudioSource m_Source;
        AudioClip[] m_Clips;
        float m_Travelled;
        int m_Last = -1;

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
        public void Step(float speed, bool grounded, float walkSpeed, float runSpeed)
        {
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
