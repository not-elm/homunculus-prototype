using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using Cysharp.Threading.Tasks;
using Hmcs.Actions;
using Hmcs.Actions.Host;
using Hmcs.Mods.Host;
using UnityEngine;

namespace Hmcs.App
{
    public partial class EntryPoint
    {
        const string ModsFolderName = "Mods";
        const string BuiltInModsMenu = "Homunculus/組み込みの MOD をビルド";

        /// <summary>アプリに同梱した MOD を読み込む。読めた MOD、飛ばした MOD、1 つもないことを、ログに出す。</summary>
        /// <remarks>読み込みの失敗では、アプリを止めない。取り消しだけは、その例外で終わる。</remarks>
        /// <param name="cancellationToken">取り消しの合図。</param>
        /// <returns>読めた MOD。使い終えたら、<see cref="UnloadMods"/> で片付ける。</returns>
        static async UniTask<IReadOnlyList<LoadedMod>> LoadModsAsync(CancellationToken cancellationToken)
        {
            var folder = Path.Combine(Application.streamingAssetsPath, ModsFolderName);
            try
            {
                var result = await new ModLoader().LoadAllAsync(folder, cancellationToken);
                LogModLoadResult(result, folder);
                return result.Mods;
            }
            catch (Exception error) when (error is not OperationCanceledException)
            {
                Debug.LogException(error);
                Debug.LogWarning($"{LogPrefix} MOD のフォルダーを読めないので、MOD なしで続ける（{folder}）。");
                return Array.Empty<LoadedMod>();
            }
        }

        static void LogModLoadResult(ModLoadResult result, string folder)
        {
            foreach (var failure in result.Failures)
            {
                Debug.LogWarning($"{LogPrefix} MOD を読めないので、飛ばす: {Path.GetFileName(failure.Folder)}");
                Debug.LogException(failure.Error);
            }

            foreach (var mod in result.Mods)
            {
                Debug.Log($"{LogPrefix} MOD を読み込んだ: {mod.Manifest.Id}（行動 {mod.Actions.Count} 個）");
            }

            if (result.Mods.Count > 0 || result.Failures.Count > 0) return;

            Debug.LogWarning(
                $"{LogPrefix} MOD が 1 つも見つからない（{folder}）。エディターのメニュー「{BuiltInModsMenu}」でビルドする。");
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
