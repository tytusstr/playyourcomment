#if UNITY_WEBGL && !UNITY_EDITOR
using System.Runtime.InteropServices;
#endif

namespace PlayYourComment
{
    /// <summary>Talks to the web page the game runs in (does nothing outside a browser).</summary>
    public static class WebPage
    {
#if UNITY_WEBGL && !UNITY_EDITOR
        [DllImport("__Internal")] static extern void WebPage_Ready();
        [DllImport("__Internal")] static extern int WebPage_Covered();
        [DllImport("__Internal")] static extern int WebPage_PointerLocked();
        [DllImport("__Internal")] static extern int WebPage_IsMobile();
        [DllImport("__Internal")] static extern void WebPage_OnlineState(string mode, int count, int max);
        [DllImport("__Internal")] static extern void WebPage_Notice(string text);
        [DllImport("__Internal")] static extern void WebPage_Lost(string why);
        [DllImport("__Internal")] static extern int WebPage_TestRoom();
        [DllImport("__Internal")] static extern int WebPage_TestMaxPlayers();
        [DllImport("__Internal")] static extern void WebPage_NameChecked(string name);
        [DllImport("__Internal")] static extern void WebPage_TagName(int id, string name);
        [DllImport("__Internal")] static extern void WebPage_Tags(float[] data, int count);
        [DllImport("__Internal")] static extern void WebPage_ChatLine(int kind, string name, string oldName, string text, float age, int crowns);
        [DllImport("__Internal")] static extern void WebPage_ChatClear();
        [DllImport("__Internal")] static extern void WebPage_MyActor(int actor, string session);
        [DllImport("__Internal")] static extern void WebPage_CheckOwner();
        public const bool InBrowser = true;
#else
        static void WebPage_Ready() { }
        static int WebPage_Covered() => 0;
        static int WebPage_PointerLocked() => 0;
        static int WebPage_IsMobile() => 0;
        static void WebPage_OnlineState(string mode, int count, int max) => UnityEngine.Debug.Log($"Online: {mode}, {count}/{max}");
        static void WebPage_Notice(string text) => UnityEngine.Debug.Log("Notice: " + text);
        static void WebPage_Lost(string why) => UnityEngine.Debug.Log("Lost online connection: " + why);
        static int WebPage_TestRoom() => 0;
        static int WebPage_TestMaxPlayers() => 0;
        static void WebPage_NameChecked(string name) => UnityEngine.Debug.Log("Name checked: " + (name.Length > 0 ? name : "(not allowed)"));
        static void WebPage_TagName(int id, string name) { }
        static void WebPage_Tags(float[] data, int count) { }
        static void WebPage_ChatLine(int kind, string name, string oldName, string text, float age, int crowns) => UnityEngine.Debug.Log($"Chat ({kind}): {name}: {text}");
        static void WebPage_ChatClear() { }
        static void WebPage_MyActor(int actor, string session) { }
        static void WebPage_CheckOwner() { }
        public const bool InBrowser = false;
#endif

        static bool s_Told;

        /// <summary>Tells the page the game is running, so it swaps the loading bar for Enter. Safe to call often.</summary>
        public static void Ready()
        {
            if (s_Told) return;
            s_Told = true;
            WebPage_Ready();
        }

        /// <summary>True while the page's loading / Enter screen still covers the game.</summary>
        public static bool Covered => WebPage_Covered() != 0;

        /// <summary>True while the browser has the mouse pointer captured (for looking around).</summary>
        public static bool PointerLocked => WebPage_PointerLocked() != 0;

        /// <summary>True on a phone or tablet (outside a browser: never).</summary>
        public static bool IsMobile => WebPage_IsMobile() != 0;

        /// <summary>Online or offline (or connecting), and how many are online out of how many fit (-1: not known yet).</summary>
        public static void OnlineState(string mode, int count, int max) => WebPage_OnlineState(mode, count, max);

        /// <summary>A short message shown on screen for a few seconds.</summary>
        public static void Notice(string text) => WebPage_Notice(text);

        /// <summary>You've dropped out of online ("lost": the connection went; "away": idle too long). The page offers to reconnect.</summary>
        public static void Lost(string why) => WebPage_Lost(why);

        /// <summary>A test room number (0 = the real one). Only a copy of the site on this computer can set it.</summary>
        public static int TestRoom => WebPage_TestRoom();

        /// <summary>A smaller player limit for testing the full server (0 = the normal one; test rooms only).</summary>
        public static int TestMaxPlayers => WebPage_TestMaxPlayers();

        /// <summary>The answer to the page's name check: the cleaned name, or "" if it isn't allowed.</summary>
        public static void NameChecked(string name) => WebPage_NameChecked(name);

        /// <summary>The (already checked) name for a name tag.</summary>
        public static void TagName(int id, string name) => WebPage_TagName(id, name);

        /// <summary>Where each name tag goes this frame: id, x, y (0–1 across the screen, from bottom left) and distance, for "count" tags.</summary>
        public static void Tags(float[] data, int count) => WebPage_Tags(data, count);
    
        /// <summary>A chat line for the page to show: kind (Chat.Kind), names, text, how many seconds ago, and which names get a crown (1: name, 2: old name).</summary>
        public static void ChatLine(int kind, string name, string oldName, string text, float age, int crowns) => WebPage_ChatLine(kind, name, oldName, text, age, crowns);

        public static void ChatClear() => WebPage_ChatClear();

        /// <summary>Who you are in the online room (-1 when offline), so the owner's page can prove it's them.</summary>
        public static void MyActor(int actor, string session) => WebPage_MyActor(actor, session);

        /// <summary>Asks the page to look up who the owner is right now (answered with Online.OwnerInfo).</summary>
        public static void CheckOwner() => WebPage_CheckOwner();
    }
}
