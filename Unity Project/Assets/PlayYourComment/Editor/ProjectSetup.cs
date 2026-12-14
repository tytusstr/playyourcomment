using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace PlayYourComment.Editor
{
    /// <summary>
    /// Makes the world scene, the materials and the web settings from code, so they're always
    /// the same. Runs before every website build (Tools > Play Your Comment > Build Website).
    /// </summary>
    public static class ProjectSetup
    {
        public const string ScenePath = "Assets/Scenes/World.unity";
        const string Resources = "Assets/PlayYourComment/Resources";
        // The plain sky; the floor fades into it at the horizon.
        public static readonly Color Sky = new Color(0.86f, 0.875f, 0.89f);

        [MenuItem("Tools/Play Your Comment/Set Up Scene")]
        public static void SetUp()
        {
            MakeMaterials();
            MakeScene();
            ApplyPlayerSettings();
            AssetDatabase.SaveAssets();
            Debug.Log("Play Your Comment: scene and settings set up.");
        }

        static Material MakeMaterial(string name, Color color, float smoothness, Texture texture)
        {
            string path = $"{Resources}/{name}.mat";
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, path);
            }
            mat.shader = shader;
            mat.SetColor("_BaseColor", color);
            mat.SetFloat("_Smoothness", smoothness);
            mat.SetFloat("_Metallic", 0f);
            mat.SetTexture("_BaseMap", texture);
            mat.enableInstancing = true;
            EditorUtility.SetDirty(mat);
            return mat;
        }

        static void MakeMaterials()
        {
            MakeMaterial("FloorMaterial", Color.white, 0.05f, null);
            var skin = AssetDatabase.LoadAssetAtPath<Texture2D>($"{Resources}/HumanSkin.png");
            MakeMaterial("CharacterMaterial", Color.white, 0.15f, skin);
        }

        static void MakeScene()
        {
            // Updates the scene in place (rebuilding the file each time made Unity ask to reload it).
            EditorSceneManager.SaveOpenScenes();
            bool exists = System.IO.File.Exists(ScenePath);
            var scene = exists
                ? EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single)
                : EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            foreach (var root in scene.GetRootGameObjects()) Object.DestroyImmediate(root);

            var sun = new GameObject("Sun").AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.color = new Color(1f, 0.97f, 0.92f);
            sun.intensity = 1f;
            sun.shadows = LightShadows.Soft;
            sun.shadowStrength = 0.55f;
            sun.transform.rotation = Quaternion.Euler(52f, -35f, 0f);
            RenderSettings.sun = sun;

            new GameObject("Game").AddComponent<Game>();

            // Plain light sky, soft even light, and fog that hides where the floor ends.
            RenderSettings.skybox = null;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.78f, 0.8f, 0.83f);
            RenderSettings.ambientEquatorColor = new Color(0.7f, 0.71f, 0.72f);
            RenderSettings.ambientGroundColor = new Color(0.55f, 0.55f, 0.55f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = Sky;
            RenderSettings.fogStartDistance = 35f;
            RenderSettings.fogEndDistance = 320f;
            RenderSettings.defaultReflectionMode = DefaultReflectionMode.Custom;

            const string lightingPath = "Assets/Scenes/World Lighting.lighting";
            var lighting = AssetDatabase.LoadAssetAtPath<LightingSettings>(lightingPath);
            if (lighting == null)
            {
                lighting = new LightingSettings { name = "World Lighting" };
                AssetDatabase.CreateAsset(lighting, lightingPath);
            }
            lighting.bakedGI = false;
            lighting.realtimeGI = false;
            lighting.autoGenerate = false;
            Lightmapping.lightingSettings = lighting;

            EditorSceneManager.SaveScene(scene, ScenePath);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
        }

        public static void ApplyPlayerSettings()
        {
            PlayerSettings.companyName = "Tytus Strickland";
            PlayerSettings.productName = "Play Your Comment";
            PlayerSettings.SplashScreen.show = false;
            PlayerSettings.SplashScreen.showUnityLogo = false;
            PlayerSettings.WebGL.template = "PROJECT:PlayYourComment";
            PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Gzip;
            PlayerSettings.WebGL.decompressionFallback = true;
            PlayerSettings.WebGL.dataCaching = true;
            PlayerSettings.WebGL.nameFilesAsHashes = true;
            PlayerSettings.WebGL.showDiagnostics = false;
        }
    }

    /// <summary>Import settings for the character: looping idle / walk / run, crisp colours.</summary>
    class CharacterImport : AssetPostprocessor
    {
        const string Model = "Assets/PlayYourComment/Resources/Human.fbx";
        const string Skin = "Assets/PlayYourComment/Resources/HumanSkin.png";

        void OnPreprocessModel()
        {
            if (assetPath != Model) return;
            var importer = (ModelImporter)assetImporter;
            importer.animationType = ModelImporterAnimationType.Generic;
            importer.materialImportMode = ModelImporterMaterialImportMode.None; // we use our own
            importer.importCameras = false;
            importer.importLights = false;
        }

        void OnPreprocessAnimation()
        {
            if (assetPath != Model) return;
            var importer = (ModelImporter)assetImporter;
            if (importer.clipAnimations != null && importer.clipAnimations.Length > 0) return;
            var clips = importer.defaultClipAnimations;
            foreach (var clip in clips)
            {
                bool loop = clip.name.EndsWith("Idle") || clip.name.EndsWith("Walk") || clip.name.EndsWith("Run");
                clip.loopTime = loop;
                clip.lockRootPositionXZ = true;
                clip.lockRootHeightY = false;
            }
            importer.clipAnimations = clips;
        }

        void OnPreprocessTexture()
        {
            if (assetPath != Skin) return;
            var importer = (TextureImporter)assetImporter;
            importer.filterMode = FilterMode.Point; // a tiny colour chart; keep its colours sharp
            importer.mipmapEnabled = false;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
        }
    }
}
