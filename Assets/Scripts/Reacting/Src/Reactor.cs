using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using Cysharp.Threading.Tasks;
using Hmcs.Llm;
using Hmcs.Memory;
using Hmcs.Remembering;
using UnityEngine;

namespace Hmcs.Reacting
{
    /// <summary>始めた行動と考えたことを受けて、反応するかを AI に判断してもらい、話しかけるか、今日の計画を作り直す。</summary>
    /// <remarks>
    /// どのメンバーもメインスレッドから呼ぶ。1 日を回している間だけ使い、回すのをやめたら、合図で止める。
    /// 行動の間に考えたことは、始めた行動と同じ間隔で判断する。内省で考えたことは、間隔によらずに判断する。
    /// AI に頼む前に、手元で分かることで断る。失敗しても、例外を投げず、頼み直さない。
    /// 開発用のログには、判断したこと、したことの種類、失敗の種類だけを出し、文は出さない。
    /// </remarks>
    public sealed class Reactor
    {
        const string LogPrefix = "[Reacting]";

        /// <summary>続けて届く観察をまとめるために、次が届かないのを待つ長さ。</summary>
        static readonly TimeSpan Quiet = TimeSpan.FromSeconds(15);

        /// <summary>判断のきっかけにする観察の、作ってからの長さの上限。</summary>
        static readonly TimeSpan TriggerAge = TimeSpan.FromMinutes(10);

        /// <summary>判断に入れる観察の、作ってからの長さの上限。</summary>
        static readonly TimeSpan JudgeableAge = TimeSpan.FromHours(1);

        /// <summary>行動と、行動の間の考えをきっかけにする判断の間隔。</summary>
        static readonly TimeSpan JudgementGap = TimeSpan.FromHours(1);

        /// <summary>反応から計画の作り直しを頼む間隔。</summary>
        static readonly TimeSpan ReplanGap = TimeSpan.FromHours(2);

        readonly MemoryKeeper keeper;
        readonly IObservationRecall recall;
        readonly IChatHistoryStore history;
        readonly ILanguageModel model;
        readonly IReactionStage stage;
        readonly Func<DateTime> clock;
        readonly Func<TimeSpan, CancellationToken, UniTask> delay;
        readonly CancellationToken lifetime;

        /// <summary>まだ判断していない観察。届いた順に並ぶ。</summary>
        readonly List<MemoryRecord> unjudged = new List<MemoryRecord>();

        bool started;
        bool working;

        /// <summary>まだ見ていない、判断のきっかけがあるか。</summary>
        bool triggered;

        /// <summary>まだ見ていない判断のきっかけに、内省の記憶があるか。</summary>
        bool triggeredByReflection;

        /// <summary>これまでに届いた、判断のきっかけの数。待っている間に、次が届いたかを見るのに使う。</summary>
        int arrivals;

        DateTime? lastJudged;
        DateTime? lastReplan;

        /// <summary>部品をつないで作る。どれも閉じない。</summary>
        /// <param name="keeper">きっかけになる記憶を知らせる、記憶を足す部品。判断するペルソナも、この部品のものにする。</param>
        /// <param name="recall">判断に使う記憶を選ぶ部品。</param>
        /// <param name="history">発言の保存先。</param>
        /// <param name="model">判断を頼む AI。</param>
        /// <param name="stage">キャラクターの今の様子と、反応としてできること。</param>
        /// <param name="clock">PC の現地の時刻を返す。</param>
        /// <param name="lifetime">取り消されたら、途中の判断もやめる合図。</param>
        public Reactor(
            MemoryKeeper keeper, IObservationRecall recall, IChatHistoryStore history, ILanguageModel model, IReactionStage stage,
            Func<DateTime> clock, CancellationToken lifetime)
            : this(keeper, recall, history, model, stage, clock, DelayAsync, lifetime)
        {
        }

        /// <summary>待ち方も決めて作る。</summary>
        /// <param name="keeper">きっかけになる記憶を知らせる、記憶を足す部品。</param>
        /// <param name="recall">判断に使う記憶を選ぶ部品。</param>
        /// <param name="history">発言の保存先。</param>
        /// <param name="model">判断を頼む AI。</param>
        /// <param name="stage">キャラクターの今の様子と、反応としてできること。</param>
        /// <param name="clock">PC の現地の時刻を返す。</param>
        /// <param name="delay">渡した長さだけ待つ処理。</param>
        /// <param name="lifetime">取り消されたら、途中の判断もやめる合図。</param>
        internal Reactor(
            MemoryKeeper keeper, IObservationRecall recall, IChatHistoryStore history, ILanguageModel model, IReactionStage stage,
            Func<DateTime> clock, Func<TimeSpan, CancellationToken, UniTask> delay, CancellationToken lifetime)
        {
            this.keeper = keeper ?? throw new ArgumentNullException(nameof(keeper));
            this.recall = recall ?? throw new ArgumentNullException(nameof(recall));
            this.history = history ?? throw new ArgumentNullException(nameof(history));
            this.model = model ?? throw new ArgumentNullException(nameof(model));
            this.stage = stage ?? throw new ArgumentNullException(nameof(stage));
            this.clock = clock ?? throw new ArgumentNullException(nameof(clock));
            this.delay = delay ?? throw new ArgumentNullException(nameof(delay));
            this.lifetime = lifetime;
        }

