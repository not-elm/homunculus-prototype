using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace Hmcs.Mods.Editor
{
    /// <summary>MOD の宣言を探し、1 つ、または複数をビルドして、結果をログで知らせる。</summary>
    /// <remarks>
    /// インスペクター、MOD の一覧のウィンドウ、アプリの組み込みの MOD のビルドが、同じ口を使う。
    /// 作者のビルドのスクリプトからも呼べる。断られたビルドは、例外にせず、エラーのログと戻り値で知らせる。
    /// </remarks>
    public static class ModBuildRunner
    {
        const string LogPrefix = "[Mods]";
        const string AssetsFolder = "Assets";

        /// <summary>エディターを動かしている OS 向けの、ビルドの対象。</summary>
        /// <exception cref="PlatformNotSupportedException">エディターが、Windows でも macOS でもない。</exception>
        public static BuildTarget EditorTarget
        {
            get
            {
                switch (Application.platform)
                {
                    case RuntimePlatform.WindowsEditor:
                        return BuildTarget.StandaloneWindows64;
                    case RuntimePlatform.OSXEditor:
                        return BuildTarget.StandaloneOSX;
                    default:
                        throw new PlatformNotSupportedException($"MOD は、Windows か macOS のエディターでビルドしてください（{Application.platform}）。");
                }
            }
        }

        /// <summary>フォルダーの下にある、MOD の宣言のアセットを探す。</summary>
        /// <param name="folders">探すフォルダー。プロジェクトから見たパスで渡す。何も渡さなければ、<c>Assets</c> の下すべてを探す。ないフォルダーは飛ばす。</param>
        /// <returns>宣言のアセットのパス。パスの順に並べる。</returns>
        public static IReadOnlyList<string> FindModPaths(params string[] folders)
        {
            var searched = folders == null || folders.Length == 0 ? new[] { AssetsFolder } : folders;
            var existing = searched.Where(AssetDatabase.IsValidFolder).ToArray();
            if (existing.Length == 0) return Array.Empty<string>();

            return AssetDatabase.FindAssets("t:" + nameof(ModDefinition), existing)
                .Select(AssetDatabase.GUIDToAssetPath)
                .Distinct()
                .OrderBy(path => path, StringComparer.Ordinal)
                .ToArray();
        }

        /// <summary>MOD を 1 つビルドする。成果物の場所か、断られた理由を、ログに出す。</summary>
        /// <param name="modPath">MOD の宣言のアセットのパス。</param>
        /// <param name="outputRoot">出力先のフォルダー。この下の、MOD の識別子の名前のフォルダーに、成果物ができる。</param>
        /// <param name="target">対象の OS。</param>
        /// <returns>ビルドできたら true。</returns>
        public static bool TryBuild(string modPath, string outputRoot, BuildTarget target)
        {
            if (modPath == null) throw new ArgumentNullException(nameof(modPath));

            var mod = AssetDatabase.LoadAssetAtPath<ModDefinition>(modPath);
            if (mod == null)
            {
                Debug.LogError($"{LogPrefix} MOD の宣言のアセットがないので、ビルドできなかった: {modPath}");
                return false;
            }

            // NOTE: ビルドの間に、Unity が宣言のアセットを読み込み直すことがある。ログに使う識別子は、先に読む。
            var id = mod.Id;
            try
            {
                var folder = ModBuilder.Build(mod, outputRoot, target);
                Debug.Log($"{LogPrefix} MOD「{id}」をビルドした: {folder}");
                return true;
            }
            catch (Exception error) when (error is ArgumentException || error is InvalidOperationException)
            {
                Debug.LogError($"{LogPrefix} MOD「{id}」をビルドできなかった（{modPath}）。{FirstLine(error.Message)}");
                return false;
            }
        }

        /// <summary>文の最初の行を返す。引数の例外は、2 行目に引数の名前を足すので、それを落とす。</summary>
        /// <param name="message">例外の文。</param>
        static string FirstLine(string message)
        {
            return message.Split('\n')[0].TrimEnd();
        }

        /// <summary>複数の MOD を、順にビルドする。1 つがビルドできなくても、残りをビルドする。</summary>
        /// <remarks>MOD ごとに、プロジェクトのスクリプトをコンパイルするので、1 つにつき数十秒かかる。</remarks>
        /// <param name="modPaths">MOD の宣言のアセットのパス。この順にビルドする。</param>
        /// <param name="outputRoot">出力先のフォルダー。</param>
        /// <param name="target">対象の OS。</param>
        /// <returns>すべてビルドできたら true。1 つでもできなければ false。</returns>
        public static bool TryBuildAll(IEnumerable<string> modPaths, string outputRoot, BuildTarget target)
        {
            return BuildEach(modPaths, outputRoot, target, out _);
        }

        /// <summary>複数の MOD を、この PC のアプリの、利用者の MOD のフォルダーに、エディターの OS 向けにビルドする。</summary>
        /// <remarks>動いているアプリは、前に読んだ MOD を使い続ける。入れた MOD は、アプリを起動し直すと読まれる。</remarks>
        /// <param name="modPaths">MOD の宣言のアセットのパス。この順にビルドする。</param>
        /// <returns>すべてビルドできたら true。1 つでもできなければ false。</returns>
        public static bool TryInstallAll(IEnumerable<string> modPaths)
        {
            var installed = BuildEach(modPaths, AppUserMods.Folder, EditorTarget, out var built);
            if (built > 0) Debug.Log($"{LogPrefix} アプリに入れた MOD は、アプリを起動し直すと読まれる。");
            return installed;
        }

        /// <summary>MOD を順にビルドし、何個できたかを、最後に 1 行で知らせる。</summary>
        /// <param name="modPaths">MOD の宣言のアセットのパス。</param>
        /// <param name="outputRoot">出力先のフォルダー。</param>
        /// <param name="target">対象の OS。</param>
        /// <param name="built">ビルドできた数。</param>
        /// <returns>すべてビルドできたら true。</returns>
        static bool BuildEach(IEnumerable<string> modPaths, string outputRoot, BuildTarget target, out int built)
        {
            if (modPaths == null) throw new ArgumentNullException(nameof(modPaths));
            if (string.IsNullOrWhiteSpace(outputRoot)) throw new ArgumentException("出力先のフォルダーを渡してください。", nameof(outputRoot));

            var paths = modPaths.ToArray();
            built = paths.Count(path => TryBuild(path, outputRoot, target));
            var summary = $"{LogPrefix} MOD を、{paths.Length} 個のうち {built} 個ビルドした: {outputRoot}";
            if (built == paths.Length)
            {
                Debug.Log(summary);
            }
            else
            {
                Debug.LogWarning(summary);
            }

            return built == paths.Length;
        }
    }
}
