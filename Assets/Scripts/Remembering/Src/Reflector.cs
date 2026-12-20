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
    /// 1 人のキャラクターの内省を行う。まだ内省に数えていない観察の重要度の合計が、しきい値に届いたら、
    /// 最近の記憶から問いを作り、問いごとに取り出した記憶から考えを書いて、根拠と一緒に記憶の流れに残す。
    /// </summary>
    /// <remarks>
    /// どのメンバーもメインスレッドから呼ぶ。内省は裏で 1 つずつ行い、返事と行動を待たせない。
    /// どの段に失敗しても、例外を投げず、頼み直さない。開発用のログに、失敗の種類までを出す。
    /// 内省の記憶を 1 件も残せなかったときは、数え直さないので、次に観察に重要度と埋め込みが付いたときか、次に起動したときに、もう一度内省する。
    /// </remarks>
    public sealed class Reflector
    {
        const string LogPrefix = "[Memory]";

        /// <summary>内省を始める、まだ内省に数えていない観察の重要度の合計。</summary>
        const int Threshold = 40;

        /// <summary>問いの材料にする、新しいほうからの記憶の件数。</summary>
        const int LatestCount = 100;

        /// <summary>問いごとに選ぶ、記憶の件数。</summary>
        const int MemoriesPerQuestion = 15;

        readonly MemoryKeeper keeper;
        readonly IMemoryStore store;
        readonly ILanguageModel model;
        readonly IEmbeddingModel embedder;
        readonly MemoryRetriever retriever;
        readonly Func<DateTime> clock;
        readonly CancellationToken lifetime;

        bool started;
        bool working;

        /// <summary>合計を見るよう頼まれ、まだ見始めていないか。</summary>
        bool checkRequested;

        /// <summary>記憶を足す部品、保存先、AI、選ぶ部品、時計から作る。どれも閉じない。</summary>
        /// <param name="keeper">
        /// 記憶を足す部品。内省するキャラクターと、観察に重要度と埋め込みが付いたことを知り、残した内省を埋めてもらうのに使う。
        /// </param>
        /// <param name="store">記憶の保存先。</param>
        /// <param name="model">問いと考えを頼む言語モデル。</param>
        /// <param name="embedder">問いの埋め込みを頼むモデル。<paramref name="retriever"/> と同じモデルにする。</param>
        /// <param name="retriever">考えの材料にする記憶を選ぶ部品。</param>
        /// <param name="clock">PC の現地の時刻を返す。内省の記憶を作った時刻に使う。</param>
        /// <param name="lifetime">取り消されたら、残りの仕事をやめる合図。</param>
        public Reflector(
            MemoryKeeper keeper, IMemoryStore store, ILanguageModel model, IEmbeddingModel embedder, MemoryRetriever retriever,
            Func<DateTime> clock, CancellationToken lifetime)
        {
            this.keeper = keeper ?? throw new ArgumentNullException(nameof(keeper));
            this.store = store ?? throw new ArgumentNullException(nameof(store));
            this.model = model ?? throw new ArgumentNullException(nameof(model));
            this.embedder = embedder ?? throw new ArgumentNullException(nameof(embedder));
            this.retriever = retriever ?? throw new ArgumentNullException(nameof(retriever));
            this.clock = clock ?? throw new ArgumentNullException(nameof(clock));
            this.lifetime = lifetime;
        }

        /// <summary>内省するキャラクター。</summary>
        public Persona Persona => keeper.Persona;

        /// <summary>
        /// 観察に重要度と埋め込みが付くのを待ち受け、合計を 1 回見る。要れば内省する。待たずにすぐ返る。1 度だけ呼べる。
        /// </summary>
        /// <remarks>記憶を足す部品の、埋め残しの片付けを始める前に呼ぶ。</remarks>
        /// <exception cref="InvalidOperationException">もう始めている。</exception>
        public void Start()
        {
            if (started) throw new InvalidOperationException("内省する部品は、もう始めています。");

            started = true;
            keeper.Filled += OnFilled;
            RequestCheck();
        }

        /// <summary>頼まれた仕事が、すべて終わるまで待つ。</summary>
        internal async UniTask WaitUntilIdleAsync()
        {
            while (working) await UniTask.Yield();
        }

        void OnFilled(MemoryRecord memory)
        {
            if (memory.Kind != MemoryKind.Observation) return;

            RequestCheck();
        }

        /// <summary>合計を見るよう頼む。仕事をしていなければ、始める。</summary>
        void RequestCheck()
        {
            checkRequested = true;
            if (!working) WorkAsync().Forget();
        }

        /// <summary>頼まれた、合計を見ることと内省を、1 つずつ順に行う。</summary>
        async UniTaskVoid WorkAsync()
        {
            working = true;
            try
            {
                while (checkRequested && !lifetime.IsCancellationRequested)
                {
                    checkRequested = false;
                    await CheckAsync();
                }
            }
            catch (OperationCanceledException)
            {
            }
            finally
            {
                working = false;
            }
        }

        /// <summary>まだ内省に数えていない観察の重要度の合計を読み、しきい値に届いていれば、1 回内省する。</summary>
        async UniTask CheckAsync()
        {
            UnreflectedImportance unreflected = null;
            var read = await Attempts.TryAsync(
                async () => unreflected = await store.ReadUnreflectedAsync(Persona.Id, lifetime), "内省の合計を読めなかった", lifetime);
            if (!read || unreflected.Sum < Threshold) return;

            Debug.Log($"{LogPrefix} 内省を始めた（観察の重要度の合計 {unreflected.Sum}）。");
            await ReflectAsync(unreflected.LastSeq);
        }

        /// <summary>問いを作り、問いごとに記憶を選び、考えを 1 つずつ書いて残す。</summary>
        /// <param name="countedUpTo">この内省で数えた観察の、いちばん大きい番号。</param>
        async UniTask ReflectAsync(long countedUpTo)
        {
            var questions = await TryMakeQuestionsAsync();
            if (questions == null) return;

            var memoriesEach = await TrySelectEachAsync(questions);
            if (memoriesEach == null) return;

            var kept = 0;
            for (var i = 0; i < questions.Count; i++)
            {
                if (await TryKeepInsightAsync(questions[i], memoriesEach[i], countedUpTo)) kept++;
            }

            Debug.Log($"{LogPrefix} 内省した（問い {questions.Count} 個、残した考え {kept} 件）。");
        }

        /// <summary>新しいほうから記憶を読み、問いを頼む。</summary>
        /// <returns>使える問い。どちらかに失敗したら null。</returns>
        async UniTask<IReadOnlyList<string>> TryMakeQuestionsAsync()
        {
            IReadOnlyList<MemoryRecord> latest = null;
            var read = await Attempts.TryAsync(
                async () => latest = await store.ReadLatestAsync(Persona.Id, LatestCount, lifetime), "内省の材料の記憶を読めなかった",
                lifetime);
            if (!read) return null;

            IReadOnlyList<string> questions = null;
            var asked = await Attempts.TryAsync(
                async () => questions = await AskQuestionsAsync(latest), "内省の問いを作れなかった", lifetime);
            return asked ? questions : null;
        }

        /// <summary>問いを頼み、答えから使える問いを読む。</summary>
        /// <param name="latest">材料にする記憶。作った時刻の古い順。</param>
        async UniTask<IReadOnlyList<string>> AskQuestionsAsync(IReadOnlyList<MemoryRecord> latest)
        {
            var answer = await model.GenerateJsonAsync(
                ReflectionQuestionPrompt.CreateRequest(Persona, latest), ReflectionQuestionPrompt.AnswerFormat, lifetime);
            return ReflectionQuestionPrompt.ReadQuestions(answer);
        }

        /// <summary>すべての問いを 1 回で埋め込みにし、問いごとに記憶を選ぶ。</summary>
        /// <param name="questions">問い。</param>
        /// <returns>問いと同じ順に、問いごとに選んだ記憶。どちらかに失敗したら null。</returns>
        async UniTask<IReadOnlyList<IReadOnlyList<MemoryRecord>>> TrySelectEachAsync(IReadOnlyList<string> questions)
        {
            IReadOnlyList<float[]> vectors = null;
            var embedded = await Attempts.TryAsync(
                async () => vectors = await EmbedAsync(questions), "内省の問いを、埋め込みにできなかった", lifetime);
            if (!embedded) return null;

            IReadOnlyList<IReadOnlyList<MemoryRecord>> each = null;
            var selected = await Attempts.TryAsync(
                async () => each = await retriever.SelectEachAsync(Persona.Id, vectors, MemoriesPerQuestion, lifetime),
                "内省の記憶を選べなかった", lifetime);
            return selected ? each : null;
        }

        /// <summary>すべての問いを、1 回の頼みで埋め込みにする。</summary>
        /// <param name="questions">問い。</param>
        /// <returns>問いと同じ順の埋め込み。</returns>
        /// <exception cref="LlmException">埋め込みの頼みに失敗したか、埋め込みの数が問いの数と違う。</exception>
        async UniTask<IReadOnlyList<float[]>> EmbedAsync(IReadOnlyList<string> questions)
        {
            var result = await embedder.EmbedAsync(questions, lifetime);
            return result.Vectors.Count == questions.Count
                ? result.Vectors
                : throw new LlmException(LlmFailureKind.UnusableAnswer, "問いの数と、埋め込みの数が違います。", usage: result.Usage);
        }

        /// <summary>1 つの問いの考えを頼み、根拠が残れば、内省の記憶として残す。</summary>
        /// <param name="question">問い。</param>
        /// <param name="memories">問いで選んだ記憶。作った時刻の古い順。</param>
        /// <param name="countedUpTo">この内省で数えた観察の、いちばん大きい番号。</param>
        /// <returns>内省の記憶を残せたら true。</returns>
        async UniTask<bool> TryKeepInsightAsync(string question, IReadOnlyList<MemoryRecord> memories, long countedUpTo)
        {
            if (memories.Count == 0) return false;

            (string Text, IReadOnlyList<int> Evidence) insight = default;
            var asked = await Attempts.TryAsync(
                async () => insight = await AskInsightAsync(question, memories), "内省の考えを書けなかった", lifetime);
            if (!asked) return false;

            if (insight.Evidence.Count == 0)
            {
                Debug.Log($"{LogPrefix} 根拠のない考えを残さなかった。");
                return false;
            }

            var evidence = insight.Evidence.Select(number => memories[number - 1].Seq).ToArray();
            return await TrySaveAsync(insight.Text, evidence, countedUpTo);
        }

        /// <summary>考えを頼み、答えから考えの文と根拠の番号を読む。</summary>
        /// <param name="question">問い。</param>
        /// <param name="memories">材料にする記憶。作った時刻の古い順。</param>
        async UniTask<(string Text, IReadOnlyList<int> Evidence)> AskInsightAsync(string question, IReadOnlyList<MemoryRecord> memories)
        {
            var answer = await model.GenerateJsonAsync(
                ReflectionInsightPrompt.CreateRequest(Persona, question, memories), ReflectionInsightPrompt.AnswerFormat, lifetime);
            return ReflectionInsightPrompt.ReadInsight(answer, memories.Count);
        }

        /// <summary>考えを、今の時刻の内省の記憶として、根拠と一緒に残し、重要度と埋め込みを付けてもらう。</summary>
        /// <param name="text">考えの文。</param>
        /// <param name="evidence">根拠の記憶の番号。</param>
        /// <param name="countedUpTo">この内省で数えた観察の、いちばん大きい番号。</param>
        /// <returns>残せたら true。</returns>
        async UniTask<bool> TrySaveAsync(string text, IReadOnlyList<long> evidence, long countedUpTo)
        {
            var saved = await Attempts.TryAsync(
                async () => await store.AddReflectionAsync(
                    new MemoryRecord(Persona.Id, MemoryKind.Reflection, MemorySource.Reflection, text, clock()), evidence, countedUpTo,
                    lifetime),
                "内省を保存できなかった", lifetime);
            if (saved) keeper.FillPending();
            return saved;
        }
    }
}
