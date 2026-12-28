using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using Cysharp.Threading.Tasks;
using Hmcs.Memory;
using Hmcs.Memory.Sqlite;
using Hmcs.Memory.Tests.Editor;
using NUnit.Framework;
using SQLite;
using UnityEngine;

namespace Hmcs.Remembering.Tests.Editor
{
    /// <summary>
    /// テスト 1 つぶんの、データベース、偽の AI と埋め込みのモデル、ペルソナ、記憶を足す部品、会話をまとめる部品、
    /// 関係をまとめる部品、内省する部品、目標を書き換える部品、考える部品、開発用のログ。
    /// </summary>
    internal sealed class MemorySandbox : IUniTaskAsyncDisposable
    {
        /// <summary>待つ長さの上限。</summary>
        static readonly TimeSpan WaitLimit = TimeSpan.FromSeconds(10);

        readonly TemporaryFolder folder = new TemporaryFolder();

        MemoryDatabase database;
        CancellationTokenSource lifetime;

        MemorySandbox()
        {
        }

        /// <summary>重要度とまとめを答える、偽の AI。</summary>
        internal FakeMemoryModel Model { get; } = new FakeMemoryModel();

        /// <summary>偽の埋め込みのモデル。</summary>
        internal FakeEmbeddingModel Embedder { get; } = new FakeEmbeddingModel();

        /// <summary>記憶を持つペルソナ。</summary>
        internal Persona Persona { get; } = PersonaSamples.Create();

        /// <summary>試す相手。開き直すたびに作り直す。</summary>
        internal MemoryKeeper Keeper { get; private set; }

        /// <summary>会話をまとめる部品。<see cref="StartMemorizer"/> で作り、開き直すとなくなる。</summary>
        internal ConversationMemorizer Memorizer { get; private set; }

        /// <summary>関係をまとめる部品。<see cref="StartRelationshipAsync"/> で作り、開き直すとなくなる。</summary>
        internal RelationshipKeeper Relationship { get; private set; }

        /// <summary>内省する部品。<see cref="StartReflector"/> で作り、開き直すとなくなる。</summary>
        internal Reflector Reflector { get; private set; }

        /// <summary>目標を書き換える部品。<see cref="StartReviserAsync"/> で作り、開き直すとなくなる。</summary>
        internal GoalReviser Reviser { get; private set; }

        /// <summary>行動の間に考える部品。<see cref="StartThinker"/> で作り、開き直すとなくなる。</summary>
        internal Thinker Thinker { get; private set; }

        /// <summary>考える部品が、間隔が明けるまで待つのに使う、偽の待ち。</summary>
        internal ManualDelay Delay { get; } = new ManualDelay();

        /// <summary>部品が使う時計の、今の時刻。</summary>
        internal DateTime Now { get; set; } = new DateTime(2026, 12, 16, 14, 0, 0);

        /// <summary>記憶の保存先。開き直すたびに変わる。</summary>
        internal IMemoryStore Store => database.Memories;

        /// <summary>目標の書き換えの記録の保存先。開き直すたびに変わる。</summary>
        internal IGoalRevisionStore GoalRevisions => database.GoalRevisions;

        /// <summary>発言の保存先。開き直すたびに変わる。</summary>
        internal IChatHistoryStore ChatHistory => database.ChatHistory;

        /// <summary><see cref="Keeper"/> が、記憶の文を保存したと知らせた回数。開き直しても数え続ける。</summary>
        internal int SavedCount { get; private set; }

        /// <summary>開発用のログに出た文。出た順に並ぶ。</summary>
        internal List<string> Logs { get; } = new List<string>();

        string DatabasePath => folder.File("memory.db");

        /// <summary>空のデータベースを開いて作り、ログを集め始める。</summary>
        internal static async UniTask<MemorySandbox> CreateAsync()
        {
            var sandbox = new MemorySandbox();
            Application.logMessageReceived += sandbox.CollectLog;
            await sandbox.OpenAsync();
            return sandbox;
        }

        /// <summary>条件が満たされるまで、フレームを進めて待つ。上限まで待っても満たされなければ、テストを失敗させる。</summary>
        /// <param name="condition">待つ条件。</param>
        internal static async UniTask UntilAsync(Func<bool> condition)
        {
            var waiting = Stopwatch.StartNew();
            while (waiting.Elapsed < WaitLimit && !condition()) await UniTask.Yield();

            Assert.That(condition(), Is.True, "待っているものが、動き出しませんでした。");
        }

        /// <summary>用意してあるペルソナの記憶を、作った時刻の順にすべて読む。</summary>
        internal UniTask<IReadOnlyList<MemoryRecord>> ReadMemoriesAsync()
        {
            return Store.ReadAsync(Persona.Id, CancellationToken.None);
        }

