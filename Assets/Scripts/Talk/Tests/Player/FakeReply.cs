using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using Cysharp.Threading.Tasks;

namespace Hmcs.Talk.Tests.Player
{
    /// <summary>テストが手で動かす、偽の返事。部分を 1 つずつ届け、好きなときに終わらせる。</summary>
    internal sealed class FakeReply
    {
        readonly List<Call> calls = new List<Call>();

        /// <summary>受け取った発言。呼ばれた順に並ぶ。</summary>
        internal IReadOnlyList<string> Texts => calls.Select(call => call.Text).ToArray();

        /// <summary>取り消しが届いた回数。</summary>
        internal int CancelledCount { get; private set; }

        /// <summary>発言を受け取る。テストが終わらせるまで、終わらない。</summary>
        /// <param name="text">利用者の発言。</param>
        /// <param name="onText">返事の部分を受け取る処理。</param>
        /// <param name="cancellationToken">取り消しの合図。</param>
        internal UniTask ReplyAsync(string text, Action<string> onText, CancellationToken cancellationToken)
        {
            var call = new Call(text, onText);
            calls.Add(call);
            cancellationToken.Register(() => Cancel(call, cancellationToken));
            return call.Source.Task;
        }

        /// <summary>いちばん新しい発言への、返事の部分を届ける。</summary>
        /// <param name="part">返事の部分。</param>
        internal void Deliver(string part)
        {
            calls[calls.Count - 1].OnText(part);
        }

        /// <summary>決めた番号の発言への、返事の部分を届ける。取り消されたあとでも届ける。</summary>
        /// <param name="index">発言の番号。最初が 0。</param>
        /// <param name="part">返事の部分。</param>
        internal void DeliverTo(int index, string part)
        {
            calls[index].OnText(part);
        }

        /// <summary>いちばん新しい発言への返事を、成功で終える。</summary>
        internal void Complete()
        {
            calls[calls.Count - 1].Source.TrySetResult();
        }

        /// <summary>いちばん新しい発言への返事を、失敗で終える。</summary>
        /// <param name="error">投げる例外。</param>
        internal void Fail(Exception error)
        {
            calls[calls.Count - 1].Source.TrySetException(error);
        }

        void Cancel(Call call, CancellationToken cancellationToken)
        {
            CancelledCount++;
            call.Source.TrySetCanceled(cancellationToken);
        }

        /// <summary>受け取った 1 つの発言と、その返事の終わらせ方。</summary>
        sealed class Call
        {
            /// <summary>発言を受け取ったときの中身から作る。</summary>
            /// <param name="text">利用者の発言。</param>
            /// <param name="onText">返事の部分を受け取る処理。</param>
            internal Call(string text, Action<string> onText)
            {
                Text = text;
                OnText = onText;
            }

            /// <summary>利用者の発言。</summary>
            internal string Text { get; }

            /// <summary>返事の部分を受け取る処理。</summary>
            internal Action<string> OnText { get; }

            /// <summary>返事を終わらせるための口。</summary>
            internal UniTaskCompletionSource Source { get; } = new UniTaskCompletionSource();
        }
    }
}
