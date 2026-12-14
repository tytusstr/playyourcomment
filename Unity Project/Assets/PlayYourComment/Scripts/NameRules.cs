using System.Text;

namespace PlayYourComment
{
    /// <summary>
    /// What a player name may be: 1–16 plain characters (letters, numbers, spaces and _ - . ' ! ?),
    /// and nothing offensive. Used on your own name before it's shared, and again by everyone's
    /// game on every name it shows, so a changed copy of the game can't get a bad name on screen.
    /// </summary>
    public static class NameRules
    {
        public const int MaxLength = 16;

        /// <summary>Keeps only allowed characters, trims and squeezes spaces, and cuts to the length limit.</summary>
        public static string Clean(string raw)
        {
            if (string.IsNullOrEmpty(raw)) return "";
            var sb = new StringBuilder(MaxLength);
            bool space = false;
            foreach (char c in raw)
            {
                if (sb.Length >= MaxLength) break;
                if (c == ' ' || c == '\t')
                {
                    space = sb.Length > 0;
                    continue;
                }
                if (!Allowed(c)) continue;
                if (space && sb.Length < MaxLength - 1) sb.Append(' ');
                space = false;
                sb.Append(c);
            }
            return sb.ToString();
        }

        /// <summary>A cleaned name that's fine to show, or "" if it's empty or offensive.</summary>
        public static string Check(string raw)
        {
            string name = Clean(raw);
            return name.Length == 0 || Offensive(name) ? "" : name;
        }

        /// <summary>What to show for someone else's name: theirs if it passes, otherwise nothing (no tag).</summary>
        public static string ForDisplay(string raw) => Check(raw);

        /// <summary>
        /// The owner's name, kept for the owner alone: any name with it inside, however it's
        /// spelt (TYTUS, T y t u s, Tytuss, 7ytu5, RealTytus...). Everyone else's game hides it
        /// unless the owner has proved who they are (see Online.OwnerInfo).
        /// </summary>
        public const string OwnerName = "tytus";

        public static bool Reserved(string name)
        {
            if (string.IsNullOrEmpty(name)) return false;
            var sb = new StringBuilder(name.Length);
            char last = '\0';
            foreach (char raw in name)
            {
                char c = Unleet(raw);
                if (c < 'a' || c > 'z' || c == last) continue; // letters only, doubled ones once
                sb.Append(c);
                last = c;
            }
            return sb.ToString().Contains(OwnerName);
        }

        static bool Allowed(char c) =>
            (c >= 'a' && c <= 'z') || (c >= 'A' && c <= 'Z') || (c >= '0' && c <= '9') ||
            c == '_' || c == '-' || c == '.' || c == '\'' || c == '!' || c == '?';

        // Spellings people use to slip words past filters: 5h1t, a$$, etc.
        static char Unleet(char c)
        {
            switch (c)
            {
                case '0': return 'o';
                case '1': case '!': return 'i';
                case '3': return 'e';
                case '4': return 'a';
                case '5': return 's';
                case '7': return 't';
                case '8': return 'b';
                case '9': return 'g';
                default: return char.ToLowerInvariant(c);
            }
        }

        // Matched anywhere in the name, even run together with other letters ("xxNIGGERxx").
        // Kept to words that don't turn up inside ordinary words or names.
        static readonly string[] Anywhere =
        {
            "nigger", "nigga", "faggot", "fagot", "retard", "chink", "kike", "wetback", "tranny",
            "gook", "beaner", "raghead", "towelhead", "fuck", "fck", "fuq", "shit", "cunt", "bitch",
            "whore", "slut", "pussy", "penis", "vagina", "boob", "porn", "molest", "pedophile", "paedo",
            "nazi", "hitler", "kkk", "jizz", "dildo", "wank", "bastard", "asshole", "twat", "bollock",
            "horny", "rapist", "killyourself", "kill yourself",
        };

        // Only as a whole word (they're also pieces of ordinary words: class, grape, peacock, Sussex...).
        static readonly string[] WholeWord =
        {
            "ass", "fag", "hoe", "nig", "niger", "spic", "coon", "dyke", "fuk", "cock", "dick", "tit",
            "tits", "cum", "anal", "anus", "arse", "sex", "sexy", "nude", "rape", "pedo", "prick",
            "piss", "kys", "isis", "slave", "terrorist",
            // Not names to pretend to be.
            "admin", "moderator", "mod", "owner", "staff", "official", "support", "system",
        };

        static bool Offensive(string name)
        {
            // Every letter run together (spaces, dots and dashes dropped), with look-alikes undone,
            // and each separate word.
            var all = new StringBuilder(name.Length);
            var word = new StringBuilder(name.Length);
            var words = new System.Collections.Generic.List<string>();
            foreach (char c in name)
            {
                char u = Unleet(c);
                bool letter = u >= 'a' && u <= 'z';
                if (letter) { all.Append(u); word.Append(u); }
                else if (word.Length > 0) { words.Add(word.ToString()); word.Clear(); }
            }
            if (word.Length > 0) words.Add(word.ToString());

            string plain = all.ToString();
            foreach (string bad in Anywhere)
                if (Matches(plain, bad.Replace(" ", ""), whole: false)) return true;
            foreach (string w in words)
                foreach (string bad in WholeWord)
                    if (Matches(w, bad, whole: true) || Matches(w, bad + "s", whole: true)) return true;
            return false;
        }

        // Stretched letters count too ("fuuuuck"): a bad word without doubled letters is also
        // looked for with every run of letters squeezed to one; one with doubles, squeezed to two.
        static bool Matches(string text, string bad, bool whole)
        {
            string squeezed = Squash(text, Squash(bad, 1) == bad ? 1 : 2);
            return whole ? text == bad || squeezed == bad : text.Contains(bad) || squeezed.Contains(bad);
        }

        // Runs of the same letter cut to at most "keep" ("fuuuuck" → "fuck" with 1).
        static string Squash(string s, int keep)
        {
            var sb = new StringBuilder(s.Length);
            int run = 0;
            for (int i = 0; i < s.Length; i++)
            {
                run = i > 0 && s[i] == s[i - 1] ? run + 1 : 1;
                if (run <= keep) sb.Append(s[i]);
            }
            return sb.ToString();
        }
    }
}
