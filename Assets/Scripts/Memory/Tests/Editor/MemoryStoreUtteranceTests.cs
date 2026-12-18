using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using Hmcs.Memory.Sqlite;
using Hmcs.Remembering;
using NUnit.Framework;
using SQLite;
using static Hmcs.Memory.Tests.Editor.ChatSamples;
using static Hmcs.Memory.Tests.Editor.MemorySamples;

namespace Hmcs.Memory.Tests.Editor
{
    /// <summary>まだ記憶にしていない発言の読み方と、会話の記憶を足すことと、まとめた発言をたどることを確かめる。</summary>
    public sealed class MemoryStoreUtteranceTests
    {
        static readonly Guid PersonaId = new Guid("0f8fad5b-d9cb-469f-a165-70867728950e");
        static readonly Guid OtherId = new Guid("7c9e6679-7425-40de-944b-e07fc1f90ae7");

        TemporaryFolder folder;
        string databasePath;
        MemoryDatabase database;

        /// <summary>テストごとに、空のデータベースを開く。</summary>
        [SetUp]
        public async Task SetUp()
        {
            folder = new TemporaryFolder();
            databasePath = folder.File("memory.db");
            database = await MemoryDatabase.OpenAsync(databasePath, CancellationToken.None);
        }

        /// <summary>データベースを閉じて、フォルダを消す。</summary>
        [TearDown]
        public async Task TearDown()
        {
            await database.DisposeAsync();
            folder.Dispose();
        }

        /// <summary>まだ何もまとめていなければ、そのキャラクターの発言がすべて、番号付きで、話した順に返る。</summary>
        [Test]
        public async Task ReadUnsummarizedUtterancesAsync_NothingSummarized_ReturnsAllInOrder()
        {
            await SayAsync(User(PersonaId, "こんにちは🌟", AtSecond(16, 14, 0, 5)));
            await SayAsync(User(OtherId, "ほかの人への発言", AtSecond(16, 14, 0, 6)));
            await SayAsync(Character(PersonaId, "こんにちは。\n星の話をしよう。", AtSecond(16, 14, 0, 9)));

            var utterances = await ReadUnsummarizedAsync();

            Assert.That(ToTuples(utterances.Select(item => item.Utterance)), Is.EqualTo(ToTuples(new[]
            {
                User(PersonaId, "こんにちは🌟", AtSecond(16, 14, 0, 5)),
                Character(PersonaId, "こんにちは。\n星の話をしよう。", AtSecond(16, 14, 0, 9))
            })));
            Assert.That(utterances[0].Seq, Is.LessThan(utterances[1].Seq));
        }

        /// <summary>会話の記憶を足すと、まとめた発言は、まだ記憶にしていない発言から外れ、その後ろの発言だけが残る。</summary>
        [Test]
        public async Task AddConversationAsync_RemovesSummarizedUtterancesFromUnsummarized()
        {
            await SayTimesAsync(14, 0, 1, 2, 3);
            var before = await ReadUnsummarizedAsync();

            await AddConversationAsync(Conversation(PersonaId, AtSecond(16, 14, 3, 0), before[0].Seq, before[2].Seq));
            await SayAsync(User(PersonaId, "また来たよ", AtSecond(16, 14, 20, 0)));

            var after = await ReadUnsummarizedAsync();
            Assert.That(after.Select(item => item.Utterance.Text), Is.EqualTo(new[] { "3 分の返事", "また来たよ" }));
        }

        /// <summary>会話の記憶を足しても、ほかのキャラクターの、まだ記憶にしていない発言は変わらない。</summary>
        [Test]
        public async Task AddConversationAsync_OtherPersona_IsUnchanged()
        {
            await SayAsync(User(OtherId, "ほかの人への発言", AtSecond(16, 13, 0, 0)));
            await SayTimesAsync(14, 0, 1);
            var mine = await ReadUnsummarizedAsync();

            await AddConversationAsync(Conversation(PersonaId, AtSecond(16, 14, 1, 0), mine[0].Seq, mine[1].Seq));

            var others = await database.Memories.ReadUnsummarizedUtterancesAsync(OtherId, CancellationToken.None);
            Assert.That(others.Select(item => item.Utterance.Text), Is.EqualTo(new[] { "ほかの人への発言" }));
        }

