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
            MakeNetworkPlayer();
            MakeScene();
            ApplyPlayerSettings();
            AssetDatabase.SaveAssets();
            Debug.Log("Play Your Comment: scene and settings set up.");
        }

        // The stand-in each online player gets (Resources/NetworkPlayer, spawned by Online.cs).
        // Photon finds it by itself (it lists every prefab with a NetworkObject).
        // Nobody else can take over your character ("Allow State Authority Override" off), and it
        // goes away when you leave.
        static void MakeNetworkPlayer()
        {
            string path = $"{Resources}/NetworkPlayer.prefab";
            if (AssetDatabase.LoadAssetAtPath<GameObject>(path) == null)
            {
                var go = new GameObject("NetworkPlayer");
                go.AddComponent<Fusion.NetworkObject>();
                go.AddComponent<NetworkPlayer>();
                PrefabUtility.SaveAsPrefabAsset(go, path);
                Object.DestroyImmediate(go);
            }
            var root = PrefabUtility.LoadPrefabContents(path);
            var no = root.GetComponent<Fusion.NetworkObject>();
            var flags = no.Flags;
            flags &= ~Fusion.NetworkObjectFlags.AllowStateAuthorityOverride;
            flags &= ~Fusion.NetworkObjectFlags.MasterClientObject;
            flags |= Fusion.NetworkObjectFlags.DestroyWhenStateAuthorityLeaves;
            if (flags != no.Flags)
            {
                no.Flags = flags;
                PrefabUtility.SaveAsPrefabAsset(root, path);
                Debug.Log("Play Your Comment: NetworkPlayer can't be taken over by other players now.");
            }
            Debug.Log("Play Your Comment: NetworkPlayer flags: " + no.Flags);
            PrefabUtility.UnloadPrefabContents(root);
        }

        [MenuItem("Tools/Play Your Comment/Lock Online Player")]
        static void LockNetworkPlayer() => MakeNetworkPlayer();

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

            MakeCharacterMaterials();
            MakePlatformMaterials();
            MakeCarMaterial();
        }

        // The F1 car (Resources/Car, CC BY: see Car/Sources.txt). One paint picture, every logo
        // painted out; no bump or metal pictures (they had the lettering in them too), just
        // even, glossy paint. The model: metres, no materials or animation of its own.
        static void MakeCarMaterial()
        {
            const string model = Resources + "/Car/RB19.obj", paint = Resources + "/Car/RB19-paint.png";
            if (AssetImporter.GetAtPath(model) is ModelImporter mi)
            {
                bool changed = false;
                if (mi.materialImportMode != ModelImporterMaterialImportMode.None) { mi.materialImportMode = ModelImporterMaterialImportMode.None; changed = true; }
                if (mi.importAnimation) { mi.importAnimation = false; changed = true; }
                if (mi.animationType != ModelImporterAnimationType.None) { mi.animationType = ModelImporterAnimationType.None; changed = true; }
                if (mi.isReadable) { mi.isReadable = false; changed = true; }
                if (mi.meshCompression != ModelImporterMeshCompression.Medium) { mi.meshCompression = ModelImporterMeshCompression.Medium; changed = true; }
                if (mi.importNormals != ModelImporterNormals.Import) { mi.importNormals = ModelImporterNormals.Import; changed = true; }
                if (mi.importTangents != ModelImporterTangents.None) { mi.importTangents = ModelImporterTangents.None; changed = true; }
                if (mi.importCameras || mi.importLights) { mi.importCameras = mi.importLights = false; changed = true; }
                if (changed) mi.SaveAndReimport();
            }
            if (AssetImporter.GetAtPath(paint) is TextureImporter ti)
            {
                bool changed = false;
                if (ti.maxTextureSize != 2048) { ti.maxTextureSize = 2048; changed = true; }
                if (ti.anisoLevel != 4) { ti.anisoLevel = 4; changed = true; }
                if (ti.alphaSource != TextureImporterAlphaSource.None) { ti.alphaSource = TextureImporterAlphaSource.None; changed = true; }
                if (ti.textureCompression != TextureImporterCompression.Compressed) { ti.textureCompression = TextureImporterCompression.Compressed; changed = true; }
                if (changed) ti.SaveAndReimport();
            }
            var mat = MakeMaterial("Car/RB19Paint", Color.white, 0.62f, AssetDatabase.LoadAssetAtPath<Texture2D>(paint));
            mat.SetFloat("_Metallic", 0.2f);
            EditorUtility.SetDirty(mat);
            // The driver's helmet: dark blue with a red stripe, and a dark mirrored visor.
            MakeMaterial("Car/Helmet", new Color(0.09f, 0.12f, 0.27f), 0.7f, null);
            MakeMaterial("Car/HelmetStripe", new Color(0.78f, 0.08f, 0.1f), 0.7f, null);
            var visor = MakeMaterial("Car/Visor", new Color(0.03f, 0.03f, 0.04f), 0.95f, null);
            visor.SetFloat("_Metallic", 0.6f);
            EditorUtility.SetDirty(visor);
        }

        // The brick spawn platform (BrickPlatform.cs): old red brick walls, worn brick paving on
        // top. Real photo-scanned textures from Poly Haven (CC0; see Resources/Platform/Sources.txt).
        static void MakePlatformMaterials()
        {
            PlatformMaterial("PlatformWall", "castle_brick_02_red", "diff", 0.12f);
            PlatformMaterial("PlatformTop", "brick_floor_003", "diffuse", 0.1f);
        }

        static void PlatformMaterial(string name, string texture, string diffuse, float smoothness)
        {
            string dir = $"{Resources}/Platform/{texture}_";
            Texture2D Load(string kind, bool normal, bool srgb)
            {
                string path = $"{dir}{kind}_1k.jpg";
                if (AssetImporter.GetAtPath(path) is TextureImporter ti)
                {
                    bool changed = false;
                    var type = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
                    if (ti.textureType != type) { ti.textureType = type; changed = true; }
                    if (ti.sRGBTexture != srgb) { ti.sRGBTexture = srgb; changed = true; }
                    if (ti.maxTextureSize != 1024) { ti.maxTextureSize = 1024; changed = true; }
                    if (ti.anisoLevel != 4) { ti.anisoLevel = 4; changed = true; }
                    if (changed) ti.SaveAndReimport();
                }
                return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            }
            var mat = MakeMaterial($"Platform/{name}", Color.white, smoothness, Load(diffuse, false, true));
            mat.SetTexture("_BumpMap", Load("nor_gl", true, false));
            mat.SetFloat("_BumpScale", 1f);
            mat.EnableKeyword("_NORMALMAP");
            mat.SetTexture("_OcclusionMap", Load("ao", false, false));
            mat.SetFloat("_OcclusionStrength", 1f);
            mat.EnableKeyword("_OCCLUSIONMAP");
            EditorUtility.SetDirty(mat);
        }

        // Every character (Resources/Characters/<name>) gets one material per part next to its
        // model, from that part's colour and bump pictures: e.g. f004_body_color -> Body,
        // m250_keffiyeh_color -> Keffiyeh (any extra part a character has gets its own too).
        [MenuItem("Tools/Play Your Comment/Make Character Materials")]
        static void MakeCharacterMaterials()
        {
            foreach (string folder in AssetDatabase.GetSubFolders($"{Resources}/Characters"))
            {
                string prefix = null;
                foreach (string guid in AssetDatabase.FindAssets("_body_color t:Texture2D", new[] { folder }))
                {
                    string file = System.IO.Path.GetFileName(AssetDatabase.GUIDToAssetPath(guid));
                    prefix = file.Substring(0, file.IndexOf("_body_color"));
                }
                if (prefix == null) { Debug.LogWarning("No textures found in " + folder); continue; }
                string tex = $"{folder}/{prefix}_";
                string rel = folder.Substring(Resources.Length + 1); // e.g. Characters/Female_Adult_04
                foreach (string colorGuid in AssetDatabase.FindAssets("_color t:Texture2D", new[] { folder }))
                {
                    string file = System.IO.Path.GetFileNameWithoutExtension(AssetDatabase.GUIDToAssetPath(colorGuid));
                    if (!file.StartsWith(prefix + "_") || !file.EndsWith("_color")) continue;
                    string part = file.Substring(prefix.Length + 1, file.Length - prefix.Length - 1 - "_color".Length);
                    string name = char.ToUpperInvariant(part[0]) + part.Substring(1);
                    float smoothness = part == "head" ? 0.35f : part == "opacity" ? 0f : 0.2f;
                    var mat = MakeMaterial($"{rel}/{name}", Color.white, smoothness, AssetDatabase.LoadAssetAtPath<Texture2D>(tex + part + "_color.png"));
                    var normal = AssetDatabase.LoadAssetAtPath<Texture2D>(tex + part + "_normal.png");
                    mat.SetTexture("_BumpMap", normal);
                    if (normal != null) mat.EnableKeyword("_NORMALMAP"); else mat.DisableKeyword("_NORMALMAP");
                    bool cutout = part == "opacity"; // eyelashes and hair edges: see-through, both sides
                    mat.SetFloat("_AlphaClip", cutout ? 1f : 0f);
                    mat.SetFloat("_Cutoff", 0.5f);
                    bool extra = part != "head" && part != "body" && part != "opacity"; // e.g. a headscarf: seen from both sides
                    mat.SetFloat("_Cull", cutout || extra ? 0f : 2f);
                    if (cutout) mat.EnableKeyword("_ALPHATEST_ON"); else mat.DisableKeyword("_ALPHATEST_ON");
                    EditorUtility.SetDirty(mat);
                }
            }
            AssetDatabase.SaveAssets();
            Debug.Log("Play Your Comment: character materials made.");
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

}