        /// <summary>記憶の知らせを受け始める。1 度だけ呼べる。</summary>
        /// <exception cref="InvalidOperationException">もう始めている。</exception>
        public void Start()
        {
            if (started) throw new InvalidOperationException("反応する部品は、もう始めています。");

            started = true;
            keeper.Filled += Take;
            lifetime.Register(() => keeper.Filled -= Take);
        }

        /// <summary>待っている判断と、始めた反応が、すべて終わるまで待つ。</summary>
        internal async UniTask WaitUntilIdleAsync()
        {
            while (working) await UniTask.Yield();
        }

        static UniTask DelayAsync(TimeSpan duration, CancellationToken cancellationToken)
        {
            return UniTask.Delay(duration, DelayType.Realtime, cancellationToken: cancellationToken);
        }

        /// <summary>行動の観察、行動の間の考え、内省の記憶を受け取り、新しいものなら、判断を始める。会話の観察は使わない。</summary>
        /// <param name="memory">重要度と埋め込みが付いた記憶。</param>
        void Take(MemoryRecord memory)
        {
            if (memory.Source == MemorySource.Conversation) return;

            DropOldObservations();
            unjudged.Add(memory);
            if (clock() - memory.Created > TriggerAge) return;

            arrivals++;
            triggered = true;
            triggeredByReflection |= memory.Source == MemorySource.Reflection;
            if (!working) WorkAsync().Forget();
        }

        void DropOldObservations()
        {
            var now = clock();
            unjudged.RemoveAll(memory => now - memory.Created > JudgeableAge);
        }

        /// <summary>きっかけがなくなるまで、続けて届くのを待っては、1 回ずつ判断して反応する。</summary>
        async UniTaskVoid WorkAsync()
        {
            working = true;
            try
            {
                while (triggered)
                {
                    await WaitForQuietAsync();
                    var byReflection = triggeredByReflection;
                    triggered = triggeredByReflection = false;
                    await ReactAsync(byReflection);
                }
            }
            catch (OperationCanceledException)
            {
                // NOTE: 1 日を回すのをやめた。途中の判断も反応も、そこでやめる。
            }
            finally
            {
                working = false;
            }
        }

        async UniTask WaitForQuietAsync()
        {
            int seen;
            do
            {
                seen = arrivals;
                await delay(Quiet, lifetime);
            }
            while (seen != arrivals);
        }

        /// <summary>判断し、答えのとおりに、話しかけることと、計画の作り直しを頼む。話しかけるのに、作り直しを待たない。</summary>
        /// <param name="byReflection">内省の記憶が、きっかけにあるか。</param>
        async UniTask ReactAsync(bool byReflection)
        {
            Reaction reaction = null;
            await TryAsync(async () => reaction = await JudgeAsync(byReflection), "反応を判断できなかった");
            if (reaction == null) return;

            await UniTask.WhenAll(SpeakAsync(reaction.Speech), ReplanAsync(reaction.ReplanReason));
        }

        /// <summary>手元で分かることで断ってから、AI に判断を頼む。</summary>
        /// <param name="byReflection">内省の記憶が、きっかけにあるか。</param>
        /// <returns>判断の答え。頼まなかったら null。</returns>
        async UniTask<Reaction> JudgeAsync(bool byReflection)
        {
            var plan = stage.Plan;
            if (plan == null || stage.IsSleeping) return null;
            if (!byReflection && IsWithin(lastJudged, JudgementGap)) return null;

            var utterances = await ReadUtterancesAsync(lifetime);
            var asked = QuestionsNow(utterances);
            if (asked == ReactionQuestions.None || (!byReflection && !asked.HasFlag(ReactionQuestions.Speech))) return null;

            var observations = TakeObservations();
            if (observations.Count == 0) return null;

            lastJudged = clock();
            var reaction = await AskAsync(plan, utterances, observations, asked);
            LogJudgement(observations.Count, asked, reaction);
            return reaction;
        }

        bool IsWithin(DateTime? last, TimeSpan gap)
        {
            return last is { } time && clock() - time < gap;
        }

