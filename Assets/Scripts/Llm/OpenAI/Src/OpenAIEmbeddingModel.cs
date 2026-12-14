using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using Newtonsoft.Json.Linq;

namespace Hmcs.Llm.OpenAI
{
    /// <summary>OpenAI の 1 つのモデルに、文章を埋め込みに変えるよう頼む。</summary>
    internal sealed class OpenAIEmbeddingModel : IEmbeddingModel
    {
        const string Path = "embeddings";

        readonly OpenAIConnection connection;
        readonly string modelName;
        readonly int dimensions;

        /// <summary>使う接続、モデルの名前、埋め込みの長さを決める。</summary>
        /// <param name="connection">使う接続。</param>
        /// <param name="modelName">OpenAI のモデルの名前。</param>
        /// <param name="dimensions">埋め込みの長さ。</param>
        internal OpenAIEmbeddingModel(OpenAIConnection connection, string modelName, int dimensions)
        {
            this.connection = connection;
            this.modelName = modelName;
            this.dimensions = dimensions;
        }

        /// <inheritdoc />
        public async UniTask<EmbeddingResult> EmbedAsync(IReadOnlyList<string> texts, CancellationToken cancellationToken)
        {
            var inputs = CopyFilled(texts, nameof(texts));

            using var lifetime = connection.Begin(cancellationToken);
            if (inputs.Length == 0) return new EmbeddingResult(Array.Empty<float[]>(), new TokenUsage(0, 0));

            var result = await connection
                .PostAsync(Path, () => CreateBody(inputs), response => ReadAsync(response, inputs.Length), lifetime)
                .AsUniTask();
            lifetime.ThrowIfCanceled();
            return result;
        }

        static string[] CopyFilled(IReadOnlyList<string> texts, string paramName)
        {
            if (texts == null) throw new ArgumentNullException(paramName);
            if (texts.Any(string.IsNullOrEmpty)) throw new ArgumentException("空の文章が混じっています。", paramName);

            return texts.ToArray();
        }

        JObject CreateBody(string[] inputs)
        {
            return new JObject
            {
                ["model"] = modelName,
                ["input"] = new JArray(inputs),
                ["dimensions"] = dimensions
            };
        }

        async Task<EmbeddingResult> ReadAsync(OpenAIResponse response, int count)
        {
            var body = OpenAIJson.ReadObject(await response.ReadAllAsync().ConfigureAwait(false));
            var usage = ReadUsage(body);
            var vectors = ReadVectors(body?["data"] as JArray, count);
            return vectors != null
                ? new EmbeddingResult(vectors, usage)
                : throw new LlmException(LlmFailureKind.UnusableAnswer, "埋め込みの数か長さが、頼んだものと違います。", usage: usage);
        }

        /// <summary>番号の順に並べ直して、埋め込みを読む。</summary>
        /// <param name="data">答えの中の、埋め込みの並び。なければ null。</param>
        /// <param name="count">頼んだ文章の数。</param>
        /// <returns>文章と同じ順番の埋め込み。数、番号、長さのどれかが合わなければ null。</returns>
        float[][] ReadVectors(JArray data, int count)
        {
            if (data == null || data.Count != count) return null;

            var vectors = new float[count][];
            foreach (var item in data.OfType<JObject>())
            {
                var index = OpenAIJson.Count(item["index"]) ?? count;
                if (index >= count || !IsVector(item["embedding"])) return null;

                vectors[index] = item["embedding"].Select(value => (float)value).ToArray();
            }

            return vectors.Contains(null) ? null : vectors;
        }

        bool IsVector(JToken token)
        {
            return token is JArray values
                && values.Count == dimensions
                && values.All(value => value.Type is JTokenType.Float or JTokenType.Integer);
        }

        static TokenUsage ReadUsage(JObject body)
        {
            return OpenAIJson.Count(body?.SelectToken("usage.prompt_tokens")) is { } input ? new TokenUsage(input, 0) : null;
        }
    }
}
