using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEngine;

namespace Hmcs.Mods
{
    /// <summary>MOD の成果物の宣言。成果物のフォルダーにある <c>mod.json</c> の中身である。</summary>
    /// <remarks>ビルドが書き、アプリが、MOD の DLL を読む前に読む。</remarks>
    [Serializable]
    public sealed class ModManifest
    {
        /// <summary>宣言のファイルの名前。</summary>
        public const string FileName = "mod.json";

        /// <summary>アセットをまとめたファイルの名前。OS ごとのフォルダーに置く。</summary>
        public const string AssetsFileName = "assets";

        /// <summary>Windows 用のアセットをまとめたファイルを置く、フォルダーの名前。</summary>
        public const string WindowsFolderName = "windows";

        /// <summary>macOS 用のアセットをまとめたファイルを置く、フォルダーの名前。</summary>
        public const string MacFolderName = "macos";

        const string IdPattern = @"\A[a-z0-9][a-z0-9._-]{0,63}\z";
        const string AssemblyExtension = ".dll";

        [SerializeField] string id;
        [SerializeField] string[] assemblies;
        [SerializeField] string sdkVersion;
        [SerializeField] string unityVersion;

        /// <summary>宣言を作る。</summary>
        /// <param name="id">MOD の識別子。</param>
        /// <param name="assemblies">MOD に含まれる DLL のファイルの名前。読む順に並べる。</param>
        /// <param name="sdkVersion">ビルドに使った SDK の版。</param>
        /// <param name="unityVersion">ビルドに使った Unity の版。</param>
        /// <exception cref="ArgumentException">識別子か、DLL の名前が、決まりに合わない。</exception>
        public ModManifest(string id, IEnumerable<string> assemblies, string sdkVersion, string unityVersion)
        {
            if (assemblies == null) throw new ArgumentNullException(nameof(assemblies));
            if (!IsValidId(id)) throw new ArgumentException(DescribeBadId(id), nameof(id));

            this.id = id;
            this.assemblies = assemblies.ToArray();
            this.sdkVersion = sdkVersion ?? "";
            this.unityVersion = unityVersion ?? "";
            var badName = this.assemblies.FirstOrDefault(name => !IsPlainDllName(name));
            if (badName != null) throw new ArgumentException(DescribeBadAssembly(badName), nameof(assemblies));
        }

        ModManifest()
        {
        }

        /// <summary>MOD の識別子。成果物のフォルダーの名前と同じである。</summary>
        /// <remarks>英小文字、数字、<c>-</c>、<c>_</c>、<c>.</c> だけの 1〜64 文字で、英小文字か数字で始まる。</remarks>
        public string Id => id;

        /// <summary>MOD に含まれる DLL のファイルの名前。読む順に並んでいる。</summary>
        public IReadOnlyList<string> Assemblies => assemblies;

        /// <summary>ビルドに使った SDK の版。</summary>
        public string SdkVersion => sdkVersion;

        /// <summary>ビルドに使った Unity の版。</summary>
        public string UnityVersion => unityVersion;

        /// <summary>識別子が、決まりに合っているかを調べる。</summary>
        /// <param name="id">調べる識別子。</param>
        /// <returns>合っていれば true。null は false。</returns>
        public static bool IsValidId(string id)
        {
            return id != null && Regex.IsMatch(id, IdPattern);
        }

        /// <summary>宣言のファイルの中身を読む。</summary>
        /// <param name="json">宣言のファイルの中身。</param>
        /// <exception cref="FormatException">JSON として読めない。または、識別子か、DLL の名前が、決まりに合わない。</exception>
        public static ModManifest FromJson(string json)
        {
            var manifest = Parse(json);
            if (manifest == null) throw new FormatException("MOD の宣言が空です。");
            if (!IsValidId(manifest.id)) throw new FormatException(DescribeBadId(manifest.id));

            manifest.assemblies ??= Array.Empty<string>();
            var badName = manifest.assemblies.FirstOrDefault(name => !IsPlainDllName(name));
            if (badName != null) throw new FormatException(DescribeBadAssembly(badName));

            return manifest;
        }

        /// <summary>宣言のファイルに書く中身を作る。</summary>
        public string ToJson()
        {
            return JsonUtility.ToJson(this, true);
        }

        static ModManifest Parse(string json)
        {
            try
            {
                return JsonUtility.FromJson<ModManifest>(json);
            }
            catch (ArgumentException error)
            {
                throw new FormatException("MOD の宣言を、JSON として読めません。", error);
            }
        }

        /// <summary>フォルダーを含まない、DLL のファイルの名前かを調べる。宣言から、MOD のフォルダーの外のファイルを指せないようにする。</summary>
        /// <param name="name">調べる名前。</param>
        static bool IsPlainDllName(string name)
        {
            return name != null
                && name.Length > AssemblyExtension.Length
                && name.EndsWith(AssemblyExtension, StringComparison.OrdinalIgnoreCase)
                && name.IndexOfAny(new[] { '/', '\\', ':' }) < 0;
        }

        static string DescribeBadId(string id)
        {
            return $"MOD の識別子「{id}」が決まりに合いません。英小文字、数字、-、_、. だけの 1〜64 文字で、英小文字か数字で始めてください。";
        }

        static string DescribeBadAssembly(string name)
        {
            return $"MOD の DLL の名前「{name}」が決まりに合いません。フォルダーを含まない、.dll で終わるファイルの名前にしてください。";
        }
    }
}