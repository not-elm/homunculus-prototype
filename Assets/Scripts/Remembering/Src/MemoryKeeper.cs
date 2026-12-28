using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using Hmcs.Llm;
using Hmcs.Memory;
using UnityEngine;

namespace Hmcs.Remembering
{
    /// <summary>1 人のキャラクターの記憶を足し、重要度と埋め込みを付ける。</summary>
    /// <remarks>
    /// どのメンバーもメインスレッドから呼ぶ。頼まれた仕事は、呼ぶ側を待たせずに、1 本の列で 1 つずつ行う。
    /// 記憶を足すときは、まず文を保存し、そのあと、重要度か埋め込みが付いていない記憶を、古いほうから 1 件ずつ埋める。
    /// AI の呼び出しが失敗したら、その機会はそこでやめ、残りは次の機会に埋める。
    /// 失敗しても、例外を投げない。開発用のログに、失敗の種類までを出す。
    /// </remarks>
    public sealed class MemoryKeeper
    {
        const string LogPrefix = "[Memory]";

        readonly IMemoryStore store;
        readonly ILanguageModel model;
        readonly IEmbeddingModel embedder;
        readonly string embeddingModelName;
        readonly CancellationToken lifetime;

        /// <summary>まだ行っていない仕事。保存する記憶か、埋めるだけの仕事なら null。</summary>
        readonly Queue<MemoryRecord> jobs = new Queue<MemoryRecord>();

        bool working;

        /// <summary>保存先と AI から作る。どれも閉じない。</summary>
        /// <param name="persona">記憶を持つペルソナ。重要度の頼みに、人物像を入れる。</param>
        /// <param name="store">記憶の保存先。</param>
        /// <param name="model">重要度を頼む言語モデル。</param>
        /// <param name="embedder">埋め込みを頼むモデル。</param>
        /// <param name="embeddingModelName">埋め込みのモデルの名前。記憶の埋め込みに付けて残す。</param>
        /// <param name="lifetime">取り消されたら、残りの仕事をやめる合図。</param>
        public MemoryKeeper(
            Persona persona, IMemoryStore store, ILanguageModel model, IEmbeddingModel embedder, string embeddingModelName,
            CancellationToken lifetime)
        {
            Persona = persona ?? throw new ArgumentNullException(nameof(persona));
            this.store = store ?? throw new ArgumentNullException(nameof(store));
            this.model = model ?? throw new ArgumentNullException(nameof(model));
            this.embedder = embedder ?? throw new ArgumentNullException(nameof(embedder));
            this.embeddingModelName = string.IsNullOrWhiteSpace(embeddingModelName)
                ? throw new ArgumentException("埋め込みのモデルの名前を渡してください。", nameof(embeddingModelName))
                : embeddingModelName;
            this.lifetime = lifetime;
        }

        /// <summary>記憶の文を、新しく保存できた。重要度と埋め込みを付ける前に起きる。</summary>
        public event Action Saved;

        /// <summary>記憶に、重要度と埋め込みの両方を付け終えて書いた。付けたあとの記憶を渡す。</summary>
        public event Action<MemoryRecord> Filled;

        /// <summary>記憶を持つペルソナ。目標を書き換えると、新しいペルソナに替わる。</summary>
        public Persona Persona { get; private set; }

        /// <summary>観察の記憶を足すように頼む。待たずにすぐ返り、例外を投げない。</summary>
        /// <remarks>文か時刻が記憶の決まりに合わないときは、足さずに、開発用のログに出どころを出す。</remarks>
        /// <param name="source">記憶の出どころ。</param>
        /// <param name="text">記憶の文。</param>
        /// <param name="created">作った時刻。PC の現地の時刻で渡す。</param>
        public void AddObservation(MemorySource source, string text, DateTime created)
        {
            Add(MemoryKind.Observation, source, text, created);
        }

        /// <summary>行動の間に考えたことの記憶を足すように頼む。待たずにすぐ返り、例外を投げない。</summary>
        /// <remarks>文か時刻が記憶の決まりに合わないときは、足さずに、開発用のログに出どころを出す。</remarks>
        /// <param name="text">考えの文。</param>
        /// <param name="created">考えた時刻。PC の現地の時刻で渡す。</param>
        public void AddThought(string text, DateTime created)
        {
            Add(MemoryKind.Thought, MemorySource.Action, text, created);
        }

        /// <summary>記憶を持つペルソナを、同じキャラクターの新しいペルソナに替える。このあとの頼みの人物像には、新しいペルソナを入れる。</summary>
        /// <param name="persona">新しいペルソナ。</param>
        /// <exception cref="ArgumentException">ID が、今のペルソナと違う。</exception>
        internal void UsePersona(Persona persona)
        {
            if (persona == null) throw new ArgumentNullException(nameof(persona));
            if (persona.Id != Persona.Id) throw new ArgumentException("ほかのキャラクターのペルソナです。", nameof(persona));

            Persona = persona;
        }

        /// <summary>重要度か埋め込みが付いていない記憶を、古いほうから埋めるように頼む。待たずにすぐ返る。</summary>
        /// <remarks>起動のときと、記憶の文をほかの口から保存したあとに呼ぶ。</remarks>
        public void FillPending()
        {
            Enqueue(null);
        }

        /// <summary>頼まれた仕事が、すべて終わるまで待つ。</summary>
        internal async UniTask WaitUntilIdleAsync()
        {
            while (working) await UniTask.Yield();
        }

