using System.Diagnostics;
using System.IO;
using System.Linq;
using Hmcs.Llm.Ruri.Editor;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using Debug = UnityEngine.Debug;

namespace Hmcs.App.Editor
{
    /// <summary>エディターのメニューから、Windows のアプリをビルドして起動する。</summary>
    internal static class WindowsAppLauncher
    {
        const string LogPrefix = "[App]";
        const string MenuPath = "Homunculus/ビルドして起動 (Windows)";
        const string AppPath = "Builds/Windows/Homunculus.exe";

        [MenuItem(MenuPath)]
        static void BuildAndLaunch()
        {
            if (IsAppRunning())
            {
                Debug.LogWarning($"{LogPrefix} アプリがまだ動いているので、ビルドしない。アプリを終えてから、もう一度選ぶ。");
                return;
            }

            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

            if (TryBuild()) Launch();
        }

        [MenuItem(MenuPath, true)]
        static bool CanBuildAndLaunch()
        {
            return Application.platform == RuntimePlatform.WindowsEditor
                && !EditorApplication.isPlayingOrWillChangePlaymode;
        }

        /// <summary>アプリが動いているかを調べる。</summary>
        /// <remarks>動いている間はファイルを上書きできない。2 つ動くと、同じデータベースを使い、AI にも二重に頼む。</remarks>
        static bool IsAppRunning()
        {
            return Process.GetProcessesByName(Path.GetFileNameWithoutExtension(AppPath)).Length > 0;
        }

        static bool TryBuild()
        {
            if (!BuiltInMods.TryBuildAll(BuildTarget.StandaloneWindows64))
            {
                Debug.LogError($"{LogPrefix} 組み込みの MOD をビルドできなかったので、アプリをビルドしない。");
                return false;
            }

            if (!RuriModelSetup.TryPrepare())
            {
                Debug.LogError($"{LogPrefix} 埋め込みのモデルを用意できなかったので、アプリをビルドしない。");
                return false;
            }

            var summary = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = EditorBuildSettings.scenes.Where(scene => scene.enabled).Select(scene => scene.path).ToArray(),
                locationPathName = AppPath,
                targetGroup = BuildTargetGroup.Standalone,
                target = BuildTarget.StandaloneWindows64
            }).summary;
            if (summary.result == BuildResult.Succeeded) return true;

            Debug.LogError($"{LogPrefix} ビルドできなかったので、アプリを起動しない（{summary.result}）。");
            return false;
        }

        /// <summary>ビルドしたアプリを起動する。</summary>
        /// <remarks>アプリは <c>.env</c> を読まないので、エディターが見つけた API キーを、環境変数で渡す。</remarks>
        static void Launch()
        {
            var path = Path.GetFullPath(AppPath);
            var start = new ProcessStartInfo(path)
            {
                UseShellExecute = false,
                WorkingDirectory = Path.GetDirectoryName(path)
            };
            var apiKey = ApiKeySource.Find();
            if (apiKey != null) start.EnvironmentVariables[ApiKeySource.VariableName] = apiKey;

            using var app = Process.Start(start);
            Debug.Log($"{LogPrefix} アプリを起動した。API キーは{(apiKey != null ? "渡した" : "見つからないので渡していない")}。");
        }
    }
}
