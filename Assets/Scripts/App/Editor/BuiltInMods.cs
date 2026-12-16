using Hmcs.Mods.Editor;
using UnityEditor;

namespace Hmcs.App.Editor
{
    /// <summary>組み込みの MOD をビルドして、アプリが起動のときに読む場所に置く。</summary>
    /// <remarks>
    /// 成果物は Git に入れていない。<c>Assets/Mods/</c> を直したら、メニューからビルドし直す。
    /// エディターで再生するときも、アプリをビルドするときも、ここで置いた成果物を読む。
    /// ビルドは、MOD の作者と同じ、SDK の部品（<see cref="ModBuildRunner"/>）で行う。結果は、その部品がログに出す。
    /// </remarks>
    internal static class BuiltInMods
    {
        const string MenuPath = "Homunculus/組み込みの MOD をビルド";
        const string SourceRoot = "Assets/Mods";
        const string OutputRoot = "Assets/StreamingAssets/Mods";

        /// <summary>組み込みの MOD をすべてビルドする。結果と、失敗の理由は、ログに出る。</summary>
        /// <param name="target">対象の OS。</param>
        /// <returns>すべてビルドできたら true。1 つでも失敗したら false。</returns>
        internal static bool TryBuildAll(BuildTarget target)
        {
            var built = ModBuildRunner.TryBuildAll(ModBuildRunner.FindModPaths(SourceRoot), OutputRoot, target);
            AssetDatabase.Refresh();
            return built;
        }

        [MenuItem(MenuPath)]
        static void BuildForEditor()
        {
            TryBuildAll(ModBuildRunner.EditorTarget);
        }

        [MenuItem(MenuPath, true)]
        static bool CanBuildForEditor()
        {
            return !EditorApplication.isPlayingOrWillChangePlaymode;
        }
    }
}
