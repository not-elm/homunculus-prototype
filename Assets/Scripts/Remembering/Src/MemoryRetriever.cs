using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using Cysharp.Threading.Tasks;

namespace Hmcs.Remembering
{
    /// <summary>問いの埋め込みで、キャラクターの記憶を、新しさ、重要度、近さの 3 つの点の合計の高い順に選ぶ。</summary>
    /// <remarks>
    /// 選ぶ候補は、重要度が付き、決めたモデルで作った埋め込みが付いた記憶である。
    /// 3 つの点は、候補の中で 0〜1 にのばしてから、同じ重みで足す。選んだ記憶は、最後に使った時刻を、選んだときの時刻にする。
    /// どのメンバーもメインスレッドから呼ぶ。
    /// </remarks>
    public sealed class MemoryRetriever
    {
        /// <summary>新しさが、1 時間ごとに何倍になるか。</summary>
        const double RecencyDecayPerHour = 0.995;

        /// <summary>候補のすべてが同じ値のときに、のばした値として使う値。</summary>
        const double FlatScore = 0.5;

        readonly IMemoryStore store;
        readonly string embeddingModelName;
        readonly Func<DateTime> clock;

        /// <summary>保存先、埋め込みのモデルの名前、時計から作る。保存先は閉じない。</summary>
        /// <param name="store">記憶の保存先。</param>
        /// <param name="embeddingModelName">問いの埋め込みを作るモデルの名前。このモデルで作った埋め込みの記憶だけを選ぶ。</param>
        /// <param name="clock">PC の現地の時刻を返す。選ぶたびに 1 回呼ぶ。</param>
        public MemoryRetriever(IMemoryStore store, string embeddingModelName, Func<DateTime> clock)
        {
            this.store = store ?? throw new ArgumentNullException(nameof(store));
            this.embeddingModelName = string.IsNullOrWhiteSpace(embeddingModelName)
                ? throw new ArgumentException("埋め込みのモデルの名前を渡してください。", nameof(embeddingModelName))
                : embeddingModelName;
            this.clock = clock ?? throw new ArgumentNullException(nameof(clock));
        }

        /// <summary>キャラクターの記憶のうち、選ぶ候補になるものを、作った時刻の古い順に読む。</summary>
        /// <param name="personaId">記憶を読むキャラクターの ID。</param>
        /// <param name="cancellationToken">取り消しの合図。</param>
        /// <exception cref="System.IO.IOException">記憶の保存先を使えないか、保存されている記憶を読めない。</exception>
        internal UniTask<IReadOnlyList<MemoryRecord>> ReadCandidatesAsync(Guid personaId, CancellationToken cancellationToken)
        {
            return store.ReadRetrievableAsync(personaId, embeddingModelName, cancellationToken);
        }

        /// <summary>
        /// 問いごとに、件数までの記憶を選び、重なりを除いて、作った時刻の古い順に返す。選んだ記憶の最後に使った時刻を、今にする。
        /// </summary>
        /// <remarks>最後に使った時刻を書けなかったときは、開発用のログに種類だけを出し、選んだ記憶をそのまま返す。</remarks>
        /// <param name="personaId">記憶を選ぶキャラクターの ID。</param>
        /// <param name="queries">問いの埋め込み。作るときに渡した名前のモデルで作ったもの。</param>
        /// <param name="countPerQuery">問いごとに選ぶ件数の上限。1 以上。</param>
        /// <param name="cancellationToken">取り消しの合図。</param>
        /// <exception cref="System.IO.IOException">記憶の保存先を使えないか、保存されている記憶を読めない。</exception>
        internal async UniTask<MemorySelection> SelectAsync(
            Guid personaId, IReadOnlyList<IReadOnlyList<float>> queries, int countPerQuery, CancellationToken cancellationToken)
        {
            var (candidates, each) = await SelectCoreAsync(personaId, queries, countPerQuery, cancellationToken);
            return new MemorySelection(candidates, Union(each));
        }

