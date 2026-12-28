using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using Cysharp.Threading.Tasks;
using Hmcs.Llm;
using Hmcs.Memory;
using Hmcs.Remembering;

namespace Hmcs.Conversation
{
    /// <summary>利用者の発言に、AI に頼んで、その人物として答える。キャラクターから話しかけた文も受け取る。やり取りは保存先に残す。</summary>
    /// <remarks>
    /// 1 つの保存先には、1 つだけ作る。同じキャラクターへの発言を届いた順に答えるための順番待ちは、このオブジェクトの中でだけ効く。
    /// </remarks>
    public sealed class Conversationalist
    {
        /// <summary>AI に渡すやり取りの数。今の利用者の発言を含む。</summary>
        const int HistoryLimit = 40;

        /// <summary>返事に使う記憶を選ぶのに渡す、新しいほうからの発言の数。今の利用者の発言を含む。</summary>
        const int RecallLimit = 4;

        readonly ILanguageModel languageModel;
        readonly IChatHistoryStore history;
        readonly Func<DateTime> clock;
        readonly IReplyRecall recall;
        readonly ConversationTurns turns = new ConversationTurns();

        /// <summary>返事を頼む AI、発言の保存先、時計、記憶の取り出しから作る。どれも閉じない。</summary>
        /// <param name="languageModel">返事を頼む AI。</param>
        /// <param name="history">発言の保存先。</param>
        /// <param name="clock">PC の現地の時刻を返す。発言を保存するたびに呼ぶ。</param>
        /// <param name="recall">返事に使う記憶を選ぶ部品。null なら、記憶を使わず、覚えていることがないと伝える。</param>
        public Conversationalist(
            ILanguageModel languageModel, IChatHistoryStore history, Func<DateTime> clock, IReplyRecall recall = null)
        {
            this.languageModel = languageModel;
            this.history = history;
            this.clock = clock;
            this.recall = recall;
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

        /// <summary>キャラクターから話しかける文を、その人物の発言として保存し、返す。</summary>
        /// <remarks>
        /// メインスレッドから呼ぶ。同じペルソナへの発言に答えている間は、答え終わるのを待つ。
        /// AI には頼まない。保存した文は、ほかの発言と同じように、次の返事の材料になる。
        /// </remarks>
        /// <param name="persona">話しかけるペルソナ。</param>
        /// <param name="text">話しかける文。</param>
        /// <param name="prepare">
        /// 番が来てから、保存する前に、メインスレッドで呼ばれる備え。もう話しかけるべきでなければ、false を返す。
        /// </param>
        /// <param name="cancellationToken">取り消しの合図。</param>
        /// <returns>保存した発言。<paramref name="prepare"/> が断ったら、何も保存せずに null。</returns>
        /// <exception cref="ArgumentException">引数が決まりに合わない。何も保存しない。</exception>
        /// <exception cref="InvalidOperationException">メインスレッドの外から呼んだ。</exception>
        /// <exception cref="IOException">発言の保存先を使えない。</exception>
        public async UniTask<ChatUtterance> OpenAsync(
            Persona persona, string text, Func<CancellationToken, UniTask<bool>> prepare, CancellationToken cancellationToken)
        {
            RequireMainThread();
            if (persona == null) throw new ArgumentNullException(nameof(persona));
            if (prepare == null) throw new ArgumentNullException(nameof(prepare));
            RequireUtterance(persona, ChatSpeaker.Character, text);
            cancellationToken.ThrowIfCancellationRequested();

            using (await turns.WaitAsync(persona.Id, cancellationToken))
            {
                if (!await prepare(cancellationToken)) return null;

                cancellationToken.ThrowIfCancellationRequested();
                var speech = new ChatUtterance(persona.Id, ChatSpeaker.Character, text, clock());
                await history.AppendAsync(speech, cancellationToken);
                return speech;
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

            RequireUtterance(persona, ChatSpeaker.User, text);
        }

        /// <summary>文を、発言として保存できることを確かめる。文の決まりは発言の型が持っているので、作ってみて確かめる。</summary>
        /// <param name="persona">やり取りをしているペルソナ。</param>
        /// <param name="speaker">話し手。</param>
        /// <param name="text">確かめる文。発言の型の引数と同じ名前なので、例外は、この名前で届く。</param>
        static void RequireUtterance(Persona persona, ChatSpeaker speaker, string text)
        {
            _ = new ChatUtterance(persona.Id, speaker, text, default);
        }

        async UniTask<ChatUtterance> ExchangeAsync(
            Persona persona, string text, DailyPlan plan, Action<string> onText, CancellationToken cancellationToken)
        {
            await history.AppendAsync(new ChatUtterance(persona.Id, ChatSpeaker.User, text, clock()), cancellationToken);
            var recent = await history.ReadLatestAsync(persona.Id, HistoryLimit, cancellationToken);
            var memories = await RecallAsync(persona, recent, cancellationToken);

            var request = ConversationPrompt.CreateRequest(persona, plan, recent, memories);
            var answer = await languageModel.StreamTextAsync(request, onText, cancellationToken);

            var reply = ToReply(persona, answer);
            await history.AppendAsync(reply, cancellationToken);
            return reply;
        }

        /// <summary>新しいほうから 4 つの発言を渡して、返事に使う記憶を選ぶ。取り出しの部品がなければ、何も選ばない。</summary>
        /// <param name="persona">返事をするペルソナ。</param>
        /// <param name="recent">これまでのやり取り。古い順に並べ、最後を、今の利用者の発言にする。</param>
        /// <param name="cancellationToken">取り消しの合図。</param>
        UniTask<IReadOnlyList<MemoryRecord>> RecallAsync(
            Persona persona, IReadOnlyList<ChatUtterance> recent, CancellationToken cancellationToken)
        {
            if (recall == null) return UniTask.FromResult<IReadOnlyList<MemoryRecord>>(Array.Empty<MemoryRecord>());

            var latest = recent.Skip(Math.Max(0, recent.Count - RecallLimit)).ToArray();
            return recall.RecallAsync(persona, latest, cancellationToken);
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
