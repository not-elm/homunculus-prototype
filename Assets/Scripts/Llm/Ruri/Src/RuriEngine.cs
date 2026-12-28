using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using UnityEngine;

namespace Hmcs.Llm.Ruri
{
    /// <summary>モデルを裏で読み込み、頼みを、頼まれた順に 1 つずつ計算する。</summary>
    /// <remarks>
    /// 取り消しは、待っている側だけを終わらせる。始めた計算は終わりまで行い、結果を捨ててから次に進む。
    /// 文章と区切りは、ログにも例外の文にも入れない。
    /// </remarks>
    internal sealed class RuriEngine : IDisposable
    {
        const string LogPrefix = "[Embedding]";

        readonly CancellationTokenSource closing = new CancellationTokenSource();
        readonly Queue<RuriRequest> requests = new Queue<RuriRequest>();
        readonly UniTaskCompletionSource loaded = new UniTaskCompletionSource();
        RuriModel model;
        bool working;

        /// <summary>モデルを、裏で読み込み始める。</summary>
        /// <param name="folderPath">モデルのファイルのあるフォルダー。</param>
        internal RuriEngine(string folderPath)
        {
            LoadAsync(folderPath).Forget();
        }

        bool IsClosed => closing.IsCancellationRequested;

        /// <summary>頼める状態かを確かめる。</summary>
        /// <exception cref="InvalidOperationException">メインスレッドの外から呼んだ。</exception>
        /// <exception cref="ObjectDisposedException">もう閉じている。</exception>
        internal void RequireUsable()
        {
            if (!PlayerLoopHelper.IsMainThread)
            {
                throw new InvalidOperationException("埋め込みのモデルには、メインスレッドから頼んでください。");
            }

            if (IsClosed) throw new ObjectDisposedException(nameof(RuriEmbeddings));
        }

        /// <summary>文章を埋め込みに変える。前の頼みが終わるまで、順番を待つ。</summary>
        /// <param name="texts">頭書きを付けた文章。1 つ以上。</param>
        /// <param name="cancellationToken">取り消しの合図。</param>
        /// <returns>文章と同じ順の埋め込み。</returns>
        /// <exception cref="LlmException">モデルを読めなかったか、計算できなかった。</exception>
        internal async UniTask<float[][]> EmbedAsync(IReadOnlyList<string> texts, CancellationToken cancellationToken)
        {
            using var stopping = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, closing.Token);
            var request = new RuriRequest(texts, stopping.Token);
            requests.Enqueue(request);
            if (!working) WorkAsync().Forget();

            try
            {
                return await request.WaitAsync();
            }
            finally
            {
                await UniTask.SwitchToMainThread();
            }
        }

        /// <summary>待っている頼みを取り消して、モデルを捨てる。計算の途中なら、その計算が終わるまで待つ。</summary>
        public void Dispose()
        {
            if (IsClosed) return;

            closing.Cancel();
            model?.Dispose();
            model = null;
        }

        async UniTaskVoid LoadAsync(string folderPath)
        {
            try
            {
                var (tokenizer, weights) = await UniTask.RunOnThreadPool(() => RuriModel.ReadFiles(folderPath));
                if (!IsClosed) model = new RuriModel(tokenizer, weights);
            }
            catch (Exception error)
            {
                Debug.LogWarning($"{LogPrefix} 埋め込みのモデルを読めなかった（{error.GetType().Name}）。記憶を探せない。");
            }
            finally
            {
                loaded.TrySetResult();
            }
        }

        async UniTaskVoid WorkAsync()
        {
            working = true;
            try
            {
                await loaded.Task;
                while (requests.Count > 0 && !IsClosed) await AnswerAsync(requests.Dequeue());
            }
            finally
            {
                requests.Clear();
                working = false;
            }
        }

        async UniTask AnswerAsync(RuriRequest request)
        {
            try
            {
                var vectors = await ComputeAsync(request);
                if (vectors != null) request.Complete(vectors);
            }
            catch (OperationCanceledException) when (IsClosed)
            {
            }
            catch (LlmException error)
            {
                request.Fail(error);
            }
            catch (Exception error)
            {
                // NOTE: 元の例外の文には、文章が入りうるので、型の名前だけを残す。
                request.Fail(new LlmException(LlmFailureKind.UnusableAnswer, $"埋め込みを計算できませんでした（{error.GetType().Name}）。"));
            }
        }

        /// <summary>頼まれた文章を、1 つずつ変える。</summary>
        /// <param name="request">計算する頼み。</param>
        /// <returns>文章と同じ順の埋め込み。途中で、もう誰も待っていないと分かったら null。</returns>
        async UniTask<float[][]> ComputeAsync(RuriRequest request)
        {
            if (model == null) throw new LlmException(LlmFailureKind.NeedsUserAction, "埋め込みのモデルのファイルを使えません。");
            if (request.IsAbandoned) return null;

            var tokenized = await model.TokenizeAsync(request.Texts);
            var vectors = new float[tokenized.Length][];
            for (var i = 0; i < vectors.Length; i++)
            {
                if (request.IsAbandoned) return null;

                vectors[i] = await model.EmbedAsync(tokenized[i], closing.Token);
            }

            return vectors;
        }
    }
}
