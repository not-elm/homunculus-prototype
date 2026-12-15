using System;
using Cysharp.Threading.Tasks;
using NUnit.Framework;

namespace Hmcs.Characters.Tests.Player
{
    /// <summary>非同期の処理の終わり方を確かめる。NUnit の ThrowsAsync はメインスレッドを止めるので使わない。</summary>
    internal static class AsyncAssert
    {
        /// <summary>処理が <typeparamref name="T"/> で終わることを確かめ、その例外を返す。</summary>
        /// <param name="action">例外で終わるはずの処理。</param>
        internal static async UniTask<T> ThrowsAsync<T>(Func<UniTask> action) where T : Exception
        {
            try
            {
                await action();
            }
            catch (T error)
            {
                return error;
            }

            throw new AssertionException($"{typeof(T).Name} が投げられませんでした。");
        }
    }
}