        UniTask<IReadOnlyList<ChatUtterance>> ReadUtterancesAsync(CancellationToken cancellationToken)
        {
            return history.ReadLatestAsync(keeper.Persona.Id, ReactionPace.UtteranceCount, cancellationToken);
        }

        /// <summary>今できることだけを、聞くことにする。</summary>
        /// <param name="utterances">最近の発言。</param>
        ReactionQuestions QuestionsNow(IReadOnlyList<ChatUtterance> utterances)
        {
            var asked = ReactionQuestions.None;
            if (stage.CanSpeak && clock() >= ReactionPace.NextSpeechTime(utterances)) asked |= ReactionQuestions.Speech;
            if (stage.CanReplan && !IsWithin(lastReplan, ReplanGap)) asked |= ReactionQuestions.Replan;
            return asked;
        }

        /// <summary>まだ判断していない観察を、作った時刻の古い順に取り出す。取り出したものは、もう判断しない。</summary>
        IReadOnlyList<MemoryRecord> TakeObservations()
        {
            DropOldObservations();
            var observations = unjudged.OrderBy(memory => memory.Created).ThenBy(memory => memory.Seq).ToArray();
            unjudged.Clear();
            return observations;
        }

        async UniTask<Reaction> AskAsync(
            DailyPlan plan, IReadOnlyList<ChatUtterance> utterances, IReadOnlyList<MemoryRecord> observations, ReactionQuestions asked)
        {
            var persona = keeper.Persona;
            var memories = await recall.RecallAsync(persona, observations, lifetime);
            var material = new ReactionMaterial(persona, clock(), stage.CurrentAction, plan, utterances, observations, memories);
            var answer = await model.GenerateJsonAsync(
                ReactionPrompt.CreateRequest(material, asked), ReactionPrompt.AnswerFormatFor(asked), lifetime);
            return ReactionAnswer.Read(answer, asked);
        }

        static void LogJudgement(int observationCount, ReactionQuestions asked, Reaction reaction)
        {
            var speech = Describe(asked.HasFlag(ReactionQuestions.Speech), reaction.Speech != null);
            var replan = Describe(asked.HasFlag(ReactionQuestions.Replan), reaction.ReplanReason != null);
            Debug.Log($"{LogPrefix} 反応を判断した（観察: {observationCount} 件、話しかける: {speech}、計画を変える: {replan}）。");
        }

        static string Describe(bool asked, bool chosen)
        {
            return !asked ? "聞いていない" : chosen ? "する" : "しない";
        }

        async UniTask SpeakAsync(string speech)
        {
            if (speech == null) return;

            var spoken = false;
            var tried = await TryAsync(
                async () => spoken = await stage.SpeakAsync(speech, CanStillSpeakAsync, lifetime), "話しかけられなかった");
            if (tried) Debug.Log($"{LogPrefix} {(spoken ? "話しかけた" : "もう話しかけられなくなっていたので、話しかけなかった")}。");
        }

        /// <summary>話しかける番が来たときに、まだ話しかけてよいかを確かめる。待っている間に、利用者と話したかもしれないので、発言も読み直す。</summary>
        /// <param name="cancellationToken">取り消しの合図。</param>
        async UniTask<bool> CanStillSpeakAsync(CancellationToken cancellationToken)
        {
            var utterances = await ReadUtterancesAsync(cancellationToken);
            return stage.Plan != null && !stage.IsSleeping && QuestionsNow(utterances).HasFlag(ReactionQuestions.Speech);
        }

        async UniTask ReplanAsync(string reason)
        {
            if (reason == null) return;
            if (!stage.CanReplan)
            {
                Debug.Log($"{LogPrefix} もう計画を変えられなくなっていたので、作り直しを頼まなかった。");
                return;
            }

            lastReplan = clock();
            await TryAsync(() => stage.ReplanAsync(reason, lifetime), "計画の作り直しを頼めなかった");
        }

        /// <summary>1 つの段を行う。失敗したら、開発用のログに種類だけを出して、false を返す。</summary>
        /// <remarks>1 日を回すのをやめたための取り消しは、そのまま外へ投げる。</remarks>
        /// <param name="step">行う段。</param>
        /// <param name="failure">失敗したときに、ログに出す文。</param>
        async UniTask<bool> TryAsync(Func<UniTask> step, string failure)
        {
            try
            {
                await step();
                return true;
            }
            catch (OperationCanceledException) when (lifetime.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception error)
            {
                // NOTE: 例外の文には、話しかける文か、理由か、AI の答えが入りうるので、種類だけを出す。
                Debug.LogWarning($"{LogPrefix} {failure}（{KindOf(error)}）。");
                return false;
            }
        }

        static string KindOf(Exception error)
        {
            return error is LlmException llm ? $"{nameof(LlmException)}: {llm.Kind}" : error.GetType().Name;
        }
    }
}
