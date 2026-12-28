using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using Cysharp.Threading.Tasks;
using Unity.InferenceEngine;
using Unity.InferenceEngine.Tokenization;
using Unity.InferenceEngine.Tokenization.Parsers.HuggingFace;

namespace Hmcs.Llm.Ruri
{
    /// <summary>読み込んだモデルと、文字の区切りの表。1 度に 1 つの文章を、埋め込みに変える。</summary>
    internal sealed class RuriModel : IDisposable
    {
        /// <summary>1 つの文章で使う、区切りの数の上限。初めと終わりの印を含む。</summary>
        internal const int MaxTokens = 1024;

        const string IdsInput = "input_ids";
        const string MaskInput = "attention_mask";

        readonly ITokenizer tokenizer;
        readonly Worker worker;
        Tensor<int> ids;
        Tensor<int> mask;

        /// <summary>読んだ表とモデルから、計算できるようにする。メインスレッドで呼ぶ。</summary>
        /// <param name="tokenizer">文字の区切りの表。</param>
        /// <param name="weights">モデル。</param>
        internal RuriModel(ITokenizer tokenizer, Model weights)
        {
            this.tokenizer = tokenizer;
            worker = new Worker(weights, BackendType.CPU);
        }

        /// <summary>文字の区切りの表とモデルを、ファイルから読む。時間がかかるので、メインスレッドの外で呼ぶ。</summary>
        /// <param name="folderPath">モデルのファイルのあるフォルダー。</param>
        internal static (ITokenizer Tokenizer, Model Weights) ReadFiles(string folderPath)
        {
            var weights = ModelLoader.Load(Path.Combine(folderPath, RuriFiles.Model));
            var tokenizer = HuggingFaceParser.GetDefault().Parse(File.ReadAllText(Path.Combine(folderPath, RuriFiles.Tokenizer)));
            return (tokenizer, weights);
        }

        /// <summary>文章を、メインスレッドの外で、区切りの番号に変える。</summary>
        /// <param name="texts">文章。</param>
        /// <returns>文章と同じ順の、区切りの番号。どれも <see cref="MaxTokens"/> 個までである。</returns>
        internal UniTask<int[][]> TokenizeAsync(IReadOnlyList<string> texts)
        {
            return UniTask.RunOnThreadPool(() => texts.Select(Tokenize).ToArray());
        }

        /// <summary>区切りの番号から、長さ 1 の埋め込みを作る。前の計算が終わってから呼ぶ。</summary>
        /// <param name="tokens">区切りの番号。1 つ以上。</param>
        /// <param name="closing">モデルを捨てた合図。</param>
        internal async UniTask<float[]> EmbedAsync(int[] tokens, CancellationToken closing)
        {
            closing.ThrowIfCancellationRequested();
            SetInputs(tokens);
            worker.Schedule();
            var output = (Tensor<float>)worker.PeekOutput();
            output.ReadbackRequest();
            while (!output.IsReadbackRequestDone()) await UniTask.Yield(closing);

            return Normalize(Average(output.DownloadToArray(), tokens.Length));
        }

        /// <summary>モデルと、入力を捨てる。計算の途中なら、終わるまで待つ。</summary>
        public void Dispose()
        {
            worker.Dispose();
            DisposeInputs();
        }

        int[] Tokenize(string text)
        {
            var tokens = tokenizer.Encode(text).GetIds();
            return tokens.Count <= MaxTokens
                ? tokens.ToArray()
                : tokens.Take(MaxTokens - 1).Append(tokens[tokens.Count - 1]).ToArray();
        }

        void SetInputs(int[] tokens)
        {
            DisposeInputs();
            var shape = new TensorShape(1, tokens.Length);
            ids = new Tensor<int>(shape, tokens);
            mask = new Tensor<int>(shape, Enumerable.Repeat(1, tokens.Length).ToArray());
            worker.SetInput(IdsInput, ids);
            worker.SetInput(MaskInput, mask);
        }

        void DisposeInputs()
        {
            ids?.Dispose();
            mask?.Dispose();
            ids = null;
            mask = null;
        }

        /// <summary>区切りごとの列を、平均して 1 つの列にする。</summary>
        /// <param name="values">区切りごとの列を、続けて並べたもの。</param>
        /// <param name="tokenCount">区切りの数。</param>
        static float[] Average(float[] values, int tokenCount)
        {
            var average = new float[values.Length / tokenCount];
            for (var i = 0; i < values.Length; i++) average[i % average.Length] += values[i] / tokenCount;
            return average;
        }

        static float[] Normalize(float[] vector)
        {
            var length = (float)Math.Sqrt(vector.Sum(value => (double)value * value));
            return vector.Select(value => value / length).ToArray();
        }
    }
}
