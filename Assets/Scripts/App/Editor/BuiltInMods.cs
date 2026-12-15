using System;
using System.Linq;
using Hmcs.Mods.Editor;
using UnityEditor;
using UnityEngine;

namespace Hmcs.App.Editor
{
    /// <summary>組み込みの MOD をビルドして、アプリが起動のときに読む場所に置く。</summary>
    /// <remarks>
    /// 成果物は Git に入れていない。<c>Assets/Mods/</c> を直したら、メニューからビルドし直す。
    /// エディターで再生するときも、アプリをビルドするときも、ここで置いた成果物を読む。
    /// </remarks>
    internal static class BuiltInMods
    {
        const string LogPrefix = "[App]";
        const string MenuPath = "Homunculus/組み込みの MOD をビルド";
        const string SourceRoot = "Assets/Mods";
        const string OutputRoot = "Assets/StreamingAssets/Mods";

        /// <summary>組み込みの MOD をすべてビルドする。結果と、失敗の理由は、ログに出す。</summary>
        /// <param name="target">対象の OS。</param>
        /// <returns>すべてビルドできたら true。1 つでも失敗したら false。</returns>
        internal static bool TryBuildAll(BuildTarget target)
        {
            var built = FindModPaths().All(path => TryBuild(path, target));
            AssetDatabase.Refresh();
            return built;
        }

        [MenuItem(MenuPath)]
        static void BuildForEditor()
        {
            TryBuildAll(Application.platform == RuntimePlatform.OSXEditor
                ? BuildTarget.StandaloneOSX
                : BuildTarget.StandaloneWindows64);
        }

        [MenuItem(MenuPath, true)]
        static bool CanBuildForEditor()
        {
            return !EditorApplication.isPlayingOrWillChangePlaymode;
        }

        static string[] FindModPaths()
        {
            return AssetDatabase.FindAssets("t:" + nameof(ModDefinition), new[] { SourceRoot })
                .Select(AssetDatabase.GUIDToAssetPath)
                .OrderBy(path => path, StringComparer.Ordinal)
                .ToArray();
        }

        static bool TryBuild(string modPath, BuildTarget target)
        {
            try
            {
                var folder = ModBuilder.Build(AssetDatabase.LoadAssetAtPath<ModDefinition>(modPath), OutputRoot, target);
                Debug.Log($"{LogPrefix} 組み込みの MOD をビルドした: {folder}");
                return true;
            }
            catch (Exception error) when (error is ArgumentException || error is InvalidOperationException)
            {
                Debug.LogError($"{LogPrefix} 組み込みの MOD をビルドできなかった（{modPath}）。{error.Message}");
                return false;
            }
        }
    }
}