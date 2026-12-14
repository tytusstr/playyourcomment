using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace PlayYourComment.Editor
{
    /// <summary>
    /// Builds the game as a website (WebGL) for computer and phone browsers, into WebBuild/.
    /// Two builds: pictures packed for computers' graphics chips (DXT) and for phones' (ASTC);
    /// iPhones can't read DXT and would unpack every picture to full size in memory. The game
    /// code is the same in both, so the page just loads the pictures file its device can read
    /// (window.astcPictures in WebGLTemplates/PlayYourComment/index.html).
    /// Publish afterwards with publish-website.sh.
    /// </summary>
    public static class WebsiteBuilder
    {
        public const string OutputFolder = "WebBuild";
        const string AstcFolder = "WebBuild-ASTC";

        [MenuItem("Tools/Play Your Comment/Build Website")]
        public static void Build()
        {
            // Never start while Unity is still compiling or importing (the build would break).
            if (EditorApplication.isCompiling || EditorApplication.isUpdating)
            {
                Debug.LogError("Website build: Unity is still busy compiling or importing; try again in a moment.");
                return;
            }
            ProjectSetup.SetUp();

            if (Directory.Exists(OutputFolder)) Directory.Delete(OutputFolder, true);
            if (Directory.Exists(AstcFolder)) Directory.Delete(AstcFolder, true);
            BuildReport report;
            // Phones' build first, its pictures file kept aside: Unity removes a previous build's
            // files when it builds again.
            string keptPhone = null, keptCode = null;
            try
            {
                var astc = BuildTo(AstcFolder, WebGLTextureSubtarget.ASTC);
                if (astc.summary.result == BuildResult.Succeeded)
                {
                    string data = FindFile(AstcFolder, ".data.unityweb");
                    keptPhone = Path.Combine(Path.GetTempPath(), "pyc-phone-" + Path.GetFileName(data));
                    File.Copy(data, keptPhone, true);
                    keptCode = Path.GetFileName(FindFile(AstcFolder, ".wasm.unityweb")) + "|" + Path.GetFileName(FindFile(AstcFolder, ".framework.js.unityweb"));
                }
                report = BuildTo(OutputFolder, WebGLTextureSubtarget.DXT);
            }
            finally
            {
                EditorUserBuildSettings.webGLBuildSubtarget = WebGLTextureSubtarget.DXT;
                SetPictureFormat(TextureCompressionFormat.DXTC);
            }
            var summary = report.summary;
            if (summary.result != BuildResult.Succeeded)
            {
                Debug.LogError($"Website build failed: {summary.result}, {summary.totalErrors} errors");
                return;
            }
            if (keptPhone == null) Debug.LogError("Website build: the phone (ASTC) build failed; computers' pictures only.");
            else AddPhonePictures(keptPhone, keptCode);
            if (Directory.Exists(AstcFolder)) Directory.Delete(AstcFolder, true);
            Debug.Log($"Website build succeeded: {Path.GetFullPath(OutputFolder)} ({summary.totalSize / (1024 * 1024)} MB)");
        }

        // Player Settings > Web > Texture Compression Format (what the build actually goes by).
        static void SetPictureFormat(TextureCompressionFormat format)
        {
            var settings = new SerializedObject(Unsupported.GetSerializedAssetInterfaceSingleton("PlayerSettings"));
            var targets = settings.FindProperty("m_BuildTargetDefaultTextureCompressionFormat");
            bool found = false;
            for (int i = 0; targets != null && i < targets.arraySize; i++)
            {
                var entry = targets.GetArrayElementAtIndex(i);
                if (entry.FindPropertyRelative("m_BuildTarget").stringValue != "WebGL") continue;
                var formats = entry.FindPropertyRelative("m_Formats");
                formats.arraySize = 1;
                formats.GetArrayElementAtIndex(0).intValue = (int)format;
                found = true;
            }
            if (!found && targets != null)
            {
                targets.arraySize++;
                var entry = targets.GetArrayElementAtIndex(targets.arraySize - 1);
                entry.FindPropertyRelative("m_BuildTarget").stringValue = "WebGL";
                var formats = entry.FindPropertyRelative("m_Formats");
                formats.arraySize = 1;
                formats.GetArrayElementAtIndex(0).intValue = (int)format;
            }
            settings.ApplyModifiedPropertiesWithoutUndo();
        }

        static BuildReport BuildTo(string folder, WebGLTextureSubtarget pictures)
        {
            SetPictureFormat(pictures == WebGLTextureSubtarget.ASTC ? TextureCompressionFormat.ASTC : TextureCompressionFormat.DXTC);
            EditorUserBuildSettings.webGLBuildSubtarget = pictures;
            return BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = new[] { ProjectSetup.ScenePath },
                locationPathName = folder,
                target = BuildTarget.WebGL,
                options = BuildOptions.None
            });
        }

        static string FindFile(string folder, string ending)
        {
            string dir = Path.Combine(folder, "Build");
            if (!Directory.Exists(dir)) return null;
            foreach (var f in Directory.GetFiles(dir)) if (f.EndsWith(ending)) return f;
            return null;
        }

        // Puts the phone build's pictures file next to the computer build's, and has the page pick.
        static void AddPhonePictures(string keptPhone, string phoneCode)
        {
            string code = Path.GetFileName(FindFile(OutputFolder, ".wasm.unityweb")) + "|" + Path.GetFileName(FindFile(OutputFolder, ".framework.js.unityweb"));
            if (code != phoneCode)
            {
                Debug.LogError("Website build: the two builds' code differs; computers' pictures only.");
                return;
            }
            string dxt = FindFile(OutputFolder, ".data.unityweb");
            if (dxt == null) return;
            string phoneName = Path.GetFileName(keptPhone).Replace("pyc-phone-", "");
            File.Copy(keptPhone, Path.Combine(OutputFolder, "Build", phoneName), true);
            File.Delete(keptPhone);
            string page = Path.Combine(OutputFolder, "index.html");
            string html = File.ReadAllText(page);
            string line = $"dataUrl: \"Build/{Path.GetFileName(dxt)}\"";
            if (!html.Contains(line)) { Debug.LogError("Website build: couldn't find the pictures file in the page."); return; }
            html = html.Replace(line, $"dataUrl: window.astcPictures ? \"Build/{phoneName}\" : \"Build/{Path.GetFileName(dxt)}\"");
            File.WriteAllText(page, html);
        }
    }
}