        /// <summary>
        /// 問いごとに、件数までの記憶を選び、問いごとの結果を、作った時刻の古い順にして、問いと同じ順に返す。
        /// 選んだ記憶の最後に使った時刻を、すべての問いを選び終えてから、重なりを除いて 1 回で今にする。
        /// </summary>
        /// <remarks>
        /// 候補は 1 回だけ読む。2 つの問いで同じ記憶が選ばれたら、どちらの結果にも入る。
        /// 最後に使った時刻を書けなかったときは、開発用のログに種類だけを出し、選んだ記憶をそのまま返す。
        /// </remarks>
        /// <param name="personaId">記憶を選ぶキャラクターの ID。</param>
        /// <param name="queries">問いの埋め込み。作るときに渡した名前のモデルで作ったもの。</param>
        /// <param name="countPerQuery">問いごとに選ぶ件数の上限。1 以上。</param>
        /// <param name="cancellationToken">取り消しの合図。</param>
        /// <exception cref="System.IO.IOException">記憶の保存先を使えないか、保存されている記憶を読めない。</exception>
        internal async UniTask<IReadOnlyList<IReadOnlyList<MemoryRecord>>> SelectEachAsync(
            Guid personaId, IReadOnlyList<IReadOnlyList<float>> queries, int countPerQuery, CancellationToken cancellationToken)
        {
            var (_, each) = await SelectCoreAsync(personaId, queries, countPerQuery, cancellationToken);
            return each;
        }

        /// <summary>候補を読み、問いごとに上位を選び、選んだ記憶の最後に使った時刻を書く。</summary>
        /// <param name="personaId">記憶を選ぶキャラクターの ID。</param>
        /// <param name="queries">問いの埋め込み。</param>
        /// <param name="countPerQuery">問いごとに選ぶ件数の上限。1 以上。</param>
        /// <param name="cancellationToken">取り消しの合図。</param>
        /// <returns>読んだ候補と、問いごとに選んだ記憶。</returns>
        async UniTask<(IReadOnlyList<MemoryRecord> Candidates, IReadOnlyList<IReadOnlyList<MemoryRecord>> Each)> SelectCoreAsync(
            Guid personaId, IReadOnlyList<IReadOnlyList<float>> queries, int countPerQuery, CancellationToken cancellationToken)
        {
            if (queries == null) throw new ArgumentNullException(nameof(queries));
            if (countPerQuery < 1)
            {
                throw new ArgumentOutOfRangeException(nameof(countPerQuery), countPerQuery, "1 件以上にします。");
            }

            var candidates = await ReadCandidatesAsync(personaId, cancellationToken);
            var now = clock();
            var each = await UniTask.RunOnThreadPool(
                () => RankEach(candidates, queries, countPerQuery, now), cancellationToken: cancellationToken);
            await TouchAsync(Union(each), now, cancellationToken);
            return (candidates, each);
        }

        /// <summary>問いごとに上位を選び、問いごとに、作った時刻の古い順に並べる。メインスレッドの外で呼ぶ。</summary>
        /// <param name="candidates">選ぶ候補。</param>
        /// <param name="queries">問いの埋め込み。</param>
        /// <param name="countPerQuery">問いごとに選ぶ件数の上限。</param>
        /// <param name="now">新しさを測る、今の時刻。</param>
        static IReadOnlyList<IReadOnlyList<MemoryRecord>> RankEach(
            IReadOnlyList<MemoryRecord> candidates, IReadOnlyList<IReadOnlyList<float>> queries, int countPerQuery, DateTime now)
        {
            if (candidates.Count == 0) return queries.Select(_ => (IReadOnlyList<MemoryRecord>)Array.Empty<MemoryRecord>()).ToArray();

            var recency = Normalize(candidates.Select(memory => Recency(memory, now)));
            var importance = Normalize(candidates.Select(memory => (double)memory.Importance.GetValueOrDefault()));
            return queries
                .Select(query => InCreatedOrder(Top(candidates, recency, importance, query, countPerQuery)))
                .ToArray();
        }

        /// <summary>問いごとに選んだ記憶の重なりを除いて、作った時刻の古い順に並べる。</summary>
        /// <param name="each">問いごとに選んだ記憶。</param>
        static IReadOnlyList<MemoryRecord> Union(IEnumerable<IReadOnlyList<MemoryRecord>> each)
        {
            return InCreatedOrder(each.SelectMany(memories => memories).Distinct());
        }

