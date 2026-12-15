using System.Collections.Generic;

namespace Hmcs.Mods.Host
{
    /// <summary>フォルダーの下の MOD を読み込んだ結果。読めた MOD と、飛ばした MOD を持つ。</summary>
    public sealed class ModLoadResult
    {
        /// <summary>結果を作る。</summary>
        /// <param name="mods">読めた MOD。フォルダーの名前の順に並べる。</param>
        /// <param name="failures">飛ばした MOD。フォルダーの名前の順に並べる。</param>
        internal ModLoadResult(IReadOnlyList<LoadedMod> mods, IReadOnlyList<ModLoadFailure> failures)
        {
            Mods = mods;
            Failures = failures;
        }

        /// <summary>読めた MOD。フォルダーの名前の順に並んでいる。使い終えたら、1 つずつ片付ける。</summary>
        public IReadOnlyList<LoadedMod> Mods { get; }

        /// <summary>読めずに飛ばした MOD。フォルダーの名前の順に並んでいる。</summary>
        public IReadOnlyList<ModLoadFailure> Failures { get; }
    }
}