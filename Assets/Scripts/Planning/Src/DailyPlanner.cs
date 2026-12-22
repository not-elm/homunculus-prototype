using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using Cysharp.Threading.Tasks;
using Hmcs.Llm;
using Hmcs.Memory;

namespace Hmcs.Planning
{
    /// <summary>キャラクターの、今日の大まかな計画を返す。まだなければ、AI に頼んで作る。</summary>
    /// <remarks>
    /// 1 つの保存先には、1 つだけ作る。同じキャラクターの計画を二重に作らないための順番待ちは、このオブジェクトの中でだけ効く。
    /// </remarks>
    public sealed class DailyPlanner
    {
        readonly ILanguageModel languageModel;
        readonly IDailyPlanStore plans;

        /// <summary>ペルソナごとの順番待ち。メインスレッドからだけ触る。</summary>
        readonly Dictionary<Guid, SemaphoreSlim> turns = new Dictionary<Guid, SemaphoreSlim>();

        /// <summary>計画を頼む AI と、計画の保存先から作る。どちらも閉じない。</summary>
        /// <param name="languageModel">計画を頼む AI。</param>
        /// <param name="plans">計画の保存先。</param>
        public DailyPlanner(ILanguageModel languageModel, IDailyPlanStore plans)
        {
            this.languageModel = languageModel;
            this.plans = plans;
        }

        /// <summary>計画を新しく作って、保存できた。保存されていた計画を返したときと、作り直したときには起きない。</summary>
        public event Action<DailyPlan> PlanCreated;

        /// <summary>今日の計画を返す。保存されていなければ、今から次の午前 4 時までの計画を作り、保存してから返す。</summary>
        /// <remarks>
        /// メインスレッドから呼ぶ。同じペルソナの前の頼みが終わっていなければ、終わるのを待つ。
        /// 取り消しは、保存を始める前にだけ効く。
        /// </remarks>
        /// <param name="persona">計画を立てるペルソナ。</param>
        /// <param name="abilities">キャラクターにできること。1 つ以上を、1 つずつ文で書く。予定は、これだけで組み立てるように頼む。</param>
        /// <param name="now">今の時刻。PC の現地の時刻で渡す。</param>
        /// <param name="cancellationToken">取り消しの合図。</param>
        /// <exception cref="ArgumentException">引数が決まりに合わない。</exception>
        /// <exception cref="InvalidOperationException">メインスレッドの外から呼んだ。</exception>
        /// <exception cref="LlmException">AI に計画を作ってもらえない。計画は保存されない。</exception>
        /// <exception cref="IOException">計画の保存先を使えない。または、保存されている計画を読めない。</exception>
        public async UniTask<DailyPlan> GetOrCreateAsync(
            Persona persona,
            IReadOnlyList<string> abilities,
            DateTime now,
            CancellationToken cancellationToken)
        {
            RequireMainThread();
            RequirePersona(persona, nameof(persona));
            RequireAbilities(abilities, nameof(abilities));
            RequireLocalTime(now, nameof(now));

            var turn = TurnOf(persona.Id);
            await turn.WaitAsync(cancellationToken);
            try
            {
                return await FindOrCreateAsync(persona, abilities, now, cancellationToken);
            }
            finally
            {
                turn.Release();
            }
        }

        /// <summary>今日の計画の、今の時刻より後を作り直し、保存してから返す。今の時刻より前に始まった予定は、そのまま残す。</summary>
        /// <remarks>
        /// メインスレッドから呼ぶ。同じペルソナの前の頼みが終わっていなければ、終わるのを待つ。
        /// 取り消しは、保存を始める前にだけ効く。失敗したときと取り消したときは、保存されている計画は変わらない。
        /// </remarks>
        /// <param name="persona">計画を立てるペルソナ。</param>
        /// <param name="abilities">キャラクターにできること。1 つ以上を、1 つずつ文で書く。</param>
        /// <param name="reason">作り直す理由の文。null か空白だけなら、利用者に頼まれて考え直すものとして扱う。</param>
        /// <param name="now">今の時刻。PC の現地の時刻で渡す。秒以下は切り捨てる。</param>
        /// <param name="cancellationToken">取り消しの合図。</param>
        /// <returns>保存した計画。今日の計画が保存されていなければ、AI に頼まず、何も保存せずに、null を返す。</returns>
        /// <exception cref="ArgumentException">引数が決まりに合わない。</exception>
        /// <exception cref="InvalidOperationException">メインスレッドの外から呼んだ。</exception>
        /// <exception cref="LlmException">AI に計画を作り直してもらえない。頼み直さない。</exception>
        /// <exception cref="IOException">計画の保存先を使えない。または、保存されている計画を読めない。</exception>
        public async UniTask<DailyPlan> ReplanAsync(
            Persona persona,
            IReadOnlyList<string> abilities,
            string reason,
            DateTime now,
            CancellationToken cancellationToken)
        {
            RequireMainThread();
            RequirePersona(persona, nameof(persona));
            RequireAbilities(abilities, nameof(abilities));
            RequireLocalTime(now, nameof(now));

            var turn = TurnOf(persona.Id);
            await turn.WaitAsync(cancellationToken);
            try
            {
                return await RemakeAsync(persona, abilities, reason, ToWholeMinute(now), cancellationToken);
            }
            finally
            {
                turn.Release();
            }
        }

