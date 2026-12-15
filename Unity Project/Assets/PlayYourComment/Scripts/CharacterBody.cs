using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

namespace PlayYourComment
{
    /// <summary>
    /// A character (Resources/Characters: 11 people from Microsoft Rocketbox, MIT licence),
    /// standing on the ground and blending idle / walk / jog / sprint by how fast it moves.
    /// Women use the women's recordings, men the men's.
    /// </summary>
    public class CharacterBody : MonoBehaviour
    {
        /// <summary>Everyone there is to be. A player's character is a number into this list.</summary>
        public static readonly string[] Characters =
        {
            "Female_Adult_04", "Female_Adult_08", "Female_Adult_12", "Female_Adult_17",
            "Male_Adult_01", "Male_Adult_04", "Male_Adult_08", "Male_Adult_12",
            "Male_Adult_16", "Male_Adult_17", "Male_Adult_19",
            "Business_Male_01", "Police_Male_02", // (last: the owner's own, see OwnerSkin)
        };
        /// <summary>The first of the owner's own characters (the suit, then SWAT): never given out at random, and shown only on the proved owner.</summary>
        public const int OwnerSkin = 11;
        /// <summary>One of the owner's own characters.</summary>
        public static bool OwnerOnly(int character) => character >= OwnerSkin;
        /// <summary>What anyone else wearing the owner's character is shown as instead.</summary>
        public const int NotOwnerSkin = 4;
        // The recordings and the speed (m/s) each was recorded moving at, and how fast to play
        // each so the feet keep pace with the ground at that speed.
        static readonly string[] k_Clips = { "idle_neutral_01", "walk_neutral_01", "run_neutral_01", "run_fast_01" };
        // (Walking 1.6 and sprinting 3.9 m/s are exactly these, so each is one recording, not a blend.)
        static readonly float[] k_Speeds = { 0f, 1.6f, 2.9f, 3.9f };
        // (Played a little slower when walking, a little quicker when sprinting, than the ground
        // alone would say: it looks more natural at these speeds.)
        static readonly float[] k_TimeScales = { 1f, 1.35f, 1f, 0.85f };

        /// <summary>A random character number.</summary>
        public static int RandomCharacter() => Random.Range(0, OwnerSkin);

        /// <summary>Any number made into a real character number (numbers from other players are checked here).</summary>
        public static int Valid(int character) => character >= 0 && character < Characters.Length ? character : 0;

        /// <summary>Valid, and the owner's character only on the owner.</summary>
        public static int Valid(int character, bool owner)
        {
            character = Valid(character);
            return OwnerOnly(character) && !owner ? NotOwnerSkin : character;
        }

        PlayableGraph m_Graph;
        AnimationMixerPlayable m_Mixer;
        AnimationClipPlayable[] m_Playables;
        float m_Speed;

        public int Character { get; private set; }

        /// <summary>Puts character number "character" under parent. Its own player only sees its shadow.</summary>
        public static CharacterBody Create(Transform parent, bool shadowOnly, int character)
        {
            character = Valid(character);
            string name = Characters[character];
            var prefab = Resources.Load<GameObject>($"Characters/{name}/{name}");
            if (prefab == null) { Debug.LogError($"Character model (Resources/Characters/{name}) is missing."); return null; }
            var model = Instantiate(prefab, parent, false);
            model.name = "Character";
            var body = model.AddComponent<CharacterBody>();
            body.Character = character;

            ApplyMaterials(model, name);
            foreach (var r in model.GetComponentsInChildren<Renderer>())
            {
                r.shadowCastingMode = shadowOnly ? UnityEngine.Rendering.ShadowCastingMode.ShadowsOnly : UnityEngine.Rendering.ShadowCastingMode.On;
                if (r is SkinnedMeshRenderer skinned) skinned.updateWhenOffscreen = true;
            }
            body.StartAnimations(name.StartsWith("Female") ? "f_" : "m_");
            return body;
        }

