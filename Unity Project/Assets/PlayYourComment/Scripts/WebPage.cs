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
        public const bool InBrowser = true;
#else
        static void WebPage_Ready() { }
        static int WebPage_Covered() => 0;
        static int WebPage_PointerLocked() => 0;
        static int WebPage_IsMobile() => 0;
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
    }
}
