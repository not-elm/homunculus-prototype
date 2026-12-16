using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using Cysharp.Threading.Tasks;
using Hmcs.Actions;
using UnityEngine;
using UnityEngine.Assemblies;

namespace Hmcs.Mods.Host
{
    /// <summary>ビルドした MOD を読み込み、中の行動を取り出す。</summary>
    /// <remarks>
    /// MOD ごとに、宣言、DLL、アセットをまとめたファイルの順に読む。順を逆にすると、MOD で定義した型のアセットが、読めずに消える。
    /// ログは書かない。何を読み、何を飛ばしたかは、結果で返す。
    /// </remarks>
    public sealed class ModLoader
    {
        /// <summary>フォルダーの直下の MOD を、フォルダーの名前の順に、すべて読み込む。</summary>
        /// <remarks>
        /// メインスレッドから呼ぶ。宣言のファイルを持たないフォルダーは、黙って飛ばす。
        /// 読めない MOD は飛ばして、結果の <see cref="ModLoadResult.Failures"/> に入れる。フォルダーがなければ、空の結果を返す。
        /// 取り消されたら、そこまでに読み込んだ MOD を片付けて、<see cref="OperationCanceledException"/> で終わる。
        /// </remarks>
        /// <param name="rootFolder">MOD のフォルダーを並べた、フォルダー。</param>
        /// <param name="cancellationToken">取り消しの合図。</param>
        public async UniTask<ModLoadResult> LoadAllAsync(string rootFolder, CancellationToken cancellationToken)
        {
            if (rootFolder == null) throw new ArgumentNullException(nameof(rootFolder));

            return await LoadAllAsync(new[] { rootFolder }, cancellationToken);
        }

        /// <summary>複数のフォルダーの直下の MOD を、フォルダーを渡した順に、すべて読み込む。</summary>
        /// <remarks>
        /// フォルダーごとの決まりは、フォルダーを 1 つ渡すときと同じである。結果は、1 つにまとめて返す。
        /// 先に読んだフォルダーに、同じ名前の MOD のフォルダーがあれば、あとのものは、宣言のファイルも読まずに、失敗として返す。
        /// 先のものが読めたかどうかは、見ない。MOD の識別子は、フォルダーの名前と同じなので、名前で重なりが分かる。
        /// </remarks>
        /// <param name="rootFolders">MOD のフォルダーを並べた、フォルダーの並び。先のものから読む。</param>
        /// <param name="cancellationToken">取り消しの合図。</param>
        public async UniTask<ModLoadResult> LoadAllAsync(IReadOnlyList<string> rootFolders, CancellationToken cancellationToken)
        {
            if (rootFolders == null) throw new ArgumentNullException(nameof(rootFolders));
            if (rootFolders.Contains(null)) throw new ArgumentException("フォルダーの並びに、null があります。", nameof(rootFolders));

            cancellationToken.ThrowIfCancellationRequested();

            var mods = new List<LoadedMod>();
            var failures = new List<ModLoadFailure>();
            var seen = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            try
            {
                foreach (var folder in rootFolders.SelectMany(FindModFolders))
                {
                    if (IsFirstWithItsName(folder, seen, failures)) await LoadIntoAsync(folder, mods, failures, cancellationToken);
                }
            }
            catch (OperationCanceledException)
            {
                foreach (var mod in mods) mod.Dispose();
                throw;
            }

            return new ModLoadResult(mods, failures);
        }

        /// <summary>同じ名前の MOD のフォルダーを、まだ見ていないかどうかを答える。見ていたら、重なりを、失敗に足す。</summary>
        /// <param name="folder">MOD のフォルダー。</param>
        /// <param name="seen">これまでに見た、MOD のフォルダーの名前と、そのフォルダー。初めての名前は、ここに足す。</param>
        /// <param name="failures">飛ばした MOD を足す先。</param>
        static bool IsFirstWithItsName(string folder, Dictionary<string, string> seen, List<ModLoadFailure> failures)
        {
            var name = Path.GetFileName(folder);
            if (!seen.TryGetValue(name, out var earlier))
            {
                seen.Add(name, folder);
                return true;
            }

            failures.Add(new ModLoadFailure(
                folder,
                new InvalidDataException($"MOD「{name}」は、先に読むフォルダーにもあります（{earlier}）。同じ識別子の MOD は、先のものだけを読みます。")));
            return false;
        }

        static string[] FindModFolders(string rootFolder)
        {
            if (!Directory.Exists(rootFolder)) return Array.Empty<string>();

            return Directory.GetDirectories(rootFolder)
                .Where(folder => File.Exists(Path.Combine(folder, ModManifest.FileName)))
                .OrderBy(Path.GetFileName, StringComparer.Ordinal)
                .ToArray();
        }