        /// <summary>まだ記憶にしていない発言の文を、話した順に読む。</summary>
        internal async UniTask<string[]> ReadUnsummarizedTextsAsync()
        {
            var utterances = await Store.ReadUnsummarizedUtterancesAsync(Persona.Id, CancellationToken.None);
            return utterances.Select(item => item.Utterance.Text).ToArray();
        }

        /// <summary>会話の記憶がまとめた発言の文を、話した順に読む。</summary>
        /// <param name="memory">会話の記憶。</param>
        internal async UniTask<string[]> ReadSummarizedTextsAsync(MemoryRecord memory)
        {
            var utterances = await Store.ReadSummarizedUtterancesAsync(memory, CancellationToken.None);
            return utterances.Select(item => item.Text).ToArray();
        }

        /// <summary>記憶を足す部品を通さずに、行動の観察を保存する。重要度と埋め込みは付けない。</summary>
        /// <param name="text">記憶の文。</param>
        /// <param name="created">作った時刻。</param>
        internal UniTask<MemoryRecord> SaveObservationAsync(string text, DateTime created)
        {
            return Store.AddAsync(
                new MemoryRecord(Persona.Id, MemoryKind.Observation, MemorySource.Action, text, created), CancellationToken.None);
        }

        /// <summary>記憶を足す部品を通さずに、重要度と、偽のモデルの埋め込みが付いた記憶を保存する。</summary>
        /// <param name="source">記憶の出どころ。</param>
        /// <param name="text">記憶の文。埋め込みは、この文から作る。</param>
        /// <param name="created">作った時刻。最後に使った時刻も、この時刻にする。</param>
        /// <param name="importance">重要度。</param>
        internal UniTask<MemoryRecord> SaveFilledAsync(MemorySource source, string text, DateTime created, int importance = 5)
        {
            var memory = new MemoryRecord(
                0, Persona.Id, MemoryKind.Observation, source, text, created, created, importance,
                new MemoryEmbedding(FakeEmbeddingModel.VectorOf(text), FakeEmbeddingModel.ModelName), null);
            return Store.AddAsync(memory, CancellationToken.None);
        }

        /// <summary>
        /// 記憶を足す部品を通さずに、重要度と、偽のモデルの埋め込みが付いた行動の観察を、件数ぶん保存する。
        /// 文は「行動 0」「行動 1」…、作った時刻は 12 月 15 日 0 時から 10 分ずつ後にする。
        /// </summary>
        /// <param name="count">保存する件数。</param>
        /// <param name="importance">どの観察にも付ける重要度。</param>
        /// <returns>保存した観察。作った時刻の古い順。</returns>
        internal async UniTask<IReadOnlyList<MemoryRecord>> SaveFilledObservationsAsync(int count, int importance)
        {
            var saved = new List<MemoryRecord>();
            for (var i = 0; i < count; i++)
            {
                var created = new DateTime(2026, 12, 15, 0, 0, 0).AddMinutes(i * 10);
                saved.Add(await SaveFilledAsync(MemorySource.Action, $"行動 {i}", created, importance));
            }

            return saved;
        }

        /// <summary>記憶を足す部品と内省する部品を通さずに、重要度と、偽のモデルの埋め込みが付いた内省の記憶を保存する。根拠は残さない。</summary>
        /// <param name="text">記憶の文。埋め込みは、この文から作る。</param>
        /// <param name="created">作った時刻。最後に使った時刻も、この時刻にする。</param>
        /// <param name="importance">重要度。</param>
        internal UniTask<MemoryRecord> SaveFilledReflectionAsync(string text, DateTime created, int importance = 5)
        {
            var memory = new MemoryRecord(
                0, Persona.Id, MemoryKind.Reflection, MemorySource.Reflection, text, created, created, importance,
                new MemoryEmbedding(FakeEmbeddingModel.VectorOf(text), FakeEmbeddingModel.ModelName), null);
            return Store.AddAsync(memory, CancellationToken.None);
        }

        /// <summary>記憶を足す部品を通さずに、重要度と、偽のモデルの埋め込みが付いた、行動の間の考えの記憶を保存する。</summary>
        /// <param name="text">記憶の文。埋め込みは、この文から作る。</param>
        /// <param name="created">作った時刻。最後に使った時刻も、この時刻にする。</param>
        /// <param name="importance">重要度。</param>
        internal UniTask<MemoryRecord> SaveFilledThoughtAsync(string text, DateTime created, int importance = 5)
        {
            var memory = new MemoryRecord(
                0, Persona.Id, MemoryKind.Thought, MemorySource.Action, text, created, created, importance,
                new MemoryEmbedding(FakeEmbeddingModel.VectorOf(text), FakeEmbeddingModel.ModelName), null);
            return Store.AddAsync(memory, CancellationToken.None);
        }

