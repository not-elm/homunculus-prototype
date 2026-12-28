using System;
using System.Threading;
using Cysharp.Threading.Tasks;

namespace Hmcs.Actions.Host
{
    /// <summary>1 回の実行で、行動に渡すもの。</summary>
    internal sealed class ActionContext : IActionContext
    {
        /// <summary>考えさせるときに渡せる文の長さの上限。UTF-16 の単位で数える。</summary>
        const int MaxTopicLength = 4000;

        readonly ActionDefinition action;
        readonly Action<string> writeNote;
        readonly IActionMind mind;

        /// <summary>行動が止められたときと、行動が終わったときに、残っている考えを取り消すもの。</summary>
        readonly CancellationTokenSource thinking;

        bool ended;

        /// <summary>実行する行動、することの文、持ち時間の終わりと、体、行動が書いた文の書き手、考えさせる口から作る。</summary>
        /// <param name="action">実行する行動。</param>
        /// <param name="detail">この実行で、具体的にすること。決まっていなければ空の文。</param>
        /// <param name="endsAt">持ち時間の終わり。PC の現地の時刻で渡す。</param>
        /// <param name="body">行動をするキャラクターの体。</param>
        /// <param name="writeNote">行動がログに書いた文を受け取る。文が決まりに合わなければ、<see cref="ArgumentException"/> を投げる。</param>
        /// <param name="mind">キャラクターに考えさせる口。</param>
        /// <param name="stop">行動に止まるよう伝える合図。考えるのも、この合図でやめる。</param>
        internal ActionContext(
            ActionDefinition action, string detail, DateTime endsAt, ICharacterBody body, Action<string> writeNote, IActionMind mind,
            CancellationToken stop)
        {
            this.action = action;
            Detail = detail;
            EndsAt = endsAt;
            Body = body;
            this.writeNote = writeNote;
            this.mind = mind;
            thinking = CancellationTokenSource.CreateLinkedTokenSource(stop);
        }

        /// <inheritdoc />
        public DateTime EndsAt { get; }

        /// <inheritdoc />
        public ICharacterBody Body { get; }

        /// <inheritdoc />
        public string Detail { get; }

        /// <inheritdoc />
        public async UniTask<string> ThinkAsync(string topic, CancellationToken cancellationToken)
        {
            if (!PlayerLoopHelper.IsMainThread) throw new InvalidOperationException("メインスレッドから考えさせてください。");
            RequireTopic(topic);
            if (ended) throw new OperationCanceledException("行動は、もう終わっています。");

            using var either = CancellationTokenSource.CreateLinkedTokenSource(thinking.Token, cancellationToken);
            return await mind.ThinkAsync(action, Detail, topic, either.Token);
        }

        /// <inheritdoc />
        public void LogActivity(string text)
        {
            if (!PlayerLoopHelper.IsMainThread) throw new InvalidOperationException("ログには、メインスレッドから書いてください。");
            if (ended) return;

            writeNote(text);
        }

        /// <summary>行動が終わったことにする。残っている考えを取り消し、これより後に書かれた文は、書き手に渡さない。</summary>
        internal void End()
        {
            ended = true;
            thinking.Cancel();
            thinking.Dispose();
        }

        static void RequireTopic(string topic)
        {
            if (string.IsNullOrWhiteSpace(topic)) throw new ArgumentException("考えることを渡してください。", nameof(topic));
            if (topic.Length > MaxTopicLength)
            {
                throw new ArgumentException($"考えることは、{MaxTopicLength} 文字までにしてください。", nameof(topic));
            }
        }
    }
}
