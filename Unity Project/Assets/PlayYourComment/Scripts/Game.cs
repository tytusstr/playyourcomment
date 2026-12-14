using System.Collections;
using UnityEngine;

namespace PlayYourComment
{
    /// <summary>
    /// Starts the world: the endless floor, you in the middle of it, and on phones the touch
    /// controls. (The scene holds only this, the sun and the fog; see Editor/ProjectSetup.cs.)
    /// </summary>
    public class Game : MonoBehaviour
    {
        void Awake()
        {
            bool phone = WebPage.IsMobile;
            // Quality levels (Project Settings > Quality): 0 = Mobile, 1 = PC.
            QualitySettings.SetQualityLevel(phone ? 0 : 1, true);

            var floor = EndlessFloor.Create(Resources.Load<Material>("FloorMaterial"));
            BrickPlatform.Create(); // where everyone starts
            var player = Player.Create();
            floor.follow = player.transform;
#if UNITY_EDITOR
            // Tools > Play Your Comment > Record Reel (editor only).
            if (ReelDirector.Requested) { ReelDirector.Begin(player, floor); return; }
#endif

            if (phone) player.touch = TouchControls.Create();
            Online.Create(); // joins the online server once you press Enter

            StartCoroutine(TellPageWhenDrawn());
        }

        // The page swaps its loading bar for Enter once the first picture is on screen.
        static IEnumerator TellPageWhenDrawn()
        {
            yield return new WaitForEndOfFrame();
            WebPage.Ready();
        }
    }
}
