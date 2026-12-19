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
    /// <summary>1 人のキャラクターから見た、利用者との関係のまとめを作って持つ。</summary>
    /// <remarks>
    /// どのメンバーもメインスレッドから呼ぶ。会話の記憶に重要度と埋め込みが付くたびに、まとめを作り直して、保存先に残す。
    /// 作り直しに失敗したら、前のまとめを使い続け、頼み直さない。次に会話の記憶に付いたときか、次に起動したときに、また作る。
    /// 失敗しても、例外を投げない。開発用のログに、失敗の種類までを出す。
    /// </remarks>
    public sealed class RelationshipKeeper
    {
        const string LogPrefix = "[Memory]";

        /// <summary>関係をまとめるときの問い。</summary>
        const string Query = "利用者";

        /// <summary>関係をまとめるときに選ぶ、記憶の件数。</summary>
        const int MemoryCount = 50;

        readonly MemoryKeeper keeper;
        readonly IMemoryStore store;
        readonly ILanguageModel model;
        readonly IEmbeddingModel embedder;
        readonly MemoryRetriever retriever;
        readonly Func<DateTime> clock;
        readonly CancellationToken lifetime;

        /// <summary>問い「利用者」の埋め込み。まだ頼んでいないか、頼めなかったら null。</summary>
        IReadOnlyList<float> queryEmbedding;

        bool started;
        bool working;

        /// <summary>まとめを作るよう頼まれ、まだ作り始めていないか。</summary>
        bool makeRequested;

        /// <summary>記憶を足す部品、保存先、AI、選ぶ部品、時計から作る。どれも閉じない。</summary>
        /// <param name="keeper">記憶を足す部品。まとめるキャラクターと、会話の記憶に重要度と埋め込みが付いたことを知るのに使う。</param>
        /// <param name="store">記憶と関係のまとめの保存先。</param>
        /// <param name="model">まとめを頼む言語モデル。</param>
        /// <param name="embedder">問いの埋め込みを頼むモデル。<paramref name="retriever"/> と同じモデルにする。</param>
        /// <param name="retriever">まとめの材料にする記憶を選ぶ部品。</param>
        /// <param name="clock">PC の現地の時刻を返す。まとめを作った時刻に使う。</param>
        /// <param name="lifetime">取り消されたら、残りの仕事をやめる合図。</param>
        public RelationshipKeeper(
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

        /// <summary>手元のまとめ。まだ読んでいないか、まだ作っていなければ null。</summary>
        public RelationshipSummary Summary { get; private set; }

        /// <summary>まとめるキャラクター。</summary>
        public Persona Persona => keeper.Persona;

        /// <summary>
        /// 会話の記憶に重要度と埋め込みが付くのを待ち受け、保存先からまとめを読む。要れば、まとめを作る。待たずにすぐ返る。1 度だけ呼べる。
        /// </summary>
        /// <remarks>
        /// 記憶を足す部品の、埋め残しの片付けを始める前に呼ぶ。
        /// まとめがないか、まとめを作ったときより後に足した会話の記憶に重要度と埋め込みが付いていれば、作る。
        /// </remarks>
        /// <exception cref="InvalidOperationException">もう始めている。</exception>
        public void Start()
        {
            if (started) throw new InvalidOperationException("関係をまとめる部品は、もう始めています。");

            started = true;
            keeper.Filled += OnFilled;
            WorkAsync(startup: true).Forget();
        }

        /// <summary>頼まれた仕事が、すべて終わるまで待つ。</summary>
        internal async UniTask WaitUntilIdleAsync()
        {
            while (working) await UniTask.Yield();
        }

        void OnFilled(MemoryRecord memory)
        {
            if (memory.Source != MemorySource.Conversation) return;

            makeRequested = true;
            if (!working) WorkAsync(startup: false).Forget();
        }

        /// <summary>起動のときの読み込みと、頼まれたまとめを、1 つずつ順に行う。</summary>
        /// <param name="startup">起動のときの読み込みから始めるか。</param>
        async UniTaskVoid WorkAsync(bool startup)
        {
            working = true;
            try
            {
                if (startup) await LoadAsync();
                while (makeRequested && !lifetime.IsCancellationRequested)
                {
                    makeRequested = false;
                    await MakeAsync();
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

        /// <summary>保存先からまとめを読み、作り直すべきなら、作るように頼む。</summary>
        async UniTask LoadAsync()
        {
            var loaded = await Attempts.TryAsync(
                async () => Summary = await store.ReadRelationshipAsync(Persona.Id, lifetime), "関係のまとめを読めなかった", lifetime);
            if (!loaded) return;

            IReadOnlyList<MemoryRecord> candidates = null;
            var read = await Attempts.TryAsync(
                async () => candidates = await retriever.ReadCandidatesAsync(Persona.Id, lifetime), "記憶を読めなかった", lifetime);
            if (read && IsBehind(candidates)) makeRequested = true;
        }

        /// <summary>候補の会話の記憶に、今のまとめに入っていないものがあるかを調べる。</summary>
        /// <param name="candidates">選ぶ候補の記憶。</param>
        bool IsBehind(IReadOnlyList<MemoryRecord> candidates)
        {
            var latest = LatestConversationSeq(candidates);
            return latest > 0 && (Summary == null || latest > Summary.LastConversationSeq);
        }

        /// <summary>まとめを 1 回作る。どこかの段で失敗したら、そこでやめる。</summary>
        async UniTask MakeAsync()
        {
            if (!await TryPrepareQueryAsync()) return;

            MemorySelection selection = null;
            var selected = await Attempts.TryAsync(
                async () => selection = await retriever.SelectAsync(Persona.Id, new[] { queryEmbedding }, MemoryCount, lifetime),
                "関係のまとめの記憶を選べなかった", lifetime);
            if (!selected || selection.Memories.Count == 0) return;

            string text = null;
            var asked = await Attempts.TryAsync(
                async () => text = await AskAsync(selection.Memories), "利用者との関係をまとめられなかった", lifetime);
            if (!asked) return;

            await SaveAsync(new RelationshipSummary(Persona.Id, text, clock(), LatestConversationSeq(selection.Candidates)));
        }

        /// <summary>問い「利用者」の埋め込みを、まだ持っていなければ頼む。</summary>
        /// <returns>埋め込みを持っていれば true。</returns>
        async UniTask<bool> TryPrepareQueryAsync()
        {
            if (queryEmbedding != null) return true;

            return await Attempts.TryAsync(
                async () => queryEmbedding = (await embedder.EmbedAsync(new[] { Query }, lifetime)).Vectors[0],
                "関係のまとめの問いを、埋め込みにできなかった", lifetime);
        }

        async UniTask<string> AskAsync(IReadOnlyList<MemoryRecord> memories)
        {
            var answer = await model.GenerateJsonAsync(
                RelationshipPrompt.CreateRequest(Persona, memories), RelationshipPrompt.AnswerFormat, lifetime);
            return RelationshipPrompt.ReadSummary(answer);
        }

        /// <summary>まとめを保存し、保存できたら、手元のまとめにする。</summary>
        /// <param name="summary">保存するまとめ。</param>
        async UniTask SaveAsync(RelationshipSummary summary)
        {
            var saved = await Attempts.TryAsync(
                () => store.SaveRelationshipAsync(summary, lifetime), "関係のまとめを保存できなかった", lifetime);
            if (!saved) return;

            Summary = summary;
            Debug.Log($"{LogPrefix} 利用者との関係をまとめた。");
        }

        /// <summary>記憶のうち、会話の記憶のいちばん大きい番号を返す。なければ 0。</summary>
        /// <param name="memories">調べる記憶。</param>
        static long LatestConversationSeq(IEnumerable<MemoryRecord> memories)
        {
            return memories.Where(memory => memory.Source == MemorySource.Conversation).Select(memory => memory.Seq)
                .DefaultIfEmpty(0).Max();
        }
    }
}