        /// <summary>記憶を作り、足す仕事を列に入れる。作れなければ、開発用のログに出どころを出す。</summary>
        /// <param name="kind">記憶の種類。</param>
        /// <param name="source">記憶の出どころ。</param>
        /// <param name="text">記憶の文。</param>
        /// <param name="created">作った時刻。</param>
        void Add(MemoryKind kind, MemorySource source, string text, DateTime created)
        {
            MemoryRecord memory;
            try
            {
                memory = new MemoryRecord(Persona.Id, kind, source, text, created);
            }
            catch (ArgumentException error)
            {
                // NOTE: 例外の文には、記憶の文が入りうるので、型の名前だけを出す。
                Debug.LogWarning($"{LogPrefix} 記憶を作れなかった（出どころ: {source}、{error.GetType().Name}）。");
                return;
            }

            Enqueue(memory);
        }

        void Enqueue(MemoryRecord memory)
        {
            jobs.Enqueue(memory);
            if (!working) WorkAsync().Forget();
        }

        async UniTask WorkAsync()
        {
            working = true;
            try
            {
                while (jobs.Count > 0 && !lifetime.IsCancellationRequested) await DoAsync(jobs.Dequeue());
                jobs.Clear();
            }
            finally
            {
                working = false;
            }
        }

        /// <summary>仕事を 1 つ行う。記憶があれば保存し、保存できたら、埋め残しを埋める。</summary>
        /// <param name="memory">保存する記憶。埋めるだけなら null。</param>
        async UniTask DoAsync(MemoryRecord memory)
        {
            try
            {
                if (memory != null && !await TrySaveAsync(memory)) return;

                await FillPendingAsync();
            }
            catch (OperationCanceledException)
            {
            }
        }

        async UniTask<bool> TrySaveAsync(MemoryRecord memory)
        {
            if (!await Attempts.TryAsync(async () => await store.AddAsync(memory, lifetime), "記憶を保存できなかった", lifetime))
            {
                return false;
            }

            Saved?.Invoke();
            return true;
        }

        /// <summary>埋め残しを古い順に埋める。1 つでも失敗したら、そこでやめる。</summary>
        async UniTask FillPendingAsync()
        {
            IReadOnlyList<MemoryRecord> pending = null;
            var read = await Attempts.TryAsync(
                async () => pending = await store.ReadUnfilledAsync(Persona.Id, lifetime), "埋め残しの記憶を読めなかった", lifetime);
            if (!read) return;

            foreach (var memory in pending)
            {
                if (!await TryFillAsync(memory)) return;
            }
        }

        /// <summary>記憶に、付いていない重要度と埋め込みを付けて、1 つ付けるたびに書く。どちらも付いたら、そう知らせる。</summary>
        /// <param name="memory">埋める記憶。</param>
        /// <returns>どちらも付いたら true。</returns>
        async UniTask<bool> TryFillAsync(MemoryRecord memory)
        {
            if (memory.Importance == null)
            {
                memory = await TryAttachImportanceAsync(memory);
                if (memory == null) return false;
            }

            if (memory.Embedding == null)
            {
                memory = await TryAttachEmbeddingAsync(memory);
                if (memory == null) return false;
            }

            Filled?.Invoke(memory);
            return true;
        }

        /// <summary>重要度を頼んで、記憶に書く。</summary>
        /// <param name="memory">重要度を付ける記憶。</param>
        /// <returns>重要度を付けた記憶。頼むか書くのに失敗したら null。</returns>
        async UniTask<MemoryRecord> TryAttachImportanceAsync(MemoryRecord memory)
        {
            var importance = 0;
            var asked = await Attempts.TryAsync(
                async () => importance = await AskImportanceAsync(memory), "記憶に重要度を付けられなかった", lifetime);
            if (!asked) return null;

            var filled = memory.WithImportance(importance);
            var written = await Attempts.TryAsync(
                () => store.UpdateImportanceAndEmbeddingAsync(filled, lifetime), "記憶の重要度を保存できなかった", lifetime);
            return written ? filled : null;
        }

        async UniTask<int> AskImportanceAsync(MemoryRecord memory)
        {
            var answer = await model.GenerateJsonAsync(
                ImportancePrompt.CreateRequest(Persona, memory), ImportancePrompt.AnswerFormat, lifetime);
            return ImportanceAnswer.Read(answer);
        }

        /// <summary>埋め込みを頼んで、記憶に書く。</summary>
        /// <param name="memory">埋め込みを付ける記憶。</param>
        /// <returns>埋め込みを付けた記憶。頼むか書くのに失敗したら null。</returns>
        async UniTask<MemoryRecord> TryAttachEmbeddingAsync(MemoryRecord memory)
        {
            MemoryEmbedding embedding = null;
            var asked = await Attempts.TryAsync(
                async () => embedding = await EmbedAsync(memory), "記憶に埋め込みを付けられなかった", lifetime);
            if (!asked) return null;

            var filled = memory.WithEmbedding(embedding);
            var written = await Attempts.TryAsync(
                () => store.UpdateImportanceAndEmbeddingAsync(filled, lifetime), "記憶の埋め込みを保存できなかった", lifetime);
            return written ? filled : null;
        }

        async UniTask<MemoryEmbedding> EmbedAsync(MemoryRecord memory)
        {
            var result = await embedder.EmbedAsync(new[] { memory.Text }, lifetime);
            return new MemoryEmbedding(result.Vectors[0], embeddingModelName);
        }
    }
}
