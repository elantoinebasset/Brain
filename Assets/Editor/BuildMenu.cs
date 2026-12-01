using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace BrainVR.EditorTools
{
    /// <summary>
    /// Tools > Build > ... : builds Windows (.exe) et Android (.apk) avec les scènes cochées
    /// dans File > Build Profiles > Scene List (Intro → MondeBlanc → Cerveau → Coeur).
    /// Sorties : Builds/Windows/CerveauVR.exe et Builds/Android/CerveauVR.apk
    /// </summary>
    public static class BuildMenu
    {
        const string AppName = "CerveauVR";

        static string[] Scenes() =>
            EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray();

        [MenuItem("Tools/Build/Windows (.exe)")]
        public static void BuildWindows() =>
            Build(BuildTarget.StandaloneWindows64, BuildTargetGroup.Standalone, $"Builds/Windows/{AppName}.exe");

        [MenuItem("Tools/Build/Android (.apk)")]
        public static void BuildAndroid()
        {
            EditorUserBuildSettings.buildAppBundle = false; // .apk et pas .aab
            Build(BuildTarget.Android, BuildTargetGroup.Android, $"Builds/Android/{AppName}.apk");
        }

        [MenuItem("Tools/Build/Windows puis Android")]
        public static void BuildAll()
        {
            if (BuildWindows_() ) BuildAndroid();
        }

        static bool BuildWindows_() =>
            Build(BuildTarget.StandaloneWindows64, BuildTargetGroup.Standalone, $"Builds/Windows/{AppName}.exe");

        static bool Build(BuildTarget target, BuildTargetGroup group, string output)
        {
            if (!BuildPipeline.IsBuildTargetSupported(group, target))
            {
                Debug.LogError($"[Build] Module {target} non installé (Unity Hub > Installs > Add modules).");
                return false;
            }
            Directory.CreateDirectory(Path.GetDirectoryName(output));
            var options = new BuildPlayerOptions
            {
                scenes = Scenes(),
                locationPathName = output,
                target = target,
                targetGroup = group,
                options = BuildOptions.None,
            };
            Debug.Log($"[Build] {target} : {string.Join(" → ", options.scenes.Select(Path.GetFileNameWithoutExtension))}");
            BuildReport report = BuildPipeline.BuildPlayer(options);
            var sum = report.summary;
            if (sum.result == BuildResult.Succeeded)
            {
                Debug.Log($"[Build] OK {target} : {Path.GetFullPath(output)} ({sum.totalSize / (1024 * 1024)} Mo, {sum.totalTime:mm\\:ss})");
                return true;
            }
            Debug.LogError($"[Build] Échec {target} : {sum.result}, {sum.totalErrors} erreur(s). Voir la Console.");
            return false;
        }
    }
}
