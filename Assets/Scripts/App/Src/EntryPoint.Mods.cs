using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using Cysharp.Threading.Tasks;
using Hmcs.Actions;
using Hmcs.Actions.Host;
using Hmcs.Mods;
using Hmcs.Mods.Host;
using UnityEngine;

namespace Hmcs.App
{
    public partial class EntryPoint
    {
        const string ModsFolderName = "Mods";
        const string BuiltInModsMenu = "Homunculus/組み込みの MOD をビルド";
        const string BundledFolderLabel = "同梱のフォルダー";
        const string UserFolderLabel = "利用者のフォルダー";

        /// <summary>アプリに同梱した MOD と、利用者が入れた MOD を、この順に読み込む。読めた MOD と、飛ばした MOD を、ログに出す。</summary>
        /// <remarks>
        /// 利用者の MOD は、データの保存先の下のフォルダーに置かれたものを、確かめずに読む。フォルダーがなければ、作る。
        /// 読み込みの失敗では、アプリを止めない。取り消しだけは、その例外で終わる。
        /// </remarks>
        /// <param name="cancellationToken">取り消しの合図。</param>
        /// <returns>読めた MOD。使い終えたら、<see cref="UnloadMods"/> で片付ける。</returns>
        static async UniTask<IReadOnlyList<LoadedMod>> LoadModsAsync(CancellationToken cancellationToken)
        {
            var bundled = Path.Combine(Application.streamingAssetsPath, ModsFolderName);
            var user = Path.GetFullPath(Path.Combine(Application.persistentDataPath, UserMods.FolderName));
            PrepareUserModsFolder(user);
            try
            {
                var result = await new ModLoader().LoadAllAsync(new[] { bundled, user }, cancellationToken);
                LogModLoadResult(result, bundled);
                return result.Mods;
            }
            catch (Exception error) when (error is not OperationCanceledException)
            {
                Debug.LogException(error);
                Debug.LogWarning($"{LogPrefix} MOD のフォルダーを読めないので、MOD なしで続ける（{bundled}、{user}）。");
                return Array.Empty<LoadedMod>();
            }
        }

        /// <summary>利用者の MOD のフォルダーを、なければ作り、場所をログに出す。作れなくても、続ける。</summary>
        /// <param name="folder">利用者の MOD のフォルダー。</param>
        static void PrepareUserModsFolder(string folder)
        {
            try
            {
                Directory.CreateDirectory(folder);
            }
            catch (Exception error) when (error is IOException || error is UnauthorizedAccessException)
            {
                Debug.LogWarning($"{LogPrefix} 利用者の MOD のフォルダーを作れないので、利用者の MOD なしで続ける。{error.Message}");
            }

            Debug.Log($"{LogPrefix} 利用者の MOD のフォルダー: {folder}");
        }

        /// <summary>読み込みの結果を、ログに出す。同梱の MOD が 1 つもないときは、ビルドのしかたを知らせる。</summary>
        /// <param name="result">読み込みの結果。</param>
        /// <param name="bundled">同梱の MOD を並べたフォルダー。</param>
        static void LogModLoadResult(ModLoadResult result, string bundled)
        {
            foreach (var failure in result.Failures)
            {
                Debug.LogWarning($"{LogPrefix} MOD を読めないので、飛ばす: {Path.GetFileName(failure.Folder)}（{FolderLabel(failure.Folder, bundled)}）");
                Debug.LogException(failure.Error);
            }

            foreach (var mod in result.Mods)
            {
                Debug.Log($"{LogPrefix} MOD を読み込んだ: {mod.Manifest.Id}（行動 {mod.Actions.Count} 個、{FolderLabel(mod.Folder, bundled)}）");
            }

            var folders = result.Mods.Select(mod => mod.Folder).Concat(result.Failures.Select(failure => failure.Folder));
            if (folders.Any(folder => IsDirectlyUnder(folder, bundled))) return;

            Debug.LogWarning(
                $"{LogPrefix} 同梱の MOD が 1 つも見つからない（{bundled}）。エディターのメニュー「{BuiltInModsMenu}」でビルドする。");
        }

        static string FolderLabel(string modFolder, string bundled)
        {
            return IsDirectlyUnder(modFolder, bundled) ? BundledFolderLabel : UserFolderLabel;
        }

        static bool IsDirectlyUnder(string modFolder, string parent)
        {
            var actual = Path.GetFullPath(Path.GetDirectoryName(modFolder) ?? string.Empty);
            return string.Equals(actual, Path.GetFullPath(parent), StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>読み込んだ MOD の行動を、登録簿の最後に、順に足す。終わったら、登録簿の行動の識別子を、ログに出す。</summary>
        /// <remarks>登録できない行動（識別子が重なる、決まりに合わない）は、警告を出して飛ばす。</remarks>
        /// <param name="mods">読み込んだ MOD。</param>
        /// <param name="actions">行動を足す登録簿。</param>
        static void RegisterModActions(IReadOnlyList<LoadedMod> mods, ActionRegistry actions)
        {
            foreach (var mod in mods)
            {
                foreach (var action in mod.Actions) RegisterModAction(mod, action, actions);
            }

            Debug.Log($"{LogPrefix} 登録した行動: {string.Join(", ", actions.All.Select(action => action.Id))}");
        }

        static void RegisterModAction(LoadedMod mod, ActionDefinition action, ActionRegistry actions)
        {
            try
            {
                actions.Register(action);
            }
            catch (ArgumentException error)
            {
                Debug.LogWarning($"{LogPrefix} MOD {mod.Manifest.Id} の行動を登録できないので、飛ばす。{error.Message}");
            }
        }

        static void UnloadMods(IReadOnlyList<LoadedMod> mods)
        {
            foreach (var mod in mods) mod.Dispose();
        }
    }
}
