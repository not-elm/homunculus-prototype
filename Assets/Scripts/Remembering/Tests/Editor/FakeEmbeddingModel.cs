using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using Cysharp.Threading.Tasks;
using Hmcs.Llm;

namespace Hmcs.Remembering.Tests.Editor
{
    /// <summary>
    /// 文から決まった数値の列を作って返す、偽の埋め込みのモデル。文ごとに返す列を決めておくこともできる。
    /// 決めておいた失敗を、頼まれた順に起こせる。
    /// </summary>
    internal sealed class FakeEmbeddingModel : IEmbeddingModel
    {
        /// <summary>返す埋め込みの長さ。</summary>
        internal const int Dimensions = 8;

        /// <summary>埋め込みのモデルの名前として、記憶に付けるもの。</summary>
        internal const string ModelName = "fake-embedding";

        readonly Queue<Exception> failures = new Queue<Exception>();
        readonly List<string> texts = new List<string>();
        readonly List<string[]> requests = new List<string[]>();
        readonly Dictionary<string, float[]> fixedVectors = new Dictionary<string, float[]>();

        /// <summary>これまでに埋め込みを頼まれた文。頼まれた順に並ぶ。</summary>
        internal IReadOnlyList<string> Texts => texts;

        /// <summary>これまでの頼み。1 回の頼みで渡された文を、1 つの要素にする。頼まれた順に並ぶ。</summary>
        internal IReadOnlyList<string[]> Requests => requests;

        /// <summary>文に対して返す埋め込みを作る。</summary>
        /// <param name="text">埋め込みにする文。</param>
        internal static float[] VectorOf(string text)
        {
            return Enumerable.Range(0, Dimensions).Select(i => (text.Length + i) / 10f).ToArray();
        }

        /// <summary>渡した文に対して、渡した数値の列を返すようにする。</summary>
        /// <param name="text">埋め込みにする文。</param>
        /// <param name="vector">返す数値の列。長さは <see cref="Dimensions"/> にする。</param>
        internal void Map(string text, float[] vector)
        {
            fixedVectors[text] = vector;
        }

        /// <summary>次の頼みを、失敗させる。</summary>
        /// <param name="error">失敗として投げる例外。</param>
        internal void Fail(Exception error)
        {
            failures.Enqueue(error);
        }

        /// <inheritdoc />
        public async UniTask<EmbeddingResult> EmbedAsync(IReadOnlyList<string> texts, CancellationToken cancellationToken)
        {
            this.texts.AddRange(texts);
            requests.Add(texts.ToArray());
            await UniTask.Yield();
            if (failures.Count > 0) throw failures.Dequeue();

            var vectors = texts.Select(text => fixedVectors.TryGetValue(text, out var vector) ? vector : VectorOf(text));
            return new EmbeddingResult(vectors.ToArray(), new TokenUsage(20, 0));
        }
    }
}
