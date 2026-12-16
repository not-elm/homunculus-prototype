using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using Hmcs.Actions;
using UnityEditor;
using UnityEditor.Build.Player;
using UnityEngine;

namespace Hmcs.Mods.Editor
{
    /// <summary>MOD をビルドして、アプリが読める成果物（宣言、DLL、アセットをまとめたファイル）を作る。</summary>
    public static class ModBuilder
    {
        /// <summary>何も指定しないときの出力先。プロジェクトのフォルダーから見たパスである。</summary>
        public const string DefaultOutputRoot = "Builds/Mods";

        const string LogPrefix = "[Mods]";
        const string EditorFolderName = "Editor";
        const string BundleNamePrefix = "hmcs-mod-";
        const string EarlierOutputSuffix = ".old-";
        const string NotSavedMessage = "MOD の宣言を、アセットとして保存してください。保存した場所が、MOD のフォルダーになります。";

        /// <summary>MOD をビルドし、出力先の下の、MOD の識別子の名前のフォルダーに、成果物を置く。</summary>
        /// <remarks>
        /// プロジェクトのスクリプトを対象の OS 向けにコンパイルするので、数十秒かかる。
        /// 失敗したときは、出力先に何も残さない。前にビルドした成果物があれば、そのまま残る。
        /// </remarks>
        /// <param name="mod">MOD の宣言。アセットとして保存してあるものを渡す。</param>
        /// <param name="outputRoot">出力先のフォルダー。なければ作る。</param>
        /// <param name="target">対象の OS。Windows か macOS を渡す。</param>
        /// <returns>成果物を置いたフォルダー。</returns>
        /// <exception cref="ArgumentException">宣言の識別子か、アセンブリの欄が、決まりに合わない。または、対象の OS が Windows でも macOS でもない。</exception>
        /// <exception cref="InvalidOperationException">再生中である。コンパイルできない。宣言のアセンブリの DLL ができない。または、アセットをまとめられない。</exception>
        public static string Build(ModDefinition mod, string outputRoot, BuildTarget target)
        {
            if (mod == null) throw new ArgumentNullException(nameof(mod));
            if (string.IsNullOrWhiteSpace(outputRoot)) throw new ArgumentException("出力先のフォルダーを渡してください。", nameof(outputRoot));

            var assemblyFiles = RequireValid(mod);
            var assetsFolder = AssetsFolderFor(target);
            var actions = FindActionAssets(mod);
            RequireNotPlaying();

            // NOTE: ビルドの間に、Unity が宣言のアセットを読み込み直すことがある。ここから先は、mod に触らない。
            var id = mod.Id;
            var work = FileUtil.GetUniqueTempPathInProject();
            try
            {
                var staged = Path.Combine(work, "mod");
                Directory.CreateDirectory(staged);
                CompileScripts(id, assemblyFiles, target, Path.Combine(work, "scripts"), staged);
                // NOTE: Unity は、出力先のフォルダーと同じ名前のファイルも書く。アセットをまとめたファイルの名前と重ねない。
                BundleAssets(id, actions, target, Path.Combine(work, "bundles"), Path.Combine(staged, assetsFolder));
                WriteManifest(id, assemblyFiles, staged);
                return ReplaceOutput(staged, Path.Combine(outputRoot, id).Replace('\\', '/'));
            }
            finally
            {
                FileUtil.DeleteFileOrDirectory(work);
            }
        }

        /// <summary>MOD に入る行動のアセットを探す。宣言のアセットを置いたフォルダーと、その下から集める。</summary>
        /// <remarks><c>Editor</c> という名前のフォルダーの下は除く。</remarks>
        /// <param name="mod">MOD の宣言。アセットとして保存してあるものを渡す。</param>
        /// <returns>行動のアセットのパス。パスの順に並べる。</returns>
        /// <exception cref="ArgumentException">宣言が、アセットとして保存されていない。</exception>
        public static IReadOnlyList<string> FindActionAssets(ModDefinition mod)
        {
            if (mod == null) throw new ArgumentNullException(nameof(mod));

            var modPath = AssetDatabase.GetAssetPath(mod);
            if (string.IsNullOrEmpty(modPath)) throw new ArgumentException(NotSavedMessage, nameof(mod));

            var folder = Path.GetDirectoryName(modPath)?.Replace('\\', '/');
            return AssetDatabase.FindAssets("t:" + nameof(ActionDefinition), new[] { folder })
                .Select(AssetDatabase.GUIDToAssetPath)
                .Where(path => !IsUnderEditorFolder(path, folder))
                .OrderBy(path => path, StringComparer.Ordinal)
                .ToArray();
        }