        /// <summary>MOD を 1 つ読み込み、読めたら <paramref name="mods"/> に、読めなければ理由を <paramref name="failures"/> に足す。</summary>
        /// <param name="folder">MOD のフォルダー。</param>
        /// <param name="mods">読めた MOD を足す先。</param>
        /// <param name="failures">飛ばした MOD を足す先。</param>
        /// <param name="cancellationToken">取り消しの合図。取り消しは、失敗にせず、そのまま投げる。</param>
        static async UniTask LoadIntoAsync(
            string folder, List<LoadedMod> mods, List<ModLoadFailure> failures, CancellationToken cancellationToken)
        {
            try
            {
                mods.Add(await LoadAsync(folder, cancellationToken));
            }
            catch (Exception error) when (!(error is OperationCanceledException))
            {
                failures.Add(new ModLoadFailure(folder, error));
            }
        }

        static async UniTask<LoadedMod> LoadAsync(string folder, CancellationToken cancellationToken)
        {
            var manifest = await ReadManifestAsync(folder, cancellationToken);
            LoadAssemblies(folder, manifest);
            var assets = await OpenAssetsAsync(folder, manifest, cancellationToken);
            try
            {
                return new LoadedMod(manifest, folder, await LoadActionsAsync(assets, cancellationToken), assets);
            }
            catch
            {
                assets.Unload(true);
                throw;
            }
        }

        static async UniTask<ModManifest> ReadManifestAsync(string folder, CancellationToken cancellationToken)
        {
            var path = Path.Combine(folder, ModManifest.FileName);
            var json = await UniTask.RunOnThreadPool(() => File.ReadAllText(path), cancellationToken: cancellationToken);
            var manifest = ModManifest.FromJson(json);
            var folderName = Path.GetFileName(folder);
            if (manifest.Id != folderName)
            {
                throw new InvalidDataException(
                    $"MOD の識別子「{manifest.Id}」が、フォルダーの名前「{folderName}」と違います。同じ名前にしてください。");
            }

            return manifest;
        }

        /// <summary>宣言の DLL を、順に読む。1 つでもなければ、どれも読まない。</summary>
        /// <remarks>
        /// 同じ名前のアセンブリを、Unity がすでに読んでいれば、読まない。エディターでは、MOD のアセンブリがいつも読まれていて、
        /// もう 1 つ読むと、同じ名前の型が 2 つになる。
        /// </remarks>
        /// <param name="folder">MOD のフォルダー。</param>
        /// <param name="manifest">MOD の宣言。</param>
        static void LoadAssemblies(string folder, ModManifest manifest)
        {
            var missing = manifest.Assemblies.FirstOrDefault(file => !File.Exists(Path.Combine(folder, file)));
            if (missing != null)
            {
                throw new FileNotFoundException($"MOD「{manifest.Id}」の DLL {missing} がありません。", Path.Combine(folder, missing));
            }

            foreach (var file in manifest.Assemblies)
            {
                if (!IsAssemblyLoaded(Path.GetFileNameWithoutExtension(file))) CurrentAssemblies.LoadFromPath(Path.Combine(folder, file));
            }
        }

        static bool IsAssemblyLoaded(string name)
        {
            foreach (var assembly in CurrentAssemblies.GetLoadedAssemblies())
            {
                if (string.Equals(assembly.GetName().Name, name, StringComparison.OrdinalIgnoreCase)) return true;
            }

            return false;
        }

        static async UniTask<AssetBundle> OpenAssetsAsync(string folder, ModManifest manifest, CancellationToken cancellationToken)
        {
            var path = Path.Combine(folder, PlatformFolderName(), ModManifest.AssetsFileName);
            if (!File.Exists(path))
            {
                throw new FileNotFoundException(
                    $"MOD「{manifest.Id}」に、この OS 用のアセットをまとめたファイル（{PlatformFolderName()}/{ModManifest.AssetsFileName}）がありません。",
                    path);
            }

            // NOTE: 開いている途中で待つのをやめると、開いたファイルを閉じられない。開き終えてから、取り消しを見る。
            var assets = await AssetBundle.LoadFromFileAsync(path);
            if (assets == null)
            {
                throw new InvalidDataException($"MOD「{manifest.Id}」の、アセットをまとめたファイルを開けません（{path}）。");
            }

            if (cancellationToken.IsCancellationRequested) assets.Unload(true);
            cancellationToken.ThrowIfCancellationRequested();
            return assets;
        }

        static async UniTask<IReadOnlyList<ActionDefinition>> LoadActionsAsync(AssetBundle assets, CancellationToken cancellationToken)
        {
            var request = assets.LoadAllAssetsAsync<ActionDefinition>();
            await request;
            cancellationToken.ThrowIfCancellationRequested();
            return request.allAssets.OfType<ActionDefinition>().ToArray();
        }

        static string PlatformFolderName()
        {
            switch (Application.platform)
            {
                case RuntimePlatform.WindowsPlayer:
                case RuntimePlatform.WindowsEditor:
                    return ModManifest.WindowsFolderName;
                case RuntimePlatform.OSXPlayer:
                case RuntimePlatform.OSXEditor:
                    return ModManifest.MacFolderName;
                default:
                    throw new PlatformNotSupportedException($"MOD は、Windows と macOS でだけ読み込めます（{Application.platform}）。");
            }
        }
    }
}
