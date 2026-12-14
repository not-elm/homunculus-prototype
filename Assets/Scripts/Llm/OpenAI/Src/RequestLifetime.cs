using System;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Net.Sockets;
using System.Threading;
using System.Threading.Tasks;

namespace Hmcs.Llm.OpenAI
{
    /// <summary>頼み 1 つを、いつ止めるかを受け持ち、止めた理由に合う例外にする。</summary>
    internal sealed class RequestLifetime : IDisposable
    {
        readonly CancellationTokenSource stopping;
        readonly CancellationToken caller;
        readonly CancellationToken closing;
        readonly TimeSpan silenceLimit;

        /// <summary>何も届かないまま待つ時間を、今から数え始める。</summary>
        /// <param name="silenceLimit">何も届かないまま待つ時間の上限。</param>
        /// <param name="caller">呼ぶ側の取り消し。</param>
        /// <param name="closing">接続を閉じるときに取り消される。</param>
        internal RequestLifetime(TimeSpan silenceLimit, CancellationToken caller, CancellationToken closing)
        {
            this.silenceLimit = silenceLimit;
            this.caller = caller;
            this.closing = closing;
            stopping = CancellationTokenSource.CreateLinkedTokenSource(caller, closing);
            NoteArrival();
        }

        /// <summary>頼みを止めるときに、取り消される。</summary>
        internal CancellationToken Token => stopping.Token;

        /// <summary>何かが届いたので、待つ時間を初めから数え直す。</summary>
        internal void NoteArrival()
        {
            stopping.CancelAfter(silenceLimit);
        }

        /// <summary>頼みを止める。</summary>
        internal void Stop()
        {
            stopping.Cancel();
        }

        /// <summary>呼ぶ側が取り消したか、接続が閉じられていれば、取り消しとして終える。</summary>
        internal void ThrowIfCanceled()
        {
            caller.ThrowIfCancellationRequested();
            closing.ThrowIfCancellationRequested();
        }

        /// <summary>通信を行い、その失敗を、呼ぶ側に約束した例外にする。</summary>
        /// <remarks>止めたときに出る例外の型は、止めた瞬間によって変わる。型ではなく、止めた理由を見て決める。</remarks>
        /// <param name="communicate">通信を行う処理。</param>
        internal async Task<T> GuardAsync<T>(Func<Task<T>> communicate)
        {
            try
            {
                return await communicate().ConfigureAwait(false);
            }
            catch (Exception) when (stopping.IsCancellationRequested)
            {
                ThrowIfCanceled();
                throw new LlmException(LlmFailureKind.Temporary, "接続先から何も届かないまま、待つ時間の上限になりました。");
            }
            catch (Exception error) when (IsCommunicationError(error))
            {
                throw new LlmException(LlmFailureKind.Temporary, "接続先と通信できませんでした。", error);
            }
        }

        static bool IsCommunicationError(Exception error)
        {
            return error is HttpRequestException or WebException or IOException or SocketException;
        }

        /// <summary>使い終わったものを片付ける。受信が終わってから呼ぶ。</summary>
        public void Dispose()
        {
            stopping.Dispose();
        }
    }
}
