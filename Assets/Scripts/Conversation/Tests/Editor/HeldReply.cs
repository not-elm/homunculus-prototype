using System;
using System.Text;
using System.Threading;
using Cysharp.Threading.Tasks;
using Hmcs.Llm;

namespace Hmcs.Conversation.Tests.Editor
{
    /// <summary>テストが、部分を 1 つずつ届けて、好きなときに終わらせる返事。</summary>
    internal sealed class HeldReply
    {
        readonly UniTaskCompletionSource<LanguageModelAnswer> completion = new UniTaskCompletionSource<LanguageModelAnswer>();
        readonly StringBuilder sent = new StringBuilder();

        Action<string> onText;

        /// <summary>頼みを受けて、テストが終わらせるまで待たせる。</summary>
        /// <param name="receiver">返事の部分を受け取る処理。</param>
        /// <param name="cancellationToken">取り消しの合図。</param>
        internal UniTask<LanguageModelAnswer> StartAsync(Action<string> receiver, CancellationToken cancellationToken)
        {
            onText = receiver;
            return completion.Task.AttachExternalCancellation(cancellationToken);
        }

        /// <summary>返事の部分を 1 つ届ける。</summary>
        /// <param name="piece">届ける部分。</param>
        internal void Send(string piece)
        {
            sent.Append(piece);
            onText(piece);
        }

        /// <summary>届けた部分をつないだものを全文として、返事を終える。</summary>
        /// <param name="usage">使った量。知らせないなら null。</param>
        internal void Finish(TokenUsage usage = null)
        {
            completion.TrySetResult(new LanguageModelAnswer(sent.ToString(), usage));
        }

        /// <summary>返事を、失敗で終える。</summary>
        /// <param name="error">失敗として投げる例外。</param>
        internal void Fail(Exception error)
        {
            completion.TrySetException(error);
        }
    }
}
