using UnityEditor;
using UnityEngine;

namespace PlayYourComment.Editor
{
    /// <summary>Saves a few pictures of the F1 car (Reel/car-*.png), to check how it looks.</summary>
    public static class CarPicture
    {
        [MenuItem("Tools/Play Your Comment/Save Car Pictures")]
        static void Save()
        {
            var root = new GameObject("Car Picture Rig");
            try
            {
                var body = CarBody.Create(root.transform);
                foreach (var t in body.GetComponentsInChildren<MeshRenderer>())
                    Debug.Log($"Car part {t.name}: {t.bounds.center} size {t.bounds.size}");
                var b = new Bounds(root.transform.position, Vector3.zero);
                foreach (var r in body.GetComponentsInChildren<Renderer>()) b.Encapsulate(r.bounds);
                Debug.Log($"Car bounds {b.center} size {b.size}");
                body.Drive(0f, 18f, 0f);
                var sun = new GameObject("Sun").AddComponent<Light>();
                sun.transform.SetParent(root.transform);
                sun.type = LightType.Directional; sun.intensity = 1.2f;
                sun.transform.rotation = Quaternion.Euler(50f, -30f, 0f);
                var cam = new GameObject("Cam").AddComponent<Camera>();
                cam.transform.SetParent(root.transform);
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = new Color(0.86f, 0.875f, 0.89f);
                cam.fieldOfView = 35f;
                var rt = new RenderTexture(1200, 700, 24);
                cam.targetTexture = rt;
                string folder = System.IO.Path.GetFullPath("Reel");
                System.IO.Directory.CreateDirectory(folder);
                var shots = new[] { (35f, 14f, 9.5f), (150f, 12f, 9.5f), (90f, 4f, 8f), (0f, 60f, 9f), (-10f, 14f, 9f), (90f, 8f, 3.2f), (30f, 25f, 3.2f) };
                for (int i = 0; i < shots.Length; i++)
                {
                    var (yaw, pitch, dist) = shots[i];
                    var rot = Quaternion.Euler(pitch, yaw + 180f, 0f);
                    Vector3 look = i >= 5 ? new Vector3(0f, 0.75f, -0.3f) : b.center;
                    cam.transform.SetPositionAndRotation(look - rot * Vector3.forward * dist, rot);
                    cam.Render();
                    RenderTexture.active = rt;
                    var tex = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
                    tex.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
                    System.IO.File.WriteAllBytes($"{folder}/car-{i}.png", tex.EncodeToPNG());
                    Object.DestroyImmediate(tex);
                }
                RenderTexture.active = null;
                cam.targetTexture = null;
                rt.Release();
                Debug.Log("Car pictures saved");
            }
            finally { Object.DestroyImmediate(root); }
        }
    }
}
