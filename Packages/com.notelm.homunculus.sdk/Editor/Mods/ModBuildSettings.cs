using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace Hmcs.Mods.Editor
{
    /// <summary>MOD のビルドの、作者ごとの設定。出力先と、対象の OS を覚える。</summary>
    /// <remarks>
    /// プロジェクトの <c>UserSettings</c> に保存する。MOD の宣言のアセットには書かない。出力先は、人と PC によって違うからである。
    /// 判断は、値を受け取って答える静的なメソッドにある。
    /// </remarks>
    [FilePath("UserSettings/Hmcs.ModBuildSettings.asset", FilePathAttribute.Location.ProjectFolder)]
    internal sealed class ModBuildSettings : ScriptableSingleton<ModBuildSettings>
    {
        const string AssetsFolder = "Assets";
        const string PackagesFolder = "Packages";
        const string StreamingAssetsFolder = "Assets/StreamingAssets";

        static readonly BuildTarget[] Candidates = { BuildTarget.StandaloneWindows64, BuildTarget.StandaloneOSX };

        [SerializeField] string outputRoot;
        [SerializeField] string target;

        /// <summary>ビルドの出力先。選んでいなければ、プロジェクトの <c>Builds/Mods</c> である。</summary>
        internal string OutputRoot => ResolveOutputRoot(outputRoot);

        /// <summary>ビルドの対象の OS。選んでいないか、今のエディターで選べなければ、エディターの OS である。</summary>
        internal BuildTarget Target => ResolveTarget(target, SelectableTargets(), ModBuildRunner.EditorTarget);

        /// <summary>このエディターで、対象の OS として選べるもの。</summary>
        internal static IReadOnlyList<BuildTarget> SelectableTargets()
        {
            return SelectableTargets(candidate => BuildPipeline.IsBuildTargetSupported(BuildTargetGroup.Standalone, candidate));
        }

        /// <summary>出力先を選び直して、保存する。出力先にできないフォルダーは、覚えない。</summary>
        /// <param name="folder">選ばれたフォルダー。</param>
        /// <param name="problem">出力先にできない理由。できるときは null。</param>
        /// <returns>覚えたら true。</returns>
        internal bool TrySetOutputRoot(string folder, out string problem)
        {
            var normalized = NormalizeOutputRoot(folder, Directory.GetCurrentDirectory());
            problem = FindOutputRootProblem(normalized);
            if (problem != null) return false;

            outputRoot = normalized;
            Save(true);
            return true;
        }

        /// <summary>対象の OS を選び直して、保存する。</summary>
        /// <param name="selected">選ばれた対象。</param>
        internal void SetTarget(BuildTarget selected)
        {
            target = selected.ToString();
            Save(true);
        }

        /// <summary>覚えていた出力先から、使う出力先を決める。</summary>
        /// <param name="stored">覚えていた出力先。選んでいなければ、空か null。</param>
        internal static string ResolveOutputRoot(string stored)
        {
            return string.IsNullOrWhiteSpace(stored) ? ModBuilder.DefaultOutputRoot : stored;
        }

        /// <summary>覚えていた対象の OS から、使う対象を決める。</summary>
        /// <param name="stored">覚えていた対象の名前。選んでいなければ、空か null。</param>
        /// <param name="selectable">今のエディターで選べる対象。</param>
        /// <param name="editorTarget">エディターの OS 向けの対象。覚えていたものが使えないときに、これにする。</param>
        internal static BuildTarget ResolveTarget(string stored, IReadOnlyList<BuildTarget> selectable, BuildTarget editorTarget)
        {
            if (selectable == null) throw new ArgumentNullException(nameof(selectable));

            return Enum.TryParse<BuildTarget>(stored, out var parsed) && selectable.Contains(parsed) ? parsed : editorTarget;
        }

        /// <summary>対象の OS として選べるものを返す。Windows、macOS の順に並べる。</summary>
        /// <param name="isSupported">このエディターでビルドできる対象かどうかを答えるもの。</param>
        internal static IReadOnlyList<BuildTarget> SelectableTargets(Func<BuildTarget, bool> isSupported)
        {
            if (isSupported == null) throw new ArgumentNullException(nameof(isSupported));

            return Candidates.Where(isSupported).ToArray();
        }

        /// <summary>選ばれたフォルダーを、覚える形にする。区切りは <c>/</c> にそろえる。</summary>
        /// <param name="folder">選ばれたフォルダー。</param>
        /// <param name="projectFolder">プロジェクトのフォルダー。</param>
        /// <returns>プロジェクトの中なら、プロジェクトから見たパス。外なら、渡されたパス。</returns>
        internal static string NormalizeOutputRoot(string folder, string projectFolder)
        {
            if (folder == null) throw new ArgumentNullException(nameof(folder));
            if (projectFolder == null) throw new ArgumentNullException(nameof(projectFolder));

            var normalized = folder.Replace('\\', '/').TrimEnd('/');
            var project = projectFolder.Replace('\\', '/').TrimEnd('/') + "/";
            return normalized.StartsWith(project, StringComparison.OrdinalIgnoreCase) ? normalized.Substring(project.Length) : normalized;
        }

        /// <summary>出力先にできない理由を返す。</summary>
        /// <remarks>
        /// <c>Assets</c> と <c>Packages</c> の下では、Unity が、成果物の DLL を読む。同じ名前のアセンブリが 2 つになる。
        /// <c>Assets/StreamingAssets</c> の下の DLL は、Unity が読まないので、出力先にできる。
        /// </remarks>
        /// <param name="outputRoot">覚える形にした出力先。</param>
        /// <returns>出力先にできない理由。できるときは null。</returns>
        internal static string FindOutputRootProblem(string outputRoot)
        {
            if (outputRoot == null) throw new ArgumentNullException(nameof(outputRoot));

            if (IsSameOrUnder(outputRoot, StreamingAssetsFolder)) return null;
            if (!IsSameOrUnder(outputRoot, AssetsFolder) && !IsSameOrUnder(outputRoot, PackagesFolder)) return null;

            return $"出力先に、プロジェクトの {AssetsFolder} と {PackagesFolder} の下は選べません（{outputRoot}）。"
                + "エディターが、成果物の DLL を読んでしまいます。プロジェクトの外か、Builds などのフォルダーを選んでください。";
        }

        static bool IsSameOrUnder(string path, string folder)
        {
            return string.Equals(path, folder, StringComparison.OrdinalIgnoreCase)
                || path.StartsWith(folder + "/", StringComparison.OrdinalIgnoreCase);
        }
    }
}
