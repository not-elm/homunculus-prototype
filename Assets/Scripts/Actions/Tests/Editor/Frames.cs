using System;
using Cysharp.Threading.Tasks;
using NUnit.Framework;

namespace Hmcs.Actions.Tests.Editor
{
    /// <summary>テストの中で、フレームが進むのを待つ。</summary>
    internal static class Frames
    {
        const int Limit = 600;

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
            for (var i = 0; i < Limit; i++)
            {
                if (condition()) return;

                await UniTask.Yield();
            }

            throw new AssertionException("待っていたことが起きませんでした。");
        }
    }
}
