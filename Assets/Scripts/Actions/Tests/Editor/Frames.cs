using System;
using System.Diagnostics;
using Cysharp.Threading.Tasks;
using NUnit.Framework;

namespace Hmcs.Actions.Tests.Editor
{
    /// <summary>テストの中で、フレームが進むのを待つ。</summary>
    internal static class Frames
    {
        /// <summary>待つ長さの上限。</summary>
        static readonly TimeSpan Limit = TimeSpan.FromSeconds(10);

        /// <summary>フレームを数回待つ。待っている間に、起きるはずのないことが起きないかを見るのに使う。</summary>
        /// <param name="count">待つフレームの数。</param>
        internal static async UniTask WaitAsync(int count = 5)
        {
            for (var i = 0; i < count; i++) await UniTask.Yield();
        }

        /// <summary>条件が成り立つまで待つ。成り立たないまま長く過ぎたら、テストを失敗にする。</summary>
        /// <param name="condition">成り立つのを待つ条件。フレームごとに呼ぶ。</param>
        internal static async UniTask UntilAsync(Func<bool> condition)
        {
            var waiting = Stopwatch.StartNew();
            while (!condition())
            {
                if (waiting.Elapsed > Limit) throw new AssertionException("待っていたことが起きませんでした。");

                await UniTask.Yield();
            }
        }
    }
}
