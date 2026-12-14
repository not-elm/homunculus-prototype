using System;
using System.IO;
using System.Threading;
using Cysharp.Threading.Tasks;
using Hmcs.Llm;
using Hmcs.Memory;

namespace Hmcs.Conversation
{
    /// <summary>利用者の発言に、AI に頼んで、その人物として答える。やり取りは保存先に残す。</summary>
    /// <remarks>
    /// 1 つの保存先には、1 つだけ作る。同じキャラクターへの発言を届いた順に答えるための順番待ちは、このオブジェクトの中でだけ効く。
    /// </remarks>
    public sealed class Conversationalist
    {
        /// <summary>AI に渡すやり取りの数。今の利用者の発言を含む。</summary>
        const int HistoryLimit = 40;

        readonly ILanguageModel languageModel;
        readonly IChatHistoryStore history;
        readonly Func<DateTime> clock;
        readonly ConversationTurns turns = new ConversationTurns();

        /// <summary>返事を頼む AI、発言の保存先、時計から作る。AI も保存先も閉じない。</summary>
        /// <param name="languageModel">返事を頼む AI。</param>
        /// <param name="history">発言の保存先。</param>
        /// <param name="clock">PC の現地の時刻を返す。発言を保存するたびに呼ぶ。</param>
        public Conversationalist(ILanguageModel languageModel, IChatHistoryStore history, Func<DateTime> clock)
        {
            this.languageModel = languageModel;
            this.history = history;
            this.clock = clock;
        }

        /// <summary>利用者の発言を保存し、その人物としての返事を作って保存し、返す。</summary>
        /// <remarks>
        /// メインスレッドから呼ぶ。同じペルソナへの前の発言が終わっていなければ、終わるのを待つ。
        /// 失敗するか、利用者の発言を保存したあとに取り消されると、利用者の発言は残り、返事は保存されない。
        /// それまでに <paramref name="onText"/> に渡した部分は取り消せないので、画面に出した分は、呼ぶ側が消す。
        /// </remarks>
        /// <param name="persona">返事をするペルソナ。</param>
        /// <param name="text">利用者の発言の文。</param>
        /// <param name="plan">ペルソナの今日の計画。なければ null。</param>
        /// <param name="onText">
        /// 返事の届いた部分を、届いた順に受け取る。メインスレッドで呼ばれる。ここで投げた例外は、頼んだ側にそのまま届く。
        /// </param>
        /// <param name="cancellationToken">取り消しの合図。</param>
        /// <returns>保存した返事。文は、<paramref name="onText"/> に渡した部分を順につないだものと同じである。</returns>
        /// <exception cref="ArgumentException">引数が決まりに合わない。何も保存しない。</exception>
        /// <exception cref="InvalidOperationException">メインスレッドの外から呼んだ。</exception>
        /// <exception cref="LlmException">AI に返事を書いてもらえない。または、返事を発言として保存できない。</exception>
        /// <exception cref="IOException">発言の保存先を使えない。または、保存されている発言を読めない。</exception>
        public async UniTask<ChatUtterance> ReplyAsync(
            Persona persona,
            string text,
            DailyPlan plan,
            Action<string> onText,
            CancellationToken cancellationToken)
        {
            RequireMainThread();
            RequireUsable(persona, text, plan, onText);
            cancellationToken.ThrowIfCancellationRequested();

            using (await turns.WaitAsync(persona.Id, cancellationToken))
            {
                return await ExchangeAsync(persona, text, plan, onText, cancellationToken);
            }
        }

        static void RequireMainThread()
        {
            if (PlayerLoopHelper.IsMainThread) return;

            throw new InvalidOperationException("会話は、メインスレッドから頼んでください。");
        }

        static void RequireUsable(Persona persona, string text, DailyPlan plan, Action<string> onText)
        {
            if (persona == null) throw new ArgumentNullException(nameof(persona));
            if (onText == null) throw new ArgumentNullException(nameof(onText));
            if (plan != null && plan.PersonaId != persona.Id)
            {
                throw new ArgumentException("このペルソナの計画ではありません。", nameof(plan));
            }

            // NOTE: 文の決まりは発言の型が持っているので、作ってみて確かめる。引数の名前は、どちらも text である。
            _ = new ChatUtterance(persona.Id, ChatSpeaker.User, text, default);
        }

        async UniTask<ChatUtterance> ExchangeAsync(
            Persona persona, string text, DailyPlan plan, Action<string> onText, CancellationToken cancellationToken)
        {
            await history.AppendAsync(new ChatUtterance(persona.Id, ChatSpeaker.User, text, clock()), cancellationToken);
            var recent = await history.ReadLatestAsync(persona.Id, HistoryLimit, cancellationToken);

            var request = ConversationPrompt.CreateRequest(persona, plan, recent);
            var answer = await languageModel.StreamTextAsync(request, onText, cancellationToken);

            var reply = ToReply(persona, answer);
            await history.AppendAsync(reply, cancellationToken);
            return reply;
        }

        /// <summary>届いた返事を、今の時刻のキャラクターの発言にする。</summary>
        /// <param name="persona">返事をしたペルソナ。</param>
        /// <param name="answer">AI から届いた返事。</param>
        /// <exception cref="LlmException">返事が、空白だけか、保存できない文字を含んでいる。</exception>
        ChatUtterance ToReply(Persona persona, LanguageModelAnswer answer)
        {
            try
            {
                return new ChatUtterance(persona.Id, ChatSpeaker.Character, answer.Text, clock());
            }
            catch (ArgumentException)
            {
                throw new LlmException(
                    LlmFailureKind.UnusableAnswer, "AI の返事を、発言として保存できませんでした。", usage: answer.Usage);
            }
        }
    }
}
