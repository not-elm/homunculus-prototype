using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using Cysharp.Threading.Tasks;
using Hmcs.Actions;
using Hmcs.Mods.Host;
using NUnit.Framework;
using UnityEngine;

namespace Hmcs.Mods.Tests.Player
{
    /// <summary>アプリに同梱する MOD を読み込んだもの。片付けると、読み込んだ MOD をすべて片付ける。</summary>
    /// <remarks>エディターでは <c>Assets/StreamingAssets/Mods</c>、プレイヤーでは、ビルドに入った同じフォルダーを読む。</remarks>
    internal sealed class BundledMods : IDisposable
    {
        /// <summary>組み込みの MOD の識別子。</summary>
        internal const string BuiltInId = "builtin";

        /// <summary>組み込みの MOD のアセンブリの名前。型を参照せず、名前で確かめる。</summary>
        internal const string BuiltInAssemblyName = "Hmcs.Mods.BuiltIn";

        const string BuildMenu = "Homunculus/組み込みの MOD をビルド";

        BundledMods(ModLoadResult result)
        {
            Result = result;
        }

        /// <summary>同梱する MOD を並べたフォルダー。</summary>
        internal static string Root => Path.Combine(Application.streamingAssetsPath, "Mods");

        /// <summary>組み込みの MOD の成果物のフォルダー。</summary>
        internal static string BuiltInFolder => Path.Combine(Root, BuiltInId);

        /// <summary>読み込みの結果。</summary>
        internal ModLoadResult Result { get; }

        /// <summary>組み込みの MOD の、ご飯を食べる行動。</summary>
        internal ActionDefinition Eat => FindBuiltInAction("eat");

        /// <summary>組み込みの MOD の、考えごとをする行動。</summary>
        internal ActionDefinition Think => FindBuiltInAction("think");

        /// <summary>同梱する MOD を読み込む。成果物がなければ、ビルドのしかたを入れた文で、テストを失敗にする。</summary>
        internal static UniTask<BundledMods> LoadAsync()
        {
            return LoadAsync(Root);
        }

        /// <summary>フォルダーの下の MOD を読み込む。組み込みの MOD の成果物がなければ、テストを失敗にする。</summary>
        /// <param name="rootFolder">MOD のフォルダーを並べた、フォルダー。</param>
        internal static async UniTask<BundledMods> LoadAsync(string rootFolder)
        {
            RequireBuilt();
            return new BundledMods(await new ModLoader().LoadAllAsync(rootFolder, CancellationToken.None));
        }

        /// <summary>複数のフォルダーの下の MOD を、渡した順に読み込む。組み込みの MOD の成果物がなければ、テストを失敗にする。</summary>
        /// <param name="rootFolders">MOD のフォルダーを並べた、フォルダーの並び。</param>
        internal static async UniTask<BundledMods> LoadAsync(IReadOnlyList<string> rootFolders)
        {
            RequireBuilt();
            return new BundledMods(await new ModLoader().LoadAllAsync(rootFolders, CancellationToken.None));
        }

        /// <summary>組み込みの MOD の成果物がなければ、ビルドのしかたを入れた文で、テストを失敗にする。</summary>
        internal static void RequireBuilt()
        {
            if (File.Exists(Path.Combine(BuiltInFolder, ModManifest.FileName))) return;

            Assert.Fail($"組み込みの MOD の成果物がありません。エディターのメニュー「{BuildMenu}」でビルドしてから、テストを実行してください。");
        }

        /// <summary>読み込んだ MOD を、すべて片付ける。</summary>
        public void Dispose()
        {
            foreach (var mod in Result.Mods) mod.Dispose();
        }

        ActionDefinition FindBuiltInAction(string id)
        {
            return Result.Mods.Single(mod => mod.Manifest.Id == BuiltInId).Actions.Single(action => action.Id == id);
        }
    }
}