        /// <summary>記憶を、作った時刻の古い順に、同じ時刻なら番号の小さい順に並べる。</summary>
        /// <param name="memories">並べる記憶。</param>
        static IReadOnlyList<MemoryRecord> InCreatedOrder(IEnumerable<MemoryRecord> memories)
        {
            return memories.OrderBy(memory => memory.Created).ThenBy(memory => memory.Seq).ToArray();
        }

        /// <summary>1 つの問いで、3 つの点の合計の高い順に、件数までを選ぶ。合計が同じなら、あとに足した記憶を先にする。</summary>
        /// <param name="candidates">選ぶ候補。</param>
        /// <param name="recency">のばした新しさ。候補と同じ順。</param>
        /// <param name="importance">のばした重要度。候補と同じ順。</param>
        /// <param name="query">問いの埋め込み。</param>
        /// <param name="count">選ぶ件数の上限。</param>
        static IEnumerable<MemoryRecord> Top(
            IReadOnlyList<MemoryRecord> candidates, double[] recency, double[] importance, IReadOnlyList<float> query, int count)
        {
            var relevance = Normalize(candidates.Select(memory => Cosine(query, memory.Embedding.Vector)));
            return Enumerable.Range(0, candidates.Count)
                .OrderByDescending(i => recency[i] + importance[i] + relevance[i])
                .ThenByDescending(i => candidates[i].Seq)
                .Take(count)
                .Select(i => candidates[i]);
        }

        /// <summary>最後に使ってからの時間で減る、新しさを返す。最後に使った時刻が今より後なら、時間を 0 とする。</summary>
        /// <param name="memory">新しさを測る記憶。</param>
        /// <param name="now">今の時刻。</param>
        static double Recency(MemoryRecord memory, DateTime now)
        {
            var hours = Math.Max(0, (now - memory.LastUsed).TotalHours);
            return Math.Pow(RecencyDecayPerHour, hours);
        }

        /// <summary>2 つの数値の列の、コサイン類似度を返す。長さが違うか、どちらかの大きさが 0 なら 0 にする。</summary>
        /// <param name="a">1 つめの列。</param>
        /// <param name="b">2 つめの列。</param>
        static double Cosine(IReadOnlyList<float> a, IReadOnlyList<float> b)
        {
            if (a.Count != b.Count) return 0;

            double dot = 0, normA = 0, normB = 0;
            for (var i = 0; i < a.Count; i++)
            {
                dot += (double)a[i] * b[i];
                normA += (double)a[i] * a[i];
                normB += (double)b[i] * b[i];
            }

            return normA > 0 && normB > 0 ? dot / (Math.Sqrt(normA) * Math.Sqrt(normB)) : 0;
        }

        /// <summary>値の列を、最小が 0、最大が 1 になるようにのばす。すべて同じ値なら、どれも 0.5 にする。</summary>
        /// <param name="values">のばす値。</param>
        internal static double[] Normalize(IEnumerable<double> values)
        {
            var array = values.ToArray();
            if (array.Length == 0) return array;

            var min = array.Min();
            var range = array.Max() - min;
            return range > 0
                ? array.Select(value => (value - min) / range).ToArray()
                : array.Select(_ => FlatScore).ToArray();
        }

        /// <summary>選んだ記憶の最後に使った時刻を書く。書けなかったら、開発用のログに種類だけを出す。</summary>
        /// <param name="selected">選んだ記憶。</param>
        /// <param name="now">書く時刻。</param>
        /// <param name="cancellationToken">取り消しの合図。</param>
        async UniTask TouchAsync(IReadOnlyList<MemoryRecord> selected, DateTime now, CancellationToken cancellationToken)
        {
            if (selected.Count == 0) return;

            await Attempts.TryAsync(
                () => store.UpdateLastUsedAsync(selected, now, cancellationToken), "記憶の最後に使った時刻を書けなかった",
                cancellationToken);
        }
    }
}
