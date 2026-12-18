using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using Hmcs.Llm;
using UnityEngine;

namespace Hmcs.Remembering
{
    /// <summary>失敗しても止まらない処理の 1 段を行い、失敗を開発用のログに出す。</summary>
    internal static class Attempts
    {
        const string LogPrefix = "[Memory]";

        /// <summary>1 つの段を行う。失敗したら、開発用のログに種類を出して false を返す。</summary>
        /// <remarks>渡した合図での取り消しは、ログに出さずに、そのまま外へ投げる。</remarks>
        /// <param name="step">行う段。</param>
        /// <param name="failure">失敗したときに、ログに出す文。</param>
        /// <param name="cancellationToken">処理をやめる合図。</param>
        internal static async UniTask<bool> TryAsync(Func<UniTask> step, string failure, CancellationToken cancellationToken)
        {
            try
            {
                await step();
                return true;
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception error)
            {
                // NOTE: 例外の文には、AI に渡した文か、AI の答えか、記憶の文が入りうるので、種類だけを出す。
                Debug.LogWarning($"{LogPrefix} {failure}（{Describe(error)}）。");
                return false;
            }
        }

        static string Describe(Exception error)
        {
            return error is LlmException llm ? $"{nameof(LlmException)}: {llm.Kind}" : error.GetType().Name;
        }
    }
}
