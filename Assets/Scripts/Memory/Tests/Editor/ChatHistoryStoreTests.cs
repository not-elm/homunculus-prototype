using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using Hmcs.Memory.Sqlite;
using NUnit.Framework;
using SQLite;
using static Hmcs.Memory.Tests.Editor.ChatSamples;

namespace Hmcs.Memory.Tests.Editor
{
    /// <summary>発言を保存して読み戻せることと、読めない発言を「ない」にしないことを確かめる。</summary>
    public sealed class ChatHistoryStoreTests
    {
        static readonly Guid PersonaId = new Guid("0f8fad5b-d9cb-469f-a165-70867728950e");

        TemporaryFolder folder;
        string databasePath;
        MemoryDatabase database;

        /// <summary>テストごとに、空のデータベースを開く。</summary>
        [SetUp]
        public async Task SetUp()
        {
            folder = new TemporaryFolder();
            databasePath = folder.File("memory.db");
            database = await OpenAsync();
        }

        /// <summary>データベースを閉じて、フォルダを消す。</summary>
        [TearDown]
        public async Task TearDown()
        {
            await database.DisposeAsync();
            folder.Dispose();
        }

        /// <summary>キャラクター、話し手、絵文字と改行のある文、秒までの時刻が、開き直しても同じ値で戻る。</summary>
        [Test]
        public async Task AppendAsync_Utterances_SurviveReopen()
        {
            var utterances = new[]
            {
                User(PersonaId, "おはよう🌟\nよく眠れた？", AtSecond(13, 10, 0, 5)),
                Character(PersonaId, "It's \"fine\"; --", AtSecond(13, 23, 59, 59))
            };

            foreach (var utterance in utterances) await AppendAsync(utterance);
            await database.DisposeAsync();
            database = await OpenAsync();

            Assert.That(ToTuples(await ReadLatestAsync(10)), Is.EqualTo(ToTuples(utterances)));
        }

        /// <summary>新しいほうから数を指定して読むと、その数だけが、古い順に返る。</summary>
        [Test]
        public async Task ReadLatestAsync_FewerThanStored_ReturnsNewestInAppendOrder()
        {
            await AppendTextsAsync(PersonaId, "1", "2", "3", "4", "5");

            Assert.That(await ReadTextsAsync(3), Is.EqualTo(new[] { "3", "4", "5" }));
            Assert.That(await ReadTextsAsync(1), Is.EqualTo(new[] { "5" }));
        }

        /// <summary>保存されている数より多く頼むと、あるだけが返る。</summary>
        [Test]
        public async Task ReadLatestAsync_MoreThanStored_ReturnsAll()
        {
            await AppendTextsAsync(PersonaId, "1", "2");

            Assert.That(await ReadTextsAsync(40), Is.EqualTo(new[] { "1", "2" }));
        }

        /// <summary>時刻が前後していても、時刻の順ではなく、足した順に返る。</summary>
        [Test]
        public async Task ReadLatestAsync_TimesOutOfOrder_KeepsAppendOrder()
        {
            await AppendAsync(User(PersonaId, "あと", AtSecond(13, 10, 5, 0)));
            await AppendAsync(Character(PersonaId, "さき", AtSecond(13, 10, 0, 0)));

            Assert.That(await ReadTextsAsync(10), Is.EqualTo(new[] { "あと", "さき" }));
        }

        /// <summary>ほかのキャラクターの発言は混ざらない。</summary>
        [Test]
        public async Task ReadLatestAsync_OtherPersona_IsNotMixed()
        {
            var otherId = Guid.NewGuid();
            await AppendTextsAsync(PersonaId, "A1");
            await AppendTextsAsync(otherId, "B1");
            await AppendTextsAsync(PersonaId, "A2");
            await AppendTextsAsync(otherId, "B2");

            var others = await database.ChatHistory.ReadLatestAsync(otherId, 1, CancellationToken.None);

            Assert.That(await ReadTextsAsync(10), Is.EqualTo(new[] { "A1", "A2" }));
            Assert.That(ToTuples(others).Select(utterance => utterance.Text), Is.EqualTo(new[] { "B2" }));
            Assert.That(others.Single().PersonaId, Is.EqualTo(otherId));
        }

        /// <summary>発言が 1 つもなければ、エラーではなく空になる。</summary>
        [Test]
        public async Task ReadLatestAsync_NoUtterance_ReturnsEmpty()
        {
            Assert.That(await ReadLatestAsync(10), Is.Empty);
        }

