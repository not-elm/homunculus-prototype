using System;
using Cysharp.Threading.Tasks;

namespace Hmcs.Actions.Host
{
    /// <summary>1 回の実行で、行動に渡すもの。</summary>
    internal sealed class ActionContext : IActionContext
    {
        readonly Action<string> writeNote;
        bool ended;

        /// <summary>持ち時間の終わりと、体と、行動が書いた文の書き手から作る。</summary>
        /// <param name="endsAt">持ち時間の終わり。PC の現地の時刻で渡す。</param>
        /// <param name="body">行動をするキャラクターの体。</param>
        /// <param name="writeNote">行動がログに書いた文を受け取る。文が決まりに合わなければ、<see cref="ArgumentException"/> を投げる。</param>
        internal ActionContext(DateTime endsAt, ICharacterBody body, Action<string> writeNote)
        {
            EndsAt = endsAt;
            Body = body;
            this.writeNote = writeNote;
        }

        /// <inheritdoc />
        public DateTime EndsAt { get; }

        /// <inheritdoc />
        public ICharacterBody Body { get; }

        /// <inheritdoc />
        public void LogActivity(string text)
        {
            if (!PlayerLoopHelper.IsMainThread) throw new InvalidOperationException("ログには、メインスレッドから書いてください。");
            if (ended) return;

            writeNote(text);
        }

        /// <summary>行動が終わったことにする。これより後に書かれた文は、書き手に渡さない。</summary>
        internal void End()
        {
            ended = true;
        }
    }
}
