using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using Cysharp.Threading.Tasks;
using Hmcs.Actions;
using Hmcs.Llm;
using Hmcs.Memory;

namespace Hmcs.Planning
{
    /// <summary>1 日の計画の今の予定を、AI に頼んで、行動の並びに分ける。</summary>
    /// <remarks>分けた結果は覚えない。頼まれるたびに、そのときの時刻からの範囲を AI に頼む。</remarks>
    public sealed class PlanDecomposer
    {
        readonly ILanguageModel languageModel;

        /// <summary>分け方を頼む AI から作る。AI は閉じない。</summary>
        /// <param name="languageModel">分け方を頼む AI。</param>
        public PlanDecomposer(ILanguageModel languageModel)
        {
            this.languageModel = languageModel;
        }

        /// <summary>今の予定を、今の時刻から、次の予定が始まるまでの行動の並びに分ける。</summary>
        /// <remarks>
        /// メインスレッドから呼ぶ。同じ予定を重ねて頼まないことは、呼ぶ側が受け持つ。
        /// AI の答えのうち、使えない行動は取り除く。その分は、前の行動が長く続く。
        /// </remarks>
        /// <param name="persona">予定を持つペルソナ。</param>
        /// <param name="plan">ペルソナの、今の時刻を含む計画。</param>
        /// <param name="actions">使える行動。1 つ以上を、識別子が重ならないように渡す。行動は、この中からだけ選ぶように頼む。</param>
        /// <param name="now">今の時刻。PC の現地の時刻で渡す。</param>
        /// <param name="cancellationToken">取り消しの合図。</param>
        /// <exception cref="ArgumentException">引数が決まりに合わない。</exception>
        /// <exception cref="InvalidOperationException">メインスレッドの外から呼んだ。</exception>
        /// <exception cref="LlmException">AI に予定を分けてもらえない。</exception>
        public async UniTask<ActionSchedule> DecomposeAsync(
            Persona persona,
            DailyPlan plan,
            IReadOnlyList<ActionDefinition> actions,
            DateTime now,
            CancellationToken cancellationToken)
        {
            RequireMainThread();
            RequirePlanOf(persona, plan);
            var choices = RequireChoices(actions, nameof(actions));
            var range = RequireRange(plan, now, nameof(now));
            cancellationToken.ThrowIfCancellationRequested();

            var request = DecompositionPrompt.CreateRequest(persona, plan, range, choices);
            var answer = await languageModel.GenerateJsonAsync(request, DecompositionPrompt.AnswerFormat, cancellationToken);
            return DecompositionAnswer.ToSchedule(answer, plan.Date, range, choices);
        }

        static void RequireMainThread()
        {
            if (PlayerLoopHelper.IsMainThread) return;

            throw new InvalidOperationException("予定の分解は、メインスレッドから頼んでください。");
        }

        static void RequirePlanOf(Persona persona, DailyPlan plan)
        {
            if (persona == null) throw new ArgumentNullException(nameof(persona));
            if (plan == null) throw new ArgumentNullException(nameof(plan));
            if (plan.PersonaId != persona.Id) throw new ArgumentException("このペルソナの計画ではありません。", nameof(plan));
        }

        /// <summary>行動の一覧を確かめ、頼んでいる間に変わらないように写しを返す。</summary>
        /// <param name="actions">確かめる行動の一覧。</param>
        /// <param name="paramName">例外に入れる、引数の名前。</param>
        static ActionDefinition[] RequireChoices(IReadOnlyList<ActionDefinition> actions, string paramName)
        {
            if (actions == null) throw new ArgumentNullException(paramName);

            var choices = actions.ToArray();
            if (choices.Length == 0) throw new ArgumentException("行動が 1 つ以上要ります。", paramName);
            if (choices.Any(action => action == null)) throw new ArgumentException("欠けた行動が混じっています。", paramName);
            if (choices.Select(action => action.Id).Distinct(StringComparer.Ordinal).Count() != choices.Length)
            {
                throw new ArgumentException("同じ識別子の行動が混じっています。", paramName);
            }

            return choices;
        }

        static DecompositionRange RequireRange(DailyPlan plan, DateTime now, string paramName)
        {
            if (now.Kind == DateTimeKind.Utc) throw new ArgumentException("現地の時刻で渡してください。", paramName);

            return DecompositionRange.Find(plan, now)
                   ?? throw new ArgumentException("今の時刻が、計画の外にあります。", paramName);
        }
    }
}