        /// <summary>話し手や時刻が読めない発言があると、飛ばさずに、読めなかったと分かるエラーになる。</summary>
        /// <param name="column">書き換える列の名前。</param>
        /// <param name="value">発言として読めない値。</param>
        [TestCase("speaker", "robot")]
        [TestCase("time", "昼ごろ")]
        [TestCase("time", "2026-12-13T09:00")]
        [TestCase("text", "　")]
        public async Task ReadLatestAsync_BrokenRow_Fails(string column, string value)
        {
            await AppendTextsAsync(PersonaId, "1", "2", "3");
            await ExecuteIgnoringChecksAsync($"UPDATE chat_utterances SET {column} = ? WHERE text = '2'", value);

            await AsyncAssert.ThrowsAsync<IOException>(async () => await ReadLatestAsync(10));
        }

        /// <summary>読む数が 1 より小さい頼みは断る。</summary>
        /// <param name="count">1 より小さい、読む数。</param>
        [TestCase(0)]
        [TestCase(-1)]
        public async Task ReadLatestAsync_CountLessThanOne_IsRejected(int count)
        {
            var error = await AsyncAssert.ThrowsAsync<ArgumentOutOfRangeException>(async () => await ReadLatestAsync(count));

            Assert.That(error.ParamName, Is.EqualTo("count"));
        }

        /// <summary>null の発言は断る。</summary>
        [Test]
        public async Task AppendAsync_Null_IsRejected()
        {
            await AsyncAssert.ThrowsAsync<ArgumentNullException>(() => AppendAsync(null));
        }

        /// <summary>メインスレッドの外からの呼び出しは断り、保存もしない。</summary>
        [Test]
        public async Task AnyCall_OutsideMainThread_IsRefused()
        {
            var utterance = User(PersonaId, "おはよう", AtSecond(13, 10, 0, 0));

            await UniTask.RunOnThreadPool(
                () => AsyncAssert.ThrowsAsync<InvalidOperationException>(() => AppendAsync(utterance)));
            await UniTask.RunOnThreadPool(
                () => AsyncAssert.ThrowsAsync<InvalidOperationException>(async () => await ReadLatestAsync(10)));

            Assert.That(await ReadLatestAsync(10), Is.Empty);
        }

        /// <summary>取り消し済みなら、取り消しとして終わり、保存もしない。</summary>
        [Test]
        public async Task AnyCall_AlreadyCanceled_EndsAsCanceled()
        {
            var canceled = new CancellationToken(true);
            var utterance = User(PersonaId, "おはよう", AtSecond(13, 10, 0, 0));

            await AsyncAssert.ThrowsAsync<OperationCanceledException>(
                () => database.ChatHistory.AppendAsync(utterance, canceled));
            await AsyncAssert.ThrowsAsync<OperationCanceledException>(
                async () => await database.ChatHistory.ReadLatestAsync(PersonaId, 10, canceled));

            Assert.That(await ReadLatestAsync(10), Is.Empty);
        }

        /// <summary>データベースを閉じたあとの呼び出しは断る。</summary>
        [Test]
        public async Task AnyCall_AfterDispose_IsRefused()
        {
            await database.DisposeAsync();

            await AsyncAssert.ThrowsAsync<ObjectDisposedException>(
                () => AppendAsync(User(PersonaId, "おはよう", AtSecond(13, 10, 0, 0))));
            await AsyncAssert.ThrowsAsync<ObjectDisposedException>(async () => await ReadLatestAsync(10));
        }

        async UniTask<MemoryDatabase> OpenAsync()
        {
            return await MemoryDatabase.OpenAsync(databasePath, CancellationToken.None);
        }

        UniTask AppendAsync(ChatUtterance utterance)
        {
            return database.ChatHistory.AppendAsync(utterance, CancellationToken.None);
        }

        async UniTask AppendTextsAsync(Guid personaId, params string[] texts)
        {
            foreach (var text in texts) await AppendAsync(User(personaId, text, AtSecond(13, 10, 0, 0)));
        }

        UniTask<IReadOnlyList<ChatUtterance>> ReadLatestAsync(int count)
        {
            return database.ChatHistory.ReadLatestAsync(PersonaId, count, CancellationToken.None);
        }

        async UniTask<string[]> ReadTextsAsync(int count)
        {
            return (await ReadLatestAsync(count)).Select(utterance => utterance.Text).ToArray();
        }

        /// <summary>ほかのツールと同じように、別の接続から、表の値の決まりを外して SQL を実行する。</summary>
        /// <param name="sql">実行する SQL。値を入れる所は「?」にする。</param>
        /// <param name="arguments">「?」に入れる値。</param>
        UniTask ExecuteIgnoringChecksAsync(string sql, params object[] arguments)
        {
            return UniTask.RunOnThreadPool(() =>
            {
                using var connection = new SQLiteConnection(databasePath);
                connection.Execute("PRAGMA ignore_check_constraints = ON");
                connection.Execute(sql, arguments);
            });
        }
    }
}
