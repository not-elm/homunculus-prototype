using System;
using System.Collections.Generic;
using Hmcs.Actions;
using UnityEngine;

namespace Hmcs.Mods.Host
{
    /// <summary>読み込んだ MOD。宣言と、中の行動を持つ。</summary>
    /// <remarks>片付けると、アセットをまとめたファイルを閉じる。行動は、片付けたあとは使えない。</remarks>
    public sealed class LoadedMod : IDisposable
    {
        AssetBundle assets;

        /// <summary>読み込んだ MOD を作る。</summary>
        /// <param name="manifest">MOD の宣言。</param>
        /// <param name="folder">読んだ、MOD のフォルダー。</param>
        /// <param name="actions">MOD に入っている行動。</param>
        /// <param name="assets">開いてある、アセットをまとめたファイル。片付けるときに閉じる。</param>
        internal LoadedMod(ModManifest manifest, string folder, IReadOnlyList<ActionDefinition> actions, AssetBundle assets)
        {
            Manifest = manifest;
            Folder = folder;
            Actions = actions;
            this.assets = assets;
        }

        /// <summary>MOD の宣言。識別子は、ここから読む。</summary>
        public ModManifest Manifest { get; }

        /// <summary>読んだ、MOD のフォルダー。</summary>
        public string Folder { get; }

        /// <summary>MOD に入っている行動のすべて。</summary>
        public IReadOnlyList<ActionDefinition> Actions { get; }

        /// <summary>アセットをまとめたファイルを閉じる。2 回呼んでもよい。</summary>
        public void Dispose()
        {
            if (assets == null) return;

            assets.Unload(true);
            assets = null;
        }
    }
}