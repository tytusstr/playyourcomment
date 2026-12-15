using UnityEditor;

namespace PlayYourComment
{
    /// <summary>Tools > Play Your Comment > Record Reel: plays the world as a short vertical video (see ReelDirector).</summary>
    static class ReelMenu
    {
        [MenuItem("Tools/Play Your Comment/Record Reel")]
        static void RecordReel()
        {
            if (EditorApplication.isPlaying) return;
            ReelDirector.Request(1);
            EditorApplication.EnterPlaymode();
        }

        [MenuItem("Tools/Play Your Comment/Record Platform Reel")]
        static void RecordPlatform()
        {
            if (EditorApplication.isPlaying) return;
            ReelDirector.Request(3);
            EditorApplication.EnterPlaymode();
        }

        [MenuItem("Tools/Play Your Comment/Platform Reel Cover")]
        static void PlatformCover()
        {
            if (EditorApplication.isPlaying) return;
            ReelDirector.Request(4);
            EditorApplication.EnterPlaymode();
        }

        [MenuItem("Tools/Play Your Comment/Record Day 1 Edit")]
        static void RecordDay1()
        {
            if (EditorApplication.isPlaying) return;
            ReelDirector.Request(2);
            EditorApplication.EnterPlaymode();
        }
    }
}