        /// <summary>記憶を足す部品と内省する部品を通さずに、重要度と埋め込みのない内省の記憶を保存する。根拠は残さない。</summary>
        /// <param name="text">記憶の文。</param>
        /// <param name="created">作った時刻。</param>
        internal UniTask<MemoryRecord> SaveReflectionAsync(string text, DateTime created)
        {
            return Store.AddAsync(
                new MemoryRecord(Persona.Id, MemoryKind.Reflection, MemorySource.Reflection, text, created), CancellationToken.None);
        }

        /// <summary>用意してあるペルソナの、まだ内省に数えていない観察の重要度の合計を読む。</summary>
        internal async UniTask<int> ReadUnreflectedSumAsync()
        {
            return (await Store.ReadUnreflectedAsync(Persona.Id, CancellationToken.None)).Sum;
        }

        /// <summary>利用者とキャラクターが、交互に話したことにして、発言を保存する。利用者から話し始める。</summary>
        /// <param name="lines">発言の文と時刻。話した順に並べる。</param>
        /// <returns>最後に保存した発言。</returns>
        internal async UniTask<ChatUtterance> TalkAsync(params (string Text, DateTime Time)[] lines)
        {
            ChatUtterance last = null;
            for (var i = 0; i < lines.Length; i++)
            {
                var speaker = i % 2 == 0 ? ChatSpeaker.User : ChatSpeaker.Character;
                last = new ChatUtterance(Persona.Id, speaker, lines[i].Text, lines[i].Time);
                await ChatHistory.AppendAsync(last, CancellationToken.None);
            }

            return last;
        }

        /// <summary>前の会話を区切ってから、キャラクターから話しかけたことにして、発言を保存し、まとめが終わるまで待つ。</summary>
        /// <param name="text">話しかけた文。</param>
        /// <param name="time">話しかけた時刻。</param>
        internal async UniTask SpeakAsync(string text, DateTime time)
        {
            await Memorizer.CloseOpenConversationAsync(CancellationToken.None);
            await AppendSpeechAsync(text, time);
            await SettleAsync();
        }

        /// <summary>前の会話を区切らずに、キャラクターから話しかけた発言を保存する。</summary>
        /// <param name="text">話しかけた文。</param>
        /// <param name="time">話しかけた時刻。</param>
        internal UniTask AppendSpeechAsync(string text, DateTime time)
        {
            return ChatHistory.AppendAsync(new ChatUtterance(Persona.Id, ChatSpeaker.Character, text, time), CancellationToken.None);
        }

        /// <summary>会話をまとめる部品を作って始め、起動のときの区切りとまとめが終わるまで待つ。</summary>
        internal async UniTask StartMemorizerAsync()
        {
            StartMemorizer();
            await SettleAsync();
        }

        /// <summary>会話をまとめる部品を作って始める。起動のときの区切りとまとめは、待たない。</summary>
        internal void StartMemorizer()
        {
            Memorizer = new ConversationMemorizer(Keeper, Store, Model, lifetime.Token);
            Memorizer.Start();
        }

        /// <summary>関係をまとめる部品を作って始め、起動のときの読み込みと、要るときのまとめが終わるまで待つ。</summary>
        internal async UniTask StartRelationshipAsync()
        {
            var retriever = new MemoryRetriever(Store, FakeEmbeddingModel.ModelName, () => Now);
            Relationship = new RelationshipKeeper(Keeper, Store, Model, Embedder, retriever, () => Now, lifetime.Token);
            Relationship.Start();
            await SettleAsync();
        }

        /// <summary>内省する部品を作って始め、起動のときに合計を見て、要るときの内省が終わるまで待つ。</summary>
        internal async UniTask StartReflectorAsync()
        {
            StartReflector();
            await SettleAsync();
        }

        /// <summary>内省する部品を作って始める。起動のときの内省は、待たない。</summary>
        internal void StartReflector()
        {
            var retriever = new MemoryRetriever(Store, FakeEmbeddingModel.ModelName, () => Now);
            Reflector = new Reflector(Keeper, Store, Model, Embedder, retriever, () => Now, lifetime.Token);
            Reflector.Start();
        }

        /// <summary>用意してあるペルソナを、ペルソナの保存先に保存してから、目標を書き換える部品を作る。</summary>
        internal async UniTask StartReviserAsync()
        {
            await database.Personas.SaveAsync(Keeper.Persona, CancellationToken.None);
            var retriever = new MemoryRetriever(Store, FakeEmbeddingModel.ModelName, () => Now);
            Reviser = new GoalReviser(Keeper, Store, GoalRevisions, Model, Embedder, retriever, () => Now);
        }

