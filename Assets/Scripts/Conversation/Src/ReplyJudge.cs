using System;
using System.IO;
using System.Linq;
using System.Threading;
using Cysharp.Threading.Tasks;
using Hmcs.Llm;
using Hmcs.Memory;

namespace Hmcs.Conversation
{
    /// <summary>
    /// 返事のあとに、会話の区切り（新しい会話が始まったか、会話が終わったか）と、今日のこれからの計画を変える必要が出たかを、
    /// 1 回の頼みで AI に判断してもらう。
    /// </summary>
    /// <remarks>判断するだけで、区切りも残さず、計画も作り直さない。いつ判断し、答えをどう使うかは、呼ぶ側が決める。</remarks>
    public sealed class ReplyJudge
    {
        /// <summary>AI に渡す発言の数。判断する返事を含む。</summary>
        const int HistoryLimit = 10;

        readonly ILanguageModel languageModel;
        readonly IChatHistoryStore history;
        readonly Func<DateTime> clock;

        /// <summary>判断を頼む AI、発言の保存先、時計から作る。AI も保存先も閉じない。</summary>
        /// <param name="languageModel">判断を頼む AI。</param>
        /// <param name="history">発言の保存先。</param>
        /// <param name="clock">PC の現地の時刻を返す。判断を頼むたびに呼ぶ。</param>
        public ReplyJudge(ILanguageModel languageModel, IChatHistoryStore history, Func<DateTime> clock)
        {
            this.languageModel = languageModel ?? throw new ArgumentNullException(nameof(languageModel));
            this.history = history ?? throw new ArgumentNullException(nameof(history));
            this.clock = clock ?? throw new ArgumentNullException(nameof(clock));
        }

        /// <summary>渡した返事までの会話を AI に見せて、会話の区切りと、計画を渡したときは計画を変える必要が出たかを、判断してもらう。</summary>
        /// <remarks>
        /// メインスレッドから呼ぶ。AI に頼むのは 1 回だけで、失敗しても頼み直さない。
        /// 渡した返事より後の時刻の発言は、AI に見せない。
        /// </remarks>
        /// <param name="persona">会話をしているペルソナ。</param>
        /// <param name="plan">ペルソナの今日の計画。null なら、計画を変える必要が出たかは聞かない。</param>
        /// <param name="reply">判断する返事。<see cref="Conversationalist.ReplyAsync"/> が返した発言を渡す。</param>
        /// <param name="cancellationToken">取り消しの合図。</param>
        /// <exception cref="ArgumentException">ペルソナか返事がない。または、計画か返事が、このペルソナのものではない。</exception>
        /// <exception cref="LlmException">
        /// AI に判断してもらえない。または、答えが求めた形に合わないか、変える必要が出たのに理由が空白だけである。
        /// </exception>
        /// <exception cref="IOException">発言の保存先を使えない。または、保存されている発言を読めない。</exception>
        public async UniTask<ReplyJudgement> JudgeAsync(
            Persona persona, DailyPlan plan, ChatUtterance reply, CancellationToken cancellationToken)
        {
            RequireMainThread();
            RequireUsable(persona, plan, reply);
            cancellationToken.ThrowIfCancellationRequested();

            var recent = await history.ReadLatestAsync(persona.Id, HistoryLimit, cancellationToken);
            var seen = recent.Where(utterance => utterance.Time <= reply.Time).ToArray();
            var request = ReplyJudgePrompt.CreateRequest(persona, plan, clock(), seen);
            var format = ReplyJudgePrompt.AnswerFormatFor(plan != null);
            var answer = await languageModel.GenerateJsonAsync(request, format, cancellationToken);
            return ReplyJudgeAnswer.Read(answer, plan != null);
        }

        static void RequireMainThread()
        {
            if (PlayerLoopHelper.IsMainThread) return;

            throw new InvalidOperationException("判断は、メインスレッドから頼んでください。");
        }

        static void RequireUsable(Persona persona, DailyPlan plan, ChatUtterance reply)
        {
            if (persona == null) throw new ArgumentNullException(nameof(persona));
            if (reply == null) throw new ArgumentNullException(nameof(reply));
            if (plan != null && plan.PersonaId != persona.Id)
            {
                throw new ArgumentException("このペルソナの計画ではありません。", nameof(plan));
            }

            if (reply.PersonaId != persona.Id) throw new ArgumentException("このペルソナの発言ではありません。", nameof(reply));
        }
    }
}