        /// <summary>
        /// Gives each part its own material from the character's folder, picked by the model's
        /// material names: "m250_keffiyeh" gets Keffiyeh, "f004_head" Head, and so on (head,
        /// body, the see-through bits like eyelashes, and any extra part such as a headscarf).
        /// </summary>
        public static void ApplyMaterials(GameObject model, string character)
        {
            var found = new System.Collections.Generic.Dictionary<string, Material>();
            Material Load(string part)
            {
                if (found.TryGetValue(part, out var m)) return m;
                m = Resources.Load<Material>($"Characters/{character}/{char.ToUpperInvariant(part[0])}{part.Substring(1)}");
                found[part] = m;
                return m;
            }
            foreach (var r in model.GetComponentsInChildren<Renderer>())
            {
                var mats = r.sharedMaterials;
                for (int i = 0; i < mats.Length; i++)
                {
                    string name = mats[i] != null ? mats[i].name.ToLowerInvariant() : "";
                    int cut = name.IndexOf(' '); // "(Instance)" and the like
                    if (cut >= 0) name = name.Substring(0, cut);
                    int under = name.IndexOf('_');
                    string part = under >= 0 && under < name.Length - 1 ? name.Substring(under + 1) : name;
                    var mat = part.Length > 0 ? Load(part) : null;
                    if (mat == null) mat = Load(name.Contains("head") ? "head" : name.Contains("opacity") ? "opacity" : "body");
                    if (mat == null) Debug.LogWarning($"{character}: no material for part '{name}'.");
                    mats[i] = mat;
                }
                r.sharedMaterials = mats;
            }
        }

        /// <summary>The first real clip in an animation file under Resources/PlayerAnimations.</summary>
        public static AnimationClip LoadClip(string file)
        {
            foreach (var c in Resources.LoadAll<AnimationClip>("PlayerAnimations/" + file))
                if (!c.name.StartsWith("__preview__")) return c;
            return null;
        }

        void StartAnimations(string clipPrefix)
        {
            var animator = GetComponent<Animator>();
            if (animator == null) animator = gameObject.AddComponent<Animator>();
            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;

            m_Graph = PlayableGraph.Create("Character");
            m_Graph.SetTimeUpdateMode(DirectorUpdateMode.GameTime);
            m_Mixer = AnimationMixerPlayable.Create(m_Graph, k_Clips.Length);
            m_Playables = new AnimationClipPlayable[k_Clips.Length];
            for (int i = 0; i < k_Clips.Length; i++)
            {
                var clip = LoadClip(clipPrefix + k_Clips[i]);
                if (clip == null) { Debug.LogError($"Character animation {clipPrefix}{k_Clips[i]} not found."); m_Graph.Destroy(); return; }
                m_Playables[i] = AnimationClipPlayable.Create(m_Graph, clip);
                m_Playables[i].SetSpeed(k_TimeScales[i]);
                m_Graph.Connect(m_Playables[i], 0, m_Mixer, i);
            }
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
            int last = k_Speeds.Length - 1;
            for (int i = 0; i <= last; i++) m_Mixer.SetInputWeight(i, 0f);
            if (s >= k_Speeds[last])
            {
                // Faster than the sprint recording: play it faster still.
                m_Mixer.SetInputWeight(last, 1f);
                m_Playables[last].SetSpeed(k_TimeScales[last] * Mathf.Min(s / k_Speeds[last], 1.5f));
                return;
            }
            m_Playables[last].SetSpeed(k_TimeScales[last]);
            for (int i = 0; i < last; i++)
            {
                if (s > k_Speeds[i + 1]) continue;
                float t = Mathf.InverseLerp(k_Speeds[i], k_Speeds[i + 1], s);
                m_Mixer.SetInputWeight(i, 1f - t);
                m_Mixer.SetInputWeight(i + 1, t);
                break;
            }
        }

        void OnDestroy()
        {
            if (m_Graph.IsValid()) m_Graph.Destroy();
        }
    }
}
