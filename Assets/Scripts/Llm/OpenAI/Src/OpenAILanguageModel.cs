using System;
using System.Collections.Concurrent;
using System.Threading;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;

namespace Hmcs.Llm.OpenAI
{
    /// <summary>OpenAI の 1 つのモデルに、文章と JSON の答えを頼む。</summary>
    internal sealed class OpenAILanguageModel : ILanguageModel
    {
        const string Path = "responses";

        readonly OpenAIConnection connection;
        readonly string modelName;

        /// <summary>使う接続と、モデルの名前を決める。</summary>
        /// <param name="connection">使う接続。</param>
        /// <param name="modelName">OpenAI のモデルの名前。</param>
        internal OpenAILanguageModel(OpenAIConnection connection, string modelName)
        {
            this.connection = connection;
            this.modelName = modelName;
        }

        /// <inheritdoc />
        public async UniTask<LanguageModelAnswer> GenerateJsonAsync(
            LanguageModelRequest request,
            JsonAnswerFormat format,
            CancellationToken cancellationToken)
        {
            if (request == null) throw new ArgumentNullException(nameof(request));
            if (format == null) throw new ArgumentNullException(nameof(format));

            using var lifetime = connection.Begin(cancellationToken);
            var answer = await connection
                .PostAsync(Path, () => ResponsesBody.Create(modelName, request, format), ReadJsonAsync, lifetime)
                .AsUniTask();
            lifetime.ThrowIfCanceled();
            return answer;
        }

        /// <inheritdoc />
        public async UniTask<LanguageModelAnswer> StreamTextAsync(
            LanguageModelRequest request,
            Action<string> onText,
            CancellationToken cancellationToken)
        {
            if (request == null) throw new ArgumentNullException(nameof(request));
            if (onText == null) throw new ArgumentNullException(nameof(onText));

            using var lifetime = connection.Begin(cancellationToken);
            var pieces = new ConcurrentQueue<string>();
            var receiving = connection.PostAsync(
                Path,
                () => ResponsesBody.Create(modelName, request, null),
                response => new AnswerReader(response, pieces.Enqueue).ReadAsync(),
                lifetime);
            await DeliverAsync(pieces, onText, receiving, lifetime);
            var answer = await receiving.AsUniTask();
            lifetime.ThrowIfCanceled();
            return answer;
        }

        static async Task<LanguageModelAnswer> ReadJsonAsync(OpenAIResponse response)
        {
            var answer = await new AnswerReader(response, null).ReadAsync().ConfigureAwait(false);
            return OpenAIJson.ReadObject(answer.Text) != null
                ? answer
                : throw new LlmException(LlmFailureKind.UnusableAnswer, "答えが、JSON として読めませんでした。", usage: answer.Usage);
        }

        /// <summary>受信が終わるまで、届いた部分を呼ぶ側に渡す。渡せなくなったら、受信を終わらせる。</summary>
        /// <param name="pieces">届いた部分の列。受信する側が、届いた順に足していく。</param>
        /// <param name="onText">部分を受け取る、呼ぶ側の処理。</param>
        /// <param name="receiving">動いている受信。</param>
        /// <param name="lifetime">この頼みを、いつ止めるかを受け持つもの。</param>
        static async UniTask DeliverAsync(
            ConcurrentQueue<string> pieces,
            Action<string> onText,
            Task receiving,
            RequestLifetime lifetime)
        {
            try
            {
                while (!receiving.IsCompleted)
                {
                    DeliverArrived(pieces, onText, lifetime);
                    await UniTask.Yield();
                }

                DeliverArrived(pieces, onText, lifetime);
            }
            catch
            {
                lifetime.Stop();
                await WaitForEndAsync(receiving);
                throw;
            }
        }

        static void DeliverArrived(ConcurrentQueue<string> pieces, Action<string> onText, RequestLifetime lifetime)
        {
            while (pieces.TryDequeue(out var piece))
            {
                lifetime.ThrowIfCanceled();
                onText(piece);
            }
        }

        /// <summary>成功しても失敗しても、処理が終わるまで待つ。</summary>
        /// <param name="running">終わるのを待つ処理。</param>
        static async UniTask WaitForEndAsync(Task running)
        {
            await Task.WhenAny(running).AsUniTask();
            _ = running.Exception;
        }
    }
}
