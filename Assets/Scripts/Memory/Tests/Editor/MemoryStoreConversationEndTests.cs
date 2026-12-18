using System;
using System.Collections.Generic;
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
    /// <summary>会話の区切りの足し方と、まだ記憶にしていない発言と一緒に区切りを読むことを確かめる。</summary>
    public sealed class MemoryStoreConversationEndTests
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

        /// <summary>返事で会話が終わったなら、その返事に区切りが入る。</summary>
        [Test]
        public async Task AddConversationEndsAsync_ConversationEnded_EndsAtReply()
        {
            await SayTimesAsync(0, 1);

            await AddEndsAsync(Reply(1), newConversationStarted: false, conversationEnded: true);

            Assert.That(await ReadEndedTextsAsync(), Is.EqualTo(new[] { "1 分の返事" }));
        }

        /// <summary>新しい会話が始まったなら、返事より前のいちばん新しい利用者の発言の、1 つ前の発言に区切りが入る。</summary>
        [Test]
        public async Task AddConversationEndsAsync_NewConversationStarted_EndsBeforeLatestUserUtterance()
        {
            await SayTimesAsync(0, 1);

            await AddEndsAsync(Reply(1), newConversationStarted: true, conversationEnded: false);

            Assert.That(await ReadEndedTextsAsync(), Is.EqualTo(new[] { "0 分の返事" }));
        }

        /// <summary>新しい会話が始まり、その返事で終わったなら、2 つの区切りが入る。</summary>
        [Test]
        public async Task AddConversationEndsAsync_StartedAndEnded_AddsBothEnds()
        {
            await SayTimesAsync(0, 1);

            await AddEndsAsync(Reply(1), newConversationStarted: true, conversationEnded: true);

            Assert.That(await ReadEndedTextsAsync(), Is.EqualTo(new[] { "0 分の返事", "1 分の返事" }));
        }

        /// <summary>どちらでもなければ、区切りは入らない。</summary>
        [Test]
        public async Task AddConversationEndsAsync_Neither_AddsNothing()
        {
            await SayTimesAsync(0, 1);

            await AddEndsAsync(Reply(1), newConversationStarted: false, conversationEnded: false);

            Assert.That(await ReadEndedTextsAsync(), Is.Empty);
            Assert.That(await CountEndsAsync(), Is.Zero);
        }

        /// <summary>最初の利用者の発言から新しい会話が始まっても、その前に発言がなければ、区切りは入らない。</summary>
        [Test]
        public async Task AddConversationEndsAsync_NewConversationAtFirstUtterance_AddsNothing()
        {
            await SayTimesAsync(0);

            await AddEndsAsync(Reply(0), newConversationStarted: true, conversationEnded: false);

            Assert.That(await CountEndsAsync(), Is.Zero);
        }

        /// <summary>同じ区切りを 2 度足しても、区切りは 1 つである。</summary>
        [Test]
        public async Task AddConversationEndsAsync_SameEndTwice_KeepsOne()
        {
            await SayTimesAsync(0, 1);

            await AddEndsAsync(Reply(1), newConversationStarted: false, conversationEnded: true);
            await AddEndsAsync(Reply(1), newConversationStarted: false, conversationEnded: true);

            Assert.That(await CountEndsAsync(), Is.EqualTo(1));
        }

        /// <summary>保存されていない返事を渡すと、区切りは入らない。</summary>
        [Test]
        public async Task AddConversationEndsAsync_UnsavedReply_AddsNothing()
        {
            await SayTimesAsync(0, 1);

            await AddEndsAsync(
                Character(PersonaId, "1 分の返事", AtSecond(16, 14, 1, 30)), newConversationStarted: true, conversationEnded: true);

            Assert.That(await CountEndsAsync(), Is.Zero);
        }

        /// <summary>区切りを探すときは、そのキャラクターの発言だけを見る。ほかのキャラクターの発言には、区切りが入らない。</summary>
        [Test]
        public async Task AddConversationEndsAsync_OtherPersonaInBetween_LooksOnlyAtOwnUtterances()
        {
            await SayTimesAsync(0);
            await SayAsync(User(OtherId, "ほかの人への発言", AtSecond(16, 14, 0, 30)));
            await SayAsync(Character(OtherId, "1 分の返事", AtSecond(16, 14, 1, 5)));
            await SayAsync(User(PersonaId, "1 分の発言", AtSecond(16, 14, 1, 0)));
            await SayAsync(Character(PersonaId, "1 分の返事", AtSecond(16, 14, 1, 5)));

            await AddEndsAsync(Reply(1), newConversationStarted: true, conversationEnded: true);

            Assert.That(await ReadEndedTextsAsync(), Is.EqualTo(new[] { "0 分の返事", "1 分の返事" }));
            var others = await database.Memories.ReadUnsummarizedUtterancesAsync(OtherId, CancellationToken.None);
            Assert.That(others.Where(item => item.EndsConversation), Is.Empty);
        }

        /// <summary>区切りは、データベースを閉じて開き直しても残る。</summary>
        [Test]
        public async Task AddConversationEndsAsync_Reopened_KeepsEnds()
        {
            await SayTimesAsync(0, 1);
            await AddEndsAsync(Reply(1), newConversationStarted: false, conversationEnded: true);

            await database.DisposeAsync();
            database = await MemoryDatabase.OpenAsync(databasePath, CancellationToken.None);

            Assert.That(await ReadEndedTextsAsync(), Is.EqualTo(new[] { "1 分の返事" }));
        }

        /// <summary>返事がないか、利用者の発言を返事として渡すと、引数の誤りとして断る。</summary>
        [Test]
        public async Task AddConversationEndsAsync_NotReply_IsRefused()
        {
            await SayTimesAsync(0, 1);

            await AsyncAssert.ThrowsAsync<ArgumentNullException>(async () =>
                await AddEndsAsync(null, newConversationStarted: true, conversationEnded: true));
            await AsyncAssert.ThrowsAsync<ArgumentException>(async () =>
                await AddEndsAsync(User(PersonaId, "1 分の発言", AtSecond(16, 14, 1, 0)), true, true));
            Assert.That(await CountEndsAsync(), Is.Zero);
        }

        /// <summary>まだ記憶にしていない発言があれば、いちばん新しい発言で区切る。</summary>
        [Test]
        public async Task EndOpenConversationAsync_Unsummarized_EndsAtLatestUtterance()
        {
            await SayTimesAsync(0, 1);
            await SayAsync(User(PersonaId, "2 分の発言", AtSecond(16, 14, 2, 0)));

            await EndOpenAsync();

            Assert.That(await ReadEndedTextsAsync(), Is.EqualTo(new[] { "2 分の発言" }));
        }

        /// <summary>いちばん新しい発言がもう区切られていれば、区切りは増えない。</summary>
        [Test]
        public async Task EndOpenConversationAsync_AlreadyEnded_AddsNothing()
        {
            await SayTimesAsync(0, 1);
            await AddEndsAsync(Reply(1), newConversationStarted: false, conversationEnded: true);

            await EndOpenAsync();

            Assert.That(await CountEndsAsync(), Is.EqualTo(1));
        }

        /// <summary>発言がすべて記憶になっているか、発言がなければ、区切りは入らない。</summary>
        [Test]
        public async Task EndOpenConversationAsync_NothingUnsummarized_AddsNothing()
        {
            await EndOpenAsync();
            await SayTimesAsync(0, 1);
            var utterances = await database.Memories.ReadUnsummarizedUtterancesAsync(PersonaId, CancellationToken.None);
            await database.Memories.AddConversationAsync(
                Conversation(PersonaId, AtSecond(16, 14, 1, 5), utterances[0].Seq, utterances[utterances.Count - 1].Seq),
                CancellationToken.None);

            await EndOpenAsync();

            Assert.That(await CountEndsAsync(), Is.Zero);
        }

        /// <summary>区切りを探すときは、そのキャラクターの発言だけを見る。</summary>
        [Test]
        public async Task EndOpenConversationAsync_OtherPersonaLater_EndsAtOwnLatestUtterance()
        {
            await SayTimesAsync(0, 1);
            await SayAsync(User(OtherId, "ほかの人への発言", AtSecond(16, 14, 2, 0)));

            await EndOpenAsync();

            Assert.That(await ReadEndedTextsAsync(), Is.EqualTo(new[] { "1 分の返事" }));
        }

        /// <summary>12 月 16 日 14 時の、渡した分に、利用者が発言し、その 5 秒あとにキャラクターが返事をしたことにして、発言を保存する。</summary>
        /// <param name="minutes">発言した分。</param>
        async UniTask SayTimesAsync(params int[] minutes)
        {
            foreach (var minute in minutes)
            {
                await SayAsync(User(PersonaId, $"{minute} 分の発言", AtSecond(16, 14, minute, 0)));
                await SayAsync(Reply(minute));
            }
        }

        /// <summary>12 月 16 日 14 時の、渡した分の 5 秒に、キャラクターが返した返事を作る。</summary>
        /// <param name="minute">返事をした分。</param>
        static ChatUtterance Reply(int minute)
        {
            return Character(PersonaId, $"{minute} 分の返事", AtSecond(16, 14, minute, 5));
        }

        UniTask SayAsync(ChatUtterance utterance)
        {
            return database.ChatHistory.AppendAsync(utterance, CancellationToken.None);
        }

        UniTask AddEndsAsync(ChatUtterance reply, bool newConversationStarted, bool conversationEnded)
        {
            return database.Memories.AddConversationEndsAsync(
                reply, newConversationStarted, conversationEnded, CancellationToken.None);
        }

        UniTask EndOpenAsync()
        {
            return database.Memories.EndOpenConversationAsync(PersonaId, CancellationToken.None);
        }

        /// <summary>まだ記憶にしていない発言のうち、区切られている発言の文を、話した順に読む。</summary>
        async UniTask<IEnumerable<string>> ReadEndedTextsAsync()
        {
            var utterances = await database.Memories.ReadUnsummarizedUtterancesAsync(PersonaId, CancellationToken.None);
            return utterances.Where(item => item.EndsConversation).Select(item => item.Utterance.Text).ToArray();
        }

        /// <summary>ほかのツールと同じように、別の接続から、区切りの数を数える。</summary>
        UniTask<int> CountEndsAsync()
        {
            return UniTask.RunOnThreadPool(() =>
            {
                using var connection = new SQLiteConnection(databasePath);
                return connection.ExecuteScalar<int>("SELECT count(*) FROM conversation_ends");
            });
        }
    }
}
