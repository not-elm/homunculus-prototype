using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using Cysharp.Threading.Tasks;
using Hmcs.Llm;
using Hmcs.Memory;
using UnityEngine;

namespace Hmcs.Remembering
{
    /// <summary>
    /// 新しい日の計画を作る前に、1 人のキャラクターの「現在の目標」を見直す。前回の見直しより後に足された内省と、今の目標で選んだ記憶を
    /// AI に渡し、そのままにするか書き換えるかを選ばせて、根拠と一緒に残す。
    /// </summary>
    /// <remarks>
    /// どのメンバーもメインスレッドから呼ぶ。どの段に失敗しても、例外を投げず、頼み直さず、記録を残さない。開発用のログに、失敗の種類までを出す。
    /// 目標の文、記憶の文、AI への頼みと答えの文は、ログに出さない。
    /// </remarks>
    public sealed class GoalReviser : IGoalReviser
    {
        const string LogPrefix = "[Memory]";
        const string Failure = "目標を書き換えられなかった";

        /// <summary>材料にする、前回より後の内省の記憶の件数の上限。</summary>
        const int ReflectionCount = 30;

        /// <summary>今の目標で選ぶ、記憶の件数。</summary>
        const int SelectionCount = 15;

        readonly MemoryKeeper keeper;
        readonly IMemoryStore store;
        readonly IGoalRevisionStore revisions;
        readonly ILanguageModel model;
        readonly IEmbeddingModel embedder;
        readonly MemoryRetriever retriever;
        readonly Func<DateTime> clock;

        /// <summary>記憶を足す部品、保存先、AI、選ぶ部品、時計から作る。どれも閉じない。</summary>
        /// <param name="keeper">記憶を足す部品。書き換えた目標のペルソナを渡す。</param>
        /// <param name="store">記憶の保存先。</param>
        /// <param name="revisions">書き換えの記録の保存先。</param>
        /// <param name="model">書き換えを頼む言語モデル。</param>
        /// <param name="embedder">今の目標の埋め込みを頼むモデル。<paramref name="retriever"/> と同じモデルにする。</param>
        /// <param name="retriever">今の目標で記憶を選ぶ部品。</param>
        /// <param name="clock">PC の現地の時刻を返す。書き換えの記録の時刻に使う。</param>
        public GoalReviser(
            MemoryKeeper keeper, IMemoryStore store, IGoalRevisionStore revisions, ILanguageModel model, IEmbeddingModel embedder,
            MemoryRetriever retriever, Func<DateTime> clock)
        {
            this.keeper = keeper ?? throw new ArgumentNullException(nameof(keeper));
            this.store = store ?? throw new ArgumentNullException(nameof(store));
            this.revisions = revisions ?? throw new ArgumentNullException(nameof(revisions));
            this.model = model ?? throw new ArgumentNullException(nameof(model));
            this.embedder = embedder ?? throw new ArgumentNullException(nameof(embedder));
            this.retriever = retriever ?? throw new ArgumentNullException(nameof(retriever));
            this.clock = clock ?? throw new ArgumentNullException(nameof(clock));
        }

        /// <summary>目標を書き換えて、保存できた。書き換えの記録と、新しい目標のペルソナを渡す。そのままにしたときは起きない。</summary>
        public event Action<GoalRevision, Persona> Revised;

        /// <inheritdoc />
        /// <exception cref="ArgumentException">ペルソナの ID が、記憶を足す部品のペルソナと違う。</exception>
        public async UniTask<Persona> ReviseAsync(Persona persona, DateTime planDate, CancellationToken cancellationToken)
        {
            RequireArguments(persona, planDate);

            var range = await TryReadNewRangeAsync(persona.Id, planDate, cancellationToken);
            if (range == null) return persona;

            var memories = await TryGatherAsync(persona, range.Value.After, range.Value.UpTo, cancellationToken);
            if (memories == null) return persona;
            if (memories.Count == 0)
            {
                LogNothingNew();
                return persona;
            }

            return await TryDecideAsync(persona, planDate, range.Value.UpTo, memories, cancellationToken);
        }

        void RequireArguments(Persona persona, DateTime planDate)
        {
            if (persona == null) throw new ArgumentNullException(nameof(persona));
            if (persona.Id != keeper.Persona.Id)
            {
                throw new ArgumentException("記憶を足す部品と、同じ ID のペルソナを渡してください。", nameof(persona));
            }

            if (planDate.TimeOfDay != TimeSpan.Zero) throw new ArgumentException("時刻のない日付で渡してください。", nameof(planDate));
        }