        /// <summary>保存されている今日の計画を返す。AI には頼まず、何も保存しない。</summary>
        /// <remarks>メインスレッドから呼ぶ。計画を作っている頼みの終わりは待たない。</remarks>
        /// <param name="persona">計画を探すペルソナ。</param>
        /// <param name="now">今の時刻。PC の現地の時刻で渡す。午前 4 時を、日の区切りとする。</param>
        /// <param name="cancellationToken">取り消しの合図。</param>
        /// <returns>今日の計画。保存されていなければ null。</returns>
        /// <exception cref="ArgumentException">引数が決まりに合わない。</exception>
        /// <exception cref="InvalidOperationException">メインスレッドの外から呼んだ。</exception>
        /// <exception cref="IOException">計画の保存先を使えない。または、保存されている計画を読めない。</exception>
        public async UniTask<DailyPlan> FindTodayAsync(Persona persona, DateTime now, CancellationToken cancellationToken)
        {
            RequireMainThread();
            RequirePersona(persona, nameof(persona));
            RequireLocalTime(now, nameof(now));

            var today = DailyPlan.DateAt(now);
            var latest = await plans.FindLatestAsync(persona.Id, today, cancellationToken);
            return latest?.Date == today ? latest : null;
        }

        static void RequireMainThread()
        {
            if (PlayerLoopHelper.IsMainThread) return;

            throw new InvalidOperationException("計画は、メインスレッドから頼んでください。");
        }

        static void RequirePersona(Persona persona, string paramName)
        {
            if (persona == null) throw new ArgumentNullException(paramName);
        }

        static void RequireAbilities(IReadOnlyList<string> abilities, string paramName)
        {
            if (abilities == null) throw new ArgumentNullException(paramName);
            if (abilities.Count == 0) throw new ArgumentException("できることが 1 つ以上要ります。", paramName);
            if (abilities.Any(string.IsNullOrWhiteSpace)) throw new ArgumentException("空の項目が混じっています。", paramName);
        }

        static void RequireLocalTime(DateTime time, string paramName)
        {
            if (time.Kind == DateTimeKind.Utc) throw new ArgumentException("現地の時刻で渡してください。", paramName);
        }

        SemaphoreSlim TurnOf(Guid personaId)
        {
            if (!turns.TryGetValue(personaId, out var turn)) turns[personaId] = turn = new SemaphoreSlim(1, 1);

            return turn;
        }

        async UniTask<DailyPlan> FindOrCreateAsync(
            Persona persona, IReadOnlyList<string> abilities, DateTime now, CancellationToken cancellationToken)
        {
            var today = DailyPlan.DateAt(now);
            var latest = await plans.FindLatestAsync(persona.Id, today, cancellationToken);
            if (latest?.Date == today) return latest;

            var plan = await CreateAsync(persona, abilities, ToWholeMinute(now), latest, cancellationToken);
            await plans.SaveAsync(plan, cancellationToken);
            PlanCreated?.Invoke(plan);
            return plan;
        }

        async UniTask<DailyPlan> CreateAsync(
            Persona persona,
            IReadOnlyList<string> abilities,
            DateTime start,
            DailyPlan previous,
            CancellationToken cancellationToken)
        {
            var request = DailyPlanPrompt.CreateRequest(persona, abilities, start, previous);
            var answer = await languageModel.GenerateJsonAsync(request, DailyPlanPrompt.AnswerFormat, cancellationToken);
            return DailyPlanAnswer.ToPlan(answer, persona.Id, start);
        }

        /// <summary>保存されている今日の計画の、始まりより後を作り直して、保存する。今日の計画がなければ null。</summary>
        /// <param name="persona">計画を立てるペルソナ。</param>
        /// <param name="abilities">キャラクターにできること。</param>
        /// <param name="reason">作り直す理由。null か空白だけなら、理由なしとして扱う。</param>
        /// <param name="start">作り直す範囲の始まり。分までにする。</param>
        /// <param name="cancellationToken">取り消しの合図。</param>
        async UniTask<DailyPlan> RemakeAsync(
            Persona persona,
            IReadOnlyList<string> abilities,
            string reason,
            DateTime start,
            CancellationToken cancellationToken)
        {
            var today = DailyPlan.DateAt(start);
            var current = await plans.FindLatestAsync(persona.Id, today, cancellationToken);
            if (current?.Date != today) return null;

            var request = ReplanPrompt.CreateRequest(persona, abilities, current, start, reason);
            var answer = await languageModel.GenerateJsonAsync(request, DailyPlanPrompt.AnswerFormat, cancellationToken);
            var kept = current.Entries.Where(entry => entry.Start < start);
            var remade = DailyPlanAnswer.ToEntries(answer, today, start);
            var plan = new DailyPlan(persona.Id, today, kept.Concat(remade).ToArray());
            await plans.SaveAsync(plan, cancellationToken);
            return plan;
        }

        static DateTime ToWholeMinute(DateTime time)
        {
            return time.AddTicks(-(time.Ticks % TimeSpan.TicksPerMinute));
        }
    }
}