        /// <summary>ビルドを断られる間違いを、宣言から探す。</summary>
        /// <param name="mod">確かめる宣言。</param>
        /// <returns>間違いを知らせる文。間違いがなければ、空である。</returns>
        public static IReadOnlyList<string> FindProblems(ModDefinition mod)
        {
            if (mod == null) throw new ArgumentNullException(nameof(mod));

            var problems = new List<string>();
            if (!ModManifest.IsValidId(mod.Id))
            {
                problems.Add($"MOD の識別子「{mod.Id}」が決まりに合いません。英小文字、数字、-、_、. だけの 1〜64 文字で、英小文字か数字で始めてください。");
            }

            if (mod.Assemblies.Any(assembly => assembly == null))
            {
                problems.Add($"MOD「{mod.Id}」のアセンブリの並びに、何も選んでいない欄があります。");
            }

            if (string.IsNullOrEmpty(AssetDatabase.GetAssetPath(mod))) problems.Add(NotSavedMessage);
            return problems;
        }

        /// <summary>宣言の識別子と、アセンブリの欄を確かめ、成果物に入れる DLL のファイルの名前を返す。</summary>
        /// <param name="mod">確かめる宣言。</param>
        static string[] RequireValid(ModDefinition mod)
        {
            var problem = FindProblems(mod).FirstOrDefault();
            if (problem != null) throw new ArgumentException(problem, nameof(mod));

            return mod.AssemblyFileNames.ToArray();
        }

        static string AssetsFolderFor(BuildTarget target)
        {
            switch (target)
            {
                case BuildTarget.StandaloneWindows:
                case BuildTarget.StandaloneWindows64:
                    return ModManifest.WindowsFolderName;
                case BuildTarget.StandaloneOSX:
                    return ModManifest.MacFolderName;
                default:
                    throw new ArgumentException($"MOD は、Windows か macOS 向けにビルドしてください（{target}）。", nameof(target));
            }
        }

        static bool IsUnderEditorFolder(string path, string modFolder)
        {
            return path.Substring(modFolder.Length)
                .Split('/')
                .Contains(EditorFolderName, StringComparer.OrdinalIgnoreCase);
        }

        static void RequireNotPlaying()
        {
            if (!EditorApplication.isPlayingOrWillChangePlaymode) return;

            throw new InvalidOperationException("再生中は、MOD をビルドできません。再生を止めてから、ビルドしてください。");
        }

        /// <summary>プロジェクトのスクリプトを、対象の OS 向けにコンパイルし、宣言のアセンブリの DLL を、成果物に写す。</summary>
        /// <param name="id">MOD の識別子。エラーの文に使う。</param>
        /// <param name="assemblyFiles">成果物に入れる DLL のファイルの名前。</param>
        /// <param name="target">対象の OS。</param>
        /// <param name="scriptsFolder">コンパイルの出力先にする、一時のフォルダー。</param>
        /// <param name="staged">組み立て中の成果物のフォルダー。</param>
        static void CompileScripts(
            string id, IReadOnlyList<string> assemblyFiles, BuildTarget target, string scriptsFolder, string staged)
        {
            var settings = new ScriptCompilationSettings
            {
                group = BuildPipeline.GetBuildTargetGroup(target), target = target, options = ScriptCompilationOptions.None
            };
            var compiled = PlayerBuildInterface.CompilePlayerScripts(settings, scriptsFolder).assemblies;
            if (compiled == null || compiled.Count == 0)
            {
                throw new InvalidOperationException($"MOD「{id}」のスクリプトを、コンパイルできませんでした。コンソールのエラーを直してください。");
            }

            foreach (var file in assemblyFiles) CopyCompiled(id, file, scriptsFolder, staged);
        }

        static void CopyCompiled(string id, string file, string scriptsFolder, string staged)
        {
            var compiled = Path.Combine(scriptsFolder, file);
            if (!File.Exists(compiled))
            {
                throw new InvalidOperationException(
                    $"MOD「{id}」のアセンブリの DLL {file} ができませんでした。アプリ向けにコンパイルされるアセンブリを選んでください。");
            }

            File.Copy(compiled, Path.Combine(staged, file), true);
        }

        /// <summary>行動のアセットを、1 つのファイルにまとめ、成果物に写す。行動が参照するアセットは、Unity が一緒に入れる。</summary>
        /// <param name="id">MOD の識別子。エラーの文に使う。</param>
        /// <param name="actions">まとめる行動のアセットのパス。</param>
        /// <param name="target">対象の OS。</param>
        /// <param name="bundlesFolder">まとめたファイルの出力先にする、一時のフォルダー。</param>
        /// <param name="destinationFolder">成果物の中の、対象の OS のフォルダー。</param>
        static void BundleAssets(
            string id, IReadOnlyList<string> actions, BuildTarget target, string bundlesFolder, string destinationFolder)
        {
            Directory.CreateDirectory(bundlesFolder);
            var bundleName = BundleNameFor(id);
            var build = new AssetBundleBuild { assetBundleName = bundleName, assetNames = actions.ToArray() };
            var manifest = BuildPipeline.BuildAssetBundles(bundlesFolder, new[] { build }, BuildAssetBundleOptions.None, target);
            var bundled = Path.Combine(bundlesFolder, bundleName);
            if (manifest == null || !File.Exists(bundled))
            {
                throw new InvalidOperationException($"MOD「{id}」のアセットを、まとめられませんでした。コンソールのエラーを直してください。");
            }

            Directory.CreateDirectory(destinationFolder);
            File.Copy(bundled, Path.Combine(destinationFolder, ModManifest.AssetsFileName), true);
        }

