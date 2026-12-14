using System.IO;
using UnityEditor;
using UnityEngine;

namespace PlayYourComment.Editor
{
    /// <summary>
    /// Saves pictures of the character to CharacterPictures/ in the project folder: standing
    /// (front, side, back), as the game draws it.
    /// </summary>
    public static class CharacterPicture
    {
        [MenuItem("Tools/Play Your Comment/Save Character Pictures")]
        public static void Save()
        {
            ProjectSetup.SetUp(); // makes sure the materials are up to date
            Directory.CreateDirectory("CharacterPictures");
            foreach (string name in CharacterBody.Characters)
            {
                var model = Object.Instantiate(Resources.Load<GameObject>($"Characters/{name}/{name}"));
                model.hideFlags = HideFlags.HideAndDontSave;
                CharacterBody.ApplyMaterials(model, name);
                Pose(model, (name.StartsWith("Female") ? "f_" : "m_") + "idle_neutral_01", 0.5f);
                Shoot(name + "-front", 180f);
                Object.DestroyImmediate(model);
            }
            Debug.Log("Character pictures saved: " + Path.GetFullPath("CharacterPictures"));
        }

        static void Pose(GameObject model, string clip, float time)
        {
            model.transform.position = Vector3.zero;
            CharacterBody.LoadClip(clip).SampleAnimation(model, time);
        }

        static void Shoot(string name, float yaw)
        {
            var camGo = new GameObject("Picture Camera") { hideFlags = HideFlags.HideAndDontSave };
            var cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = ProjectSetup.Sky;
            cam.fieldOfView = 30f;
            var rt = new RenderTexture(600, 900, 24) { antiAliasing = 4 };
            cam.targetTexture = rt;
            var dir = Quaternion.Euler(6f, yaw, 0f) * Vector3.forward;
            cam.transform.position = new Vector3(0f, 0.95f, 0f) - dir * 4.6f;
            cam.transform.rotation = Quaternion.LookRotation(dir);

            // The floor under the feet shows whether the character stands on the ground.
            var ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
            ground.hideFlags = HideFlags.HideAndDontSave;
            ground.GetComponent<Renderer>().sharedMaterial = Resources.Load<Material>("FloorMaterial");

            cam.Render();
            RenderTexture.active = rt;
            var tex = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
            tex.Apply();
            File.WriteAllBytes($"CharacterPictures/{name}.png", tex.EncodeToPNG());
            RenderTexture.active = null;
            cam.targetTexture = null;
            Object.DestroyImmediate(tex);
            Object.DestroyImmediate(rt);
            Object.DestroyImmediate(ground);
            Object.DestroyImmediate(camGo);
        }
    }
}