        /// <summary>前回の記録と、記憶のいちばん大きい番号を読み、前回より後に足された記憶の番号の範囲を返す。</summary>
        /// <param name="personaId">キャラクターの ID。</param>
        /// <param name="planDate">これから作る計画の日付。</param>
        /// <param name="cancellationToken">取り消しの合図。</param>
        /// <returns>
        /// 前回より後の番号の範囲。下の端は含まず、上の端は含む。計画の日付の記録がもうあるときと、新しい記憶がないときと、読めなかったときは null。
        /// </returns>
        async UniTask<(long After, long UpTo)?> TryReadNewRangeAsync(
            Guid personaId, DateTime planDate, CancellationToken cancellationToken)
        {
            GoalRevision latest = null;
            long lastSeq = 0;
            var read = await Attempts.TryAsync(
                async () =>
                {
                    latest = await revisions.ReadLatestAsync(personaId, cancellationToken);
                    lastSeq = await store.ReadLastSeqAsync(personaId, cancellationToken);
                },
                Failure, cancellationToken);
            if (!read || latest?.PlanDate == planDate) return null;

            var after = latest?.MemorySeq ?? 0;
            if (lastSeq > after) return (after, lastSeq);

            LogNothingNew();
            return null;
        }

        static void LogNothingNew()
        {
            Debug.Log($"{LogPrefix} 新しい記憶がないので、目標を書き換えなかった。");
        }

        /// <summary>範囲の中の内省と、今の目標で選んだ記憶を、重なりを除いて、作った時刻の古い順に合わせる。</summary>
        /// <param name="persona">目標を見直すペルソナ。</param>
        /// <param name="after">範囲の下の端。この番号は含まない。</param>
        /// <param name="upTo">範囲の上の端。この番号は含む。</param>
        /// <param name="cancellationToken">取り消しの合図。</param>
        /// <returns>材料の記憶。どれかの段に失敗したら null。</returns>
        async UniTask<IReadOnlyList<MemoryRecord>> TryGatherAsync(
            Persona persona, long after, long upTo, CancellationToken cancellationToken)
        {
            IReadOnlyList<MemoryRecord> reflections = null;
            var read = await Attempts.TryAsync(
                async () => reflections = await store.ReadReflectionsAsync(persona.Id, after, upTo, ReflectionCount, cancellationToken),
                Failure, cancellationToken);
            if (!read) return null;

            var selected = await TrySelectByGoalAsync(persona, cancellationToken);
            return selected == null ? null : Merge(reflections, selected);
        }

        /// <summary>今の目標を埋め込みにして、記憶を選ぶ。目標が空か空白だけなら、何も頼まずに、空を返す。</summary>
        /// <param name="persona">目標を見直すペルソナ。</param>
        /// <param name="cancellationToken">取り消しの合図。</param>
        /// <returns>選んだ記憶。作った時刻の古い順。どちらかに失敗したら null。</returns>
        async UniTask<IReadOnlyList<MemoryRecord>> TrySelectByGoalAsync(Persona persona, CancellationToken cancellationToken)
        {
            if (string.IsNullOrWhiteSpace(persona.CurrentGoal)) return Array.Empty<MemoryRecord>();

            IReadOnlyList<MemoryRecord> selected = null;
            var done = await Attempts.TryAsync(
                async () => selected = await SelectByGoalAsync(persona, cancellationToken), Failure, cancellationToken);
            return done ? selected : null;
        }

        /// <summary>今の目標を 1 回の頼みで埋め込みにし、その埋め込みで記憶を選ぶ。</summary>
        /// <param name="persona">目標を見直すペルソナ。</param>
        /// <param name="cancellationToken">取り消しの合図。</param>
        /// <exception cref="LlmException">埋め込みの頼みに失敗したか、埋め込みの数が 1 ではない。</exception>
        async UniTask<IReadOnlyList<MemoryRecord>> SelectByGoalAsync(Persona persona, CancellationToken cancellationToken)
        {
            var result = await embedder.EmbedAsync(new[] { persona.CurrentGoal }, cancellationToken);
            if (result.Vectors.Count != 1)
            {
                throw new LlmException(LlmFailureKind.UnusableAnswer, "目標の埋め込みの数が、1 ではありません。", usage: result.Usage);
            }

            var selection = await retriever.SelectAsync(persona.Id, new[] { result.Vectors[0] }, SelectionCount, cancellationToken);
            return selection.Memories;
        }

        static IReadOnlyList<MemoryRecord> Merge(IReadOnlyList<MemoryRecord> reflections, IReadOnlyList<MemoryRecord> selected)
        {
            return reflections
                .Concat(selected)
                .GroupBy(memory => memory.Seq)
                .Select(group => group.First())
                .OrderBy(memory => memory.Created)
                .ThenBy(memory => memory.Seq)
                .ToArray();
        }