        /// <summary>4 つの発言からなる会話の観察がまとめた発言を読むと、その 4 つが、話した順に返る。</summary>
        [Test]
        public async Task ReadSummarizedUtterancesAsync_ReturnsUtterancesOfConversation()
        {
            await SayTimesAsync(14, 0, 1, 2, 3);
            await SayAsync(User(OtherId, "ほかの人への発言", AtSecond(16, 14, 2, 30)));
            await SayTimesAsync(14, 30);
            var utterances = await ReadUnsummarizedAsync();

            var added = await AddConversationAsync(Conversation(PersonaId, AtSecond(16, 14, 3, 0), utterances[0].Seq, utterances[3].Seq));
            var summarized = await database.Memories.ReadSummarizedUtterancesAsync(added, CancellationToken.None);

            Assert.That(
                ToTuples(summarized),
                Is.EqualTo(ToTuples(utterances.Take(4).Select(item => item.Utterance))));
        }

        /// <summary>会話の記憶は、まとめた発言の範囲を保ったまま、記憶として読み戻せる。</summary>
        [Test]
        public async Task AddConversationAsync_Memory_IsReadBackWithRange()
        {
            await SayTimesAsync(14, 0, 5);
            var utterances = await ReadUnsummarizedAsync();

            var added = await AddConversationAsync(Conversation(PersonaId, AtSecond(16, 14, 5, 0), utterances[0].Seq, utterances[1].Seq));

            var memory = (await database.Memories.ReadAsync(PersonaId, CancellationToken.None)).Single();
            Assert.That(memory.Seq, Is.EqualTo(added.Seq));
            Assert.That(
                (memory.Source, memory.Created, memory.Utterances.First, memory.Utterances.Last),
                Is.EqualTo((MemorySource.Conversation, AtSecond(16, 14, 5, 0), utterances[0].Seq, utterances[1].Seq)));
        }

        /// <summary>印を書けなければ、会話の記憶の行も残らない。</summary>
        [Test]
        public async Task AddConversationAsync_MarkCannotBeWritten_SavesNothing()
        {
            await SayTimesAsync(14, 0, 1);
            var utterances = await ReadUnsummarizedAsync();
            await ExecuteAsync("DROP TABLE memory_chat_marks");

            await AsyncAssert.ThrowsAsync<IOException>(async () =>
                await AddConversationAsync(Conversation(PersonaId, AtSecond(16, 14, 1, 0), utterances[0].Seq, utterances[1].Seq)));

            Assert.That(await database.Memories.ReadAsync(PersonaId, CancellationToken.None), Is.Empty);
        }

        /// <summary>発言の範囲を持たない記憶は、会話の記憶として足せない。</summary>
        [Test]
        public async Task AddConversationAsync_WithoutRange_IsRefused()
        {
            await AsyncAssert.ThrowsAsync<ArgumentException>(async () =>
                await AddConversationAsync(Observation(PersonaId, AtSecond(16, 14, 1, 0))));
            await AsyncAssert.ThrowsAsync<ArgumentNullException>(async () => await AddConversationAsync(null));
        }

        /// <summary>行動の記憶から、まとめた発言はたどれない。</summary>
        [Test]
        public async Task ReadSummarizedUtterancesAsync_ActionMemory_IsRefused()
        {
            var added = await database.Memories.AddAsync(Observation(PersonaId, AtSecond(16, 9, 0, 0)), CancellationToken.None);

            await AsyncAssert.ThrowsAsync<ArgumentException>(async () =>
                await database.Memories.ReadSummarizedUtterancesAsync(added, CancellationToken.None));
        }

        /// <summary>12 月 16 日の、渡した時の、渡した分に、利用者とキャラクターが交互に話したことにして、発言を保存する。</summary>
        /// <param name="hour">時。</param>
        /// <param name="minutes">発言した分。</param>
        async UniTask SayTimesAsync(int hour, params int[] minutes)
        {
            for (var i = 0; i < minutes.Length; i++)
            {
                var time = AtSecond(16, hour, minutes[i], 0);
                await SayAsync(i % 2 == 0 ? User(PersonaId, $"{minutes[i]} 分の発言", time) : Character(PersonaId, $"{minutes[i]} 分の返事", time));
            }
        }

        UniTask SayAsync(ChatUtterance utterance)
        {
            return database.ChatHistory.AppendAsync(utterance, CancellationToken.None);
        }

        UniTask<IReadOnlyList<NumberedUtterance>> ReadUnsummarizedAsync()
        {
            return database.Memories.ReadUnsummarizedUtterancesAsync(PersonaId, CancellationToken.None);
        }

        UniTask<MemoryRecord> AddConversationAsync(MemoryRecord memory)
        {
            return database.Memories.AddConversationAsync(memory, CancellationToken.None);
        }

        /// <summary>ほかのツールと同じように、別の接続から SQL を実行する。</summary>
        /// <param name="sql">実行する SQL。</param>
        UniTask ExecuteAsync(string sql)
        {
            return UniTask.RunOnThreadPool(() =>
            {
                using var connection = new SQLiteConnection(databasePath);
                connection.Execute(sql);
            });
        }
    }
}
