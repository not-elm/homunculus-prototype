using System;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using NUnit.Framework;

namespace Hmcs.Llm.Tests.Player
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

        /// <summary>決めた時間のうちに終わることを確かめる。</summary>
        /// <param name="task">終わるのを待つ処理。</param>
        /// <param name="limit">待つ時間の上限。</param>
        internal static async UniTask CompletesWithinAsync(Task task, TimeSpan limit)
        {
            var first = await Task.WhenAny(task, Task.Delay(limit));
            if (first != task) throw new AssertionException($"{limit.TotalSeconds} 秒のうちに終わりませんでした。");

            await task;
        }
    }
}
