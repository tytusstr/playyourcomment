using System.Collections.Generic;
using UnityEngine;

namespace PlayYourComment
{
    /// <summary>
    /// The online text chat (the same one as the Glass Room's), kept here and drawn by the page
    /// (index.html) in the top-left corner while you're online. Messages travel between players
    /// as NetworkPlayer RPCs; someone joining is announced with a soft bell, a new message with a
    /// short ping. Newcomers get what's already been said from whoever has been there longest.
    /// Everything shown is checked first: plain text only, no longer than MaxLength, and names
    /// go through NameRules like the name tags do.
    /// </summary>
    public static class Chat
    {
        public const int MaxLength = 225, MaxKept = 200;
        /// <summary>At most this many messages from one person every Window seconds (more are ignored by everyone).</summary>
        public const int MaxPerWindow = 3;
        public const float Window = 10f;

        public enum Kind { Message = 0, Joined = 1, Renamed = 2 }

        public struct Line
        {
            public Kind kind;
            public string name, oldName, text;
            public bool crown, oldCrown;
            public float time; // realtime seconds
        }

        static readonly List<Line> s_History = new List<Line>();
        public static IReadOnlyList<Line> History => s_History;
        public static float Age(Line l) => Mathf.Max(0f, Time.realtimeSinceStartup - l.time);

        /// <summary>The Chat switch in Settings (off: hidden, and no message pings).</summary>
        public static bool Enabled = true;

        static AudioSource s_Sound;
        static AudioClip s_JoinClip, s_MessageClip;

        /// <summary>Plain text only: no control characters, single spaces, trimmed, cut to the limit.</summary>
        public static string Clean(string raw)
        {
            if (string.IsNullOrEmpty(raw)) return "";
            var sb = new System.Text.StringBuilder(Mathf.Min(raw.Length, MaxLength));
            bool space = false;
            foreach (char c in raw)
            {
                if (sb.Length >= MaxLength) break;
                if (char.IsWhiteSpace(c) || char.IsControl(c)) { space = sb.Length > 0; continue; }
                if (char.IsSurrogate(c) && sb.Length >= MaxLength - 1) break;
                if (space) sb.Append(' ');
                space = false;
                sb.Append(c);
            }
            return sb.ToString();
        }

        public static void Message(string name, bool crown, string text)
        {
            text = Clean(text);
            if (text.Length == 0) return;
            Add(new Line { kind = Kind.Message, name = name, crown = crown, text = text, time = Time.realtimeSinceStartup });
            if (Enabled) Play(false);
        }

        public static void Joined(string name, bool crown)
        {
            Add(new Line { kind = Kind.Joined, name = name, crown = crown, text = "", time = Time.realtimeSinceStartup });
            Play(true);
        }

        public static void Renamed(string oldName, bool oldCrown, string name, bool crown) =>
            Add(new Line { kind = Kind.Renamed, name = name, crown = crown, oldName = oldName, oldCrown = oldCrown, text = "", time = Time.realtimeSinceStartup });

        /// <summary>Something said before you arrived (sent by someone already there), this many seconds ago.</summary>
        public static void Old(Kind kind, string name, bool crown, string oldName, bool oldCrown, string text, float age)
        {
            if (kind != Kind.Message && kind != Kind.Joined && kind != Kind.Renamed) return;
            text = kind == Kind.Message ? Clean(text) : "";
            if (kind == Kind.Message && text.Length == 0) return;
            if (!float.IsFinite(age)) age = 0f;
            age = Mathf.Clamp(age, 0f, 24f * 3600f);
            Add(new Line { kind = kind, name = name, crown = crown, oldName = oldName, oldCrown = oldCrown, text = text, time = Time.realtimeSinceStartup - age });
        }

        /// <summary>Leaving the online world: the chat starts empty next time.</summary>
        public static void Clear()
        {
            s_History.Clear();
            WebPage.ChatClear();
        }

        static void Add(Line l)
        {
            l.name ??= "";
            l.oldName ??= "";
            s_History.Add(l);
            if (s_History.Count > MaxKept) s_History.RemoveAt(0);
            int crowns = (l.crown ? 1 : 0) | (l.oldCrown ? 2 : 0);
            WebPage.ChatLine((int)l.kind, l.name, l.oldName, l.text, Age(l), crowns);
        }

        /// <summary>Loads the two sounds up front (in a browser, a sound's very first play is silent if it isn't loaded yet).</summary>
        public static void Prepare()
        {
            if (s_Sound == null)
            {
                var go = new GameObject("Chat Sounds");
                Object.DontDestroyOnLoad(go);
                s_Sound = go.AddComponent<AudioSource>();
                s_Sound.playOnAwake = false;
                s_Sound.spatialBlend = 0f;
                s_JoinClip = Resources.Load<AudioClip>("Sounds/Player Joined");
                s_MessageClip = Resources.Load<AudioClip>("Sounds/Chat Message");
                if (s_JoinClip != null) s_JoinClip.LoadAudioData();
                if (s_MessageClip != null) s_MessageClip.LoadAudioData();
            }
        }

        static void Play(bool joined)
        {
            Prepare();
            var clip = joined ? s_JoinClip : s_MessageClip;
            if (clip != null) s_Sound.PlayOneShot(clip, joined ? 0.55f : 0.45f);
        }
    }
}
