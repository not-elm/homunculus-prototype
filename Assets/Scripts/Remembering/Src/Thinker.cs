using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using Hmcs.Llm;
using UnityEngine;

namespace Hmcs.Remembering
{
    /// <summary>1 人のキャラクターに、行動の間に考えさせ、考えたことを記憶に残す。</summary>
    /// <remarks>
    /// どのメンバーもメインスレッドから呼ぶ。頼まれた順に、1 つずつ考える。前に AI に頼み始めてから 5 分たつまでは、次を頼まずに待たせる。
    /// 行動の書き方の間違いで、契約枠を使い切らないようにするためである。失敗した頼みも、間隔に数える。
    /// AI に頼むのに失敗しても、頼み直さない。開発用のログに、失敗の種類までを出し、考えることも考えの文も出さない。
    /// </remarks>
    public sealed class Thinker
    {
        const string LogPrefix = "[Memory]";
        const string Purpose = "考え";

        /// <summary>前に AI に頼み始めてから、次を頼むまでの間隔。</summary>
        static readonly TimeSpan Interval = TimeSpan.FromMinutes(5);

        readonly MemoryKeeper keeper;
        readonly ILanguageModel model;
        readonly QueryRecall recall;
        readonly Func<DateTime> clock;
        readonly Func<TimeSpan, CancellationToken, UniTask> delay;

        /// <summary>最後に並んだ頼みの、終わりの合図。まだ頼まれていなければ null。</summary>
        UniTaskCompletionSource lastEnd;

        DateTime? lastAsked;

        /// <summary>記憶を足す部品、AI、選ぶ部品、時計から作る。どれも閉じない。</summary>
        /// <param name="keeper">記憶を足す部品。考えるペルソナも、この部品のものにする。</param>
        /// <param name="model">考えを頼む言語モデル。</param>
        /// <param name="embedder">考えることの埋め込みを頼むモデル。<paramref name="retriever"/> と同じモデルにする。</param>
        /// <param name="retriever">記憶を選ぶ部品。</param>
        /// <param name="clock">PC の現地の時刻を返す。</param>
        public Thinker(
            MemoryKeeper keeper, ILanguageModel model, IEmbeddingModel embedder, MemoryRetriever retriever, Func<DateTime> clock)
            : this(keeper, model, embedder, retriever, clock, DelayAsync)
        {
        }

        /// <summary>待ち方も決めて作る。</summary>
        /// <param name="keeper">記憶を足す部品。</param>
        /// <param name="model">考えを頼む言語モデル。</param>
        /// <param name="embedder">考えることの埋め込みを頼むモデル。</param>
        /// <param name="retriever">記憶を選ぶ部品。</param>
        /// <param name="clock">PC の現地の時刻を返す。</param>
        /// <param name="delay">渡した長さだけ待つ処理。</param>
        internal Thinker(
            MemoryKeeper keeper, ILanguageModel model, IEmbeddingModel embedder, MemoryRetriever retriever, Func<DateTime> clock,
            Func<TimeSpan, CancellationToken, UniTask> delay)
        {
            this.keeper = keeper ?? throw new ArgumentNullException(nameof(keeper));
            this.model = model ?? throw new ArgumentNullException(nameof(model));
            recall = new QueryRecall(embedder, retriever);
            this.clock = clock ?? throw new ArgumentNullException(nameof(clock));
            this.delay = delay ?? throw new ArgumentNullException(nameof(delay));
        }