        /// <summary>そのままにするか書き換えるかを頼み、答えのとおりに記録を残す。</summary>
        /// <param name="persona">目標を見直すペルソナ。</param>
        /// <param name="planDate">これから作る計画の日付。</param>
        /// <param name="memorySeq">材料を読んだときの、記憶のいちばん大きい番号。</param>
        /// <param name="memories">材料の記憶。作った時刻の古い順。</param>
        /// <param name="cancellationToken">取り消しの合図。</param>
        /// <returns>書き換えて残せたら、新しい目標のペルソナ。ほかのときは、渡したペルソナ。</returns>
        async UniTask<Persona> TryDecideAsync(
            Persona persona, DateTime planDate, long memorySeq, IReadOnlyList<MemoryRecord> memories,
            CancellationToken cancellationToken)
        {
            (string Goal, IReadOnlyList<int> Evidence)? answer = null;
            var asked = await Attempts.TryAsync(
                async () => answer = await AskAsync(persona, planDate, memories, cancellationToken), Failure, cancellationToken);
            if (!asked) return persona;

            var revision = new GoalRevision(
                persona.Id, planDate, clock(), persona.CurrentGoal, answer?.Goal ?? persona.CurrentGoal, memorySeq);
            var evidence = answer?.Evidence.Select(number => memories[number - 1].Seq).ToArray() ?? Array.Empty<long>();
            return answer == null
                ? await TryKeepAsync(persona, revision, cancellationToken)
                : await TryChangeAsync(persona, revision, evidence, cancellationToken);
        }

        /// <summary>書き換えを頼み、答えを読む。</summary>
        /// <param name="persona">目標を見直すペルソナ。</param>
        /// <param name="planDate">これから作る計画の日付。</param>
        /// <param name="memories">材料の記憶。作った時刻の古い順。</param>
        /// <param name="cancellationToken">取り消しの合図。</param>
        /// <returns>書き換えるなら、新しい目標と根拠の番号。そのままにするなら null。</returns>
        async UniTask<(string Goal, IReadOnlyList<int> Evidence)?> AskAsync(
            Persona persona, DateTime planDate, IReadOnlyList<MemoryRecord> memories, CancellationToken cancellationToken)
        {
            var answer = await model.GenerateJsonAsync(
                GoalRevisionPrompt.CreateRequest(persona, planDate, memories), GoalRevisionPrompt.AnswerFormat, cancellationToken);
            return GoalRevisionPrompt.ReadAnswer(answer, persona.CurrentGoal, memories.Count);
        }

        /// <summary>そのままにした記録を、根拠なしで残す。</summary>
        /// <param name="persona">目標を見直したペルソナ。</param>
        /// <param name="revision">前とあとの目標が同じ、残す記録。</param>
        /// <param name="cancellationToken">取り消しの合図。</param>
        /// <returns>渡したペルソナ。</returns>
        async UniTask<Persona> TryKeepAsync(Persona persona, GoalRevision revision, CancellationToken cancellationToken)
        {
            var saved = await Attempts.TryAsync(
                async () => await revisions.SaveAsync(revision, Array.Empty<long>(), cancellationToken), Failure, cancellationToken);
            if (saved) Debug.Log($"{LogPrefix} 目標はそのままにした。");

            return persona;
        }

        /// <summary>書き換えた記録を、根拠とペルソナの目標と一緒に残し、新しい目標のペルソナを、記憶を足す部品と、知らせの受け手に渡す。</summary>
        /// <param name="persona">目標を見直したペルソナ。</param>
        /// <param name="revision">前とあとの目標が違う、残す記録。</param>
        /// <param name="evidence">根拠の記憶の番号。</param>
        /// <param name="cancellationToken">取り消しの合図。</param>
        /// <returns>残せたら、新しい目標のペルソナ。残せなかったら、渡したペルソナ。</returns>
        async UniTask<Persona> TryChangeAsync(
            Persona persona, GoalRevision revision, IReadOnlyList<long> evidence, CancellationToken cancellationToken)
        {
            var revised = WithGoal(persona, revision.Goal);
            GoalRevision saved = null;
            var done = await Attempts.TryAsync(
                async () => saved = await revisions.SaveAsync(revision, evidence, cancellationToken), Failure, cancellationToken);
            if (!done) return persona;

            keeper.UsePersona(revised);
            Debug.Log($"{LogPrefix} 目標を書き換えた（根拠 {evidence.Count} 件）。");
            Revised?.Invoke(saved, revised);
            return revised;
        }

        /// <summary>「現在の目標」だけを変え、ほかの項目を写したペルソナを作る。</summary>
        /// <param name="persona">写すペルソナ。</param>
        /// <param name="goal">新しい目標。</param>
        static Persona WithGoal(Persona persona, string goal)
        {
            return new Persona(
                persona.Id, persona.Name, persona.Age, persona.Gender, persona.FirstPerson, persona.InnateTraits,
                persona.CurrentTraits, persona.Lifestyle, goal);
        }
    }
}
