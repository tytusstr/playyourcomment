using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

namespace PlayYourComment
{
    /// <summary>
    /// The character model (Resources/Human.fbx, CC0 by Quaternius), sized to a person's height,
    /// standing on the ground, blending idle / walk / run by how fast it moves.
    /// </summary>
    public class CharacterBody : MonoBehaviour
    {
        public const float Height = 1.75f;
        public const float WalkClipSpeed = 1.6f; // metres per second the walk clip looks like
        public const float RunClipSpeed = 5f;

        PlayableGraph m_Graph;
        AnimationMixerPlayable m_Mixer;
        AnimationClipPlayable m_Walk, m_Run;
        float m_Speed;

        /// <summary>Puts a character under parent. Its own player only sees its shadow.</summary>
        public static CharacterBody Create(Transform parent, Material material, bool shadowOnly)
        {
            var prefab = Resources.Load<GameObject>("Human");
            if (prefab == null) { Debug.LogError("Character model (Resources/Human) is missing."); return null; }
            var model = Instantiate(prefab, parent, false);
            model.name = "Character";
            var body = model.AddComponent<CharacterBody>();

            foreach (var r in model.GetComponentsInChildren<Renderer>())
            {
                if (material != null) r.sharedMaterial = material;
                r.shadowCastingMode = shadowOnly ? UnityEngine.Rendering.ShadowCastingMode.ShadowsOnly : UnityEngine.Rendering.ShadowCastingMode.On;
                if (r is SkinnedMeshRenderer skinned) skinned.updateWhenOffscreen = true;
            }
            body.FitToHeight();
            body.StartAnimations();
            return body;
        }

        // Scales the model to Height and stands its feet on the ground.
        void FitToHeight()
        {
            var renderers = GetComponentsInChildren<Renderer>();
            if (renderers.Length == 0) return;
            Bounds b = renderers[0].bounds;
            foreach (var r in renderers) b.Encapsulate(r.bounds);
            if (b.size.y > 0.01f) transform.localScale *= Height / b.size.y;
            b = renderers[0].bounds;
            foreach (var r in renderers) b.Encapsulate(r.bounds);
            transform.position += Vector3.up * (transform.parent != null ? transform.parent.position.y - b.min.y : -b.min.y);
        }

        static AnimationClip FindClip(AnimationClip[] clips, string name)
        {
            foreach (var c in clips) if (c.name == name || c.name.EndsWith("|" + name)) return c;
            return null;
        }

        void StartAnimations()
        {
            var animator = GetComponent<Animator>();
            if (animator == null) animator = gameObject.AddComponent<Animator>();
            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;

            var clips = Resources.LoadAll<AnimationClip>("Human");
            var idle = FindClip(clips, "Idle");
            var walk = FindClip(clips, "Walk");
            var run = FindClip(clips, "Run");
            if (idle == null || walk == null || run == null)
            {
                Debug.LogError("Character animations not found (Idle / Walk / Run).");
                return;
            }

            m_Graph = PlayableGraph.Create("Character");
            m_Graph.SetTimeUpdateMode(DirectorUpdateMode.GameTime);
            m_Mixer = AnimationMixerPlayable.Create(m_Graph, 3);
            m_Graph.Connect(AnimationClipPlayable.Create(m_Graph, idle), 0, m_Mixer, 0);
            m_Walk = AnimationClipPlayable.Create(m_Graph, walk);
            m_Run = AnimationClipPlayable.Create(m_Graph, run);
            m_Graph.Connect(m_Walk, 0, m_Mixer, 1);
            m_Graph.Connect(m_Run, 0, m_Mixer, 2);
            m_Mixer.SetInputWeight(0, 1f);
            AnimationPlayableOutput.Create(m_Graph, "Body", animator).SetSourcePlayable(m_Mixer);
            m_Graph.Play();
        }

        /// <summary>How fast the character is moving along the ground (metres per second).</summary>
        public void SetSpeed(float speed)
        {
            m_Speed = Mathf.MoveTowards(m_Speed, speed, Time.deltaTime * 12f);
        }

        void Update()
        {
            if (!m_Graph.IsValid()) return;
            float s = m_Speed;
            float idle, walk, run;
            if (s <= WalkClipSpeed) { walk = Mathf.Clamp01(s / WalkClipSpeed); idle = 1f - walk; run = 0f; }
            else { run = Mathf.Clamp01((s - WalkClipSpeed) / (RunClipSpeed - WalkClipSpeed)); walk = 1f - run; idle = 0f; }
            m_Mixer.SetInputWeight(0, idle);
            m_Mixer.SetInputWeight(1, walk);
            m_Mixer.SetInputWeight(2, run);
            // Feet keep pace with the ground.
            m_Walk.SetSpeed(Mathf.Clamp(s / WalkClipSpeed, 0.6f, 2f));
            m_Run.SetSpeed(Mathf.Clamp(s / RunClipSpeed, 0.7f, 1.6f));
        }

        void OnDestroy()
        {
            if (m_Graph.IsValid()) m_Graph.Destroy();
        }
    }
}