        /// <summary>順番と間隔を待ってから考えさせ、考えた文を返す。考えの記憶も残す。</summary>
        /// <remarks>記憶の保存は待たない。保存に失敗しても、考えた文は返る。</remarks>
        /// <param name="doing">今していること。</param>
        /// <param name="topic">考えること。</param>
        /// <param name="cancellationToken">取り消しの合図。待っている間も、AI に頼んでいる間も、やめられる。</param>
        /// <returns>考えた文。AI に頼めなかったか、使えない答えだったら null。</returns>
        /// <exception cref="ArgumentException">今していることか、考えることが、null、空、空白だけのどれかである。</exception>
        /// <exception cref="OperationCanceledException">取り消された。記憶は残さない。</exception>
        public async UniTask<string> ThinkAsync(string doing, string topic, CancellationToken cancellationToken)
        {
            if (string.IsNullOrWhiteSpace(doing)) throw new ArgumentException("今していることを渡してください。", nameof(doing));
            if (string.IsNullOrWhiteSpace(topic)) throw new ArgumentException("考えることを渡してください。", nameof(topic));

            cancellationToken.ThrowIfCancellationRequested();
            var previousEnd = lastEnd;
            var end = lastEnd = new UniTaskCompletionSource();
            try
            {
                if (previousEnd != null) await previousEnd.Task.AttachExternalCancellation(cancellationToken);
                await WaitForIntervalAsync(cancellationToken);
                return await ThinkNowAsync(doing, topic, cancellationToken);
            }
            finally
            {
                PassOnAfterAsync(previousEnd, end).Forget();
            }
        }

        static UniTask DelayAsync(TimeSpan duration, CancellationToken cancellationToken)
        {
            return UniTask.Delay(duration, DelayType.Realtime, cancellationToken: cancellationToken);
        }

        /// <summary>前に AI に頼み始めてから <see cref="Interval"/> たつまで待つ。</summary>
        /// <remarks>PC の時計が戻されても、<see cref="Interval"/> より長くは待たない。</remarks>
        /// <param name="cancellationToken">取り消しの合図。</param>
        UniTask WaitForIntervalAsync(CancellationToken cancellationToken)
        {
            if (lastAsked == null) return UniTask.CompletedTask;

            var rest = lastAsked.Value + Interval - clock();
            if (rest <= TimeSpan.Zero) return UniTask.CompletedTask;

            return delay(rest < Interval ? rest : Interval, cancellationToken);
        }

        /// <summary>記憶を選び、考えを頼み、考えられたら記憶に残す。</summary>
        /// <param name="doing">今していること。</param>
        /// <param name="topic">考えること。記憶を選ぶ問いにもする。</param>
        /// <param name="cancellationToken">取り消しの合図。</param>
        /// <returns>考えた文。考えられなかったら null。</returns>
        async UniTask<string> ThinkNowAsync(string doing, string topic, CancellationToken cancellationToken)
        {
            var memories = await recall.SelectAsync(keeper.Persona.Id, new[] { topic }, Purpose, cancellationToken);

            string thought = null;
            var asked = await Attempts.TryAsync(
                async () => thought = await AskAsync(doing, topic, memories, cancellationToken), "考えられなかった", cancellationToken);
            if (!asked) return null;

            keeper.AddThought(thought, clock());
            Debug.Log($"{LogPrefix} 考えた（選んだ記憶 {memories.Count} 件）。");
            return thought;
        }

        /// <summary>考えを頼み、答えから考えの文を読む。頼み始めた時刻を、次の間隔のために覚える。</summary>
        /// <param name="doing">今していること。</param>
        /// <param name="topic">考えること。</param>
        /// <param name="memories">材料にする記憶。作った時刻の古い順。</param>
        /// <param name="cancellationToken">取り消しの合図。</param>
        async UniTask<string> AskAsync(
            string doing, string topic, IReadOnlyList<MemoryRecord> memories, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var now = clock();
            lastAsked = now;
            var request = ThinkingPrompt.CreateRequest(keeper.Persona, now, doing, memories, topic);
            var answer = await model.GenerateJsonAsync(request, ThinkingPrompt.AnswerFormat, cancellationToken);
            cancellationToken.ThrowIfCancellationRequested();
            return ThinkingPrompt.ReadThought(answer);
        }

        /// <summary>前の頼みが終わってから、次の頼みに順番を渡す。</summary>
        /// <remarks>順番を待っている間に取り消されたときに、すぐに渡すと、後ろの頼みが、まだ終わっていない前の頼みを追い越す。</remarks>
        /// <param name="previousEnd">前の頼みの、終わりの合図。前の頼みがなければ null。</param>
        /// <param name="end">この頼みの、終わりの合図。</param>
        static async UniTaskVoid PassOnAfterAsync(UniTaskCompletionSource previousEnd, UniTaskCompletionSource end)
        {
            if (previousEnd != null) await previousEnd.Task;
            end.TrySetResult();
        }
    }
}