        /// <summary>アセットをまとめるときの名前を、MOD の識別子から作る。MOD ごとに違う名前になる。</summary>
        /// <remarks>
        /// Unity は、まとめるときの名前が同じファイルを、2 つ同時には開かない。成果物のファイルの名前は、どの MOD も同じなので、
        /// まとめるときだけ、違う名前にする。識別子の <c>.</c> は、Unity が別の意味に読むので、識別子そのものは使わない。
        /// </remarks>
        /// <param name="id">MOD の識別子。</param>
        static string BundleNameFor(string id)
        {
            using (var sha1 = SHA1.Create())
            {
                var hash = sha1.ComputeHash(Encoding.UTF8.GetBytes(id));
                return BundleNamePrefix + string.Concat(hash.Take(8).Select(part => part.ToString("x2")));
            }
        }

        static void WriteManifest(string id, IEnumerable<string> assemblyFiles, string staged)
        {
            var sdk = UnityEditor.PackageManager.PackageInfo.FindForAssembly(typeof(ModManifest).Assembly);
            var manifest = new ModManifest(id, assemblyFiles, sdk?.version, Application.unityVersion);
            File.WriteAllText(Path.Combine(staged, ModManifest.FileName), manifest.ToJson());
        }

        /// <summary>出力先の、前の成果物を、組み立てた成果物に入れ替える。</summary>
        /// <remarks>
        /// 前の成果物は、先に別の名前に変え、新しいものを置けてから消す。名前を変えられなければ、何も変えずに断るので、
        /// 前の成果物が欠けることはない。
        /// </remarks>
        /// <param name="staged">組み立てた成果物のフォルダー。</param>
        /// <param name="destination">成果物を置くフォルダー。</param>
        /// <returns>成果物を置いたフォルダー。</returns>
        /// <exception cref="InvalidOperationException">前の成果物を、入れ替えられない。</exception>
        internal static string ReplaceOutput(string staged, string destination)
        {
            var target = Path.GetFullPath(destination);
            Directory.CreateDirectory(Path.GetDirectoryName(target) ?? target);
            var earlier = SetAsideEarlierOutput(target);
            try
            {
                CopyFolder(staged, target);
            }
            catch (Exception error) when (error is IOException || error is UnauthorizedAccessException)
            {
                RestoreEarlierOutput(earlier, target);
                throw new InvalidOperationException($"成果物を置けませんでした（{destination}）。{error.Message}", error);
            }

            DiscardEarlierOutput(earlier);
            return destination;
        }

        /// <summary>前の成果物があれば、同じ場所で、別の名前に変える。</summary>
        /// <param name="target">成果物を置くフォルダー。</param>
        /// <returns>別の名前にしたフォルダー。前の成果物がなければ null。</returns>
        static string SetAsideEarlierOutput(string target)
        {
            if (!Directory.Exists(target)) return null;

            var earlier = target + EarlierOutputSuffix + Guid.NewGuid().ToString("N").Substring(0, 8);
            try
            {
                Directory.Move(target, earlier);
                return earlier;
            }
            catch (Exception error) when (error is IOException || error is UnauthorizedAccessException)
            {
                throw new InvalidOperationException(
                    $"前の成果物を入れ替えられません（{target}）。ほかのプログラムが、中のファイルを開いています。閉じてから、やり直してください。",
                    error);
            }
        }

        static void RestoreEarlierOutput(string earlier, string target)
        {
            if (Directory.Exists(target)) Directory.Delete(target, true);
            if (earlier != null) Directory.Move(earlier, target);
        }

        static void DiscardEarlierOutput(string earlier)
        {
            if (earlier == null) return;

            try
            {
                Directory.Delete(earlier, true);
            }
            catch (Exception error) when (error is IOException || error is UnauthorizedAccessException)
            {
                Debug.LogWarning($"{LogPrefix} 前の成果物を消せなかった。手で消す: {earlier}（{error.Message}）");
            }
        }

        static void CopyFolder(string source, string destination)
        {
            Directory.CreateDirectory(destination);
            foreach (var file in Directory.GetFiles(source))
            {
                File.Copy(file, Path.Combine(destination, Path.GetFileName(file)));
            }

            foreach (var folder in Directory.GetDirectories(source))
            {
                CopyFolder(folder, Path.Combine(destination, Path.GetFileName(folder)));
            }
        }
    }
}