        /// <summary>行動の間に考える部品を作る。</summary>
        internal void StartThinker()
        {
            var retriever = new MemoryRetriever(Store, FakeEmbeddingModel.ModelName, () => Now);
            Thinker = new Thinker(Keeper, Model, Embedder, retriever, () => Now, Delay.WaitAsync);
        }

        /// <summary>記憶を足す部品が今持っているペルソナで、計画の日付の目標の書き換えを頼む。</summary>
        /// <param name="planDate">これから作る計画の日付。</param>
        /// <param name="cancellationToken">取り消しの合図。</param>
        internal UniTask<Persona> ReviseAsync(DateTime planDate, CancellationToken cancellationToken = default)
        {
            return Reviser.ReviseAsync(Keeper.Persona, planDate, cancellationToken);
        }

        /// <summary>ペルソナの保存先から、用意してあるペルソナを読む。</summary>
        internal UniTask<Persona> FindSavedPersonaAsync()
        {
            return database.Personas.FindAsync(Persona.Id, CancellationToken.None);
        }

        /// <summary>返事のあとの判断の答えを、会話をまとめる部品に渡し、区切りとまとめが終わるまで待つ。</summary>
        /// <param name="reply">判断した返事。</param>
        /// <param name="newConversationStarted">新しい会話が始まったという答えか。</param>
        /// <param name="conversationEnded">会話が終わったという答えか。</param>
        internal async UniTask JudgeAsync(ChatUtterance reply, bool newConversationStarted, bool conversationEnded)
        {
            Memorizer.NoteJudgement(reply, newConversationStarted, conversationEnded);
            await SettleAsync();
        }

        /// <summary>記憶を足す部品、会話をまとめる部品、関係をまとめる部品、内省する部品が、頼まれた仕事をすべて終えるまで待つ。</summary>
        internal async UniTask SettleAsync()
        {
            for (var round = 0; round < 3; round++)
            {
                await Keeper.WaitUntilIdleAsync();
                if (Memorizer != null) await Memorizer.WaitUntilIdleAsync();
                if (Relationship != null) await Relationship.WaitUntilIdleAsync();
                if (Reflector != null) await Reflector.WaitUntilIdleAsync();
            }
        }

        /// <summary>
        /// アプリを閉じて起動し直したときと同じ状態にする。記憶を足す部品も作り直し、会話をまとめる部品、関係をまとめる部品、
        /// 内省する部品、考える部品はなくなる。
        /// </summary>
        /// <param name="sqlWhileClosed">閉じている間に、別の接続から、渡した順に 1 つずつ実行する SQL の文。</param>
        internal async UniTask ReopenAsync(params string[] sqlWhileClosed)
        {
            await CloseAsync();
            foreach (var sql in sqlWhileClosed) await ExecuteAsync(sql);
            await OpenAsync();
        }

        /// <summary>ほかのツールと同じように、別の接続から SQL を実行する。</summary>
        /// <param name="sql">実行する SQL。</param>
        internal UniTask ExecuteAsync(string sql)
        {
            return UniTask.RunOnThreadPool(() =>
            {
                using var connection = new SQLiteConnection(DatabasePath);
                connection.Execute(sql);
            });
        }

        /// <summary>保存先に、記憶の行を足せないようにする。</summary>
        internal UniTask RefuseMemoryRowsAsync()
        {
            return ExecuteAsync("CREATE TRIGGER refuse BEFORE INSERT ON memories BEGIN SELECT RAISE(ABORT, 'refused'); END");
        }

        /// <summary>止めて、データベースを閉じ、ファイルを消す。ログを集めるのもやめる。</summary>
        public async UniTask DisposeAsync()
        {
            Application.logMessageReceived -= CollectLog;
            await CloseAsync();
            folder.Dispose();
        }

        async UniTask OpenAsync()
        {
            lifetime = new CancellationTokenSource();
            database = await MemoryDatabase.OpenAsync(DatabasePath, CancellationToken.None);
            Keeper = new MemoryKeeper(Persona, database.Memories, Model, Embedder, FakeEmbeddingModel.ModelName, lifetime.Token);
            Keeper.Saved += () => SavedCount++;
        }

        /// <summary>部品を止め、終わるのを待ってから、データベースを閉じる。</summary>
        async UniTask CloseAsync()
        {
            lifetime.Cancel();
            if (Memorizer != null) await Memorizer.WaitUntilIdleAsync();
            if (Relationship != null) await Relationship.WaitUntilIdleAsync();
            if (Reflector != null) await Reflector.WaitUntilIdleAsync();
            await Keeper.WaitUntilIdleAsync();
            Memorizer = null;
            Relationship = null;
            Reflector = null;
            Reviser = null;
            Thinker = null;
            await database.DisposeAsync();
            lifetime.Dispose();
        }

        void CollectLog(string condition, string stackTrace, LogType type)
        {
            Logs.Add(condition);
        }
    }
}
