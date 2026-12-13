using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using Hmcs.Memory.Sqlite;
using NUnit.Framework;

namespace Hmcs.Memory.Tests.Editor
{
    /// <summary>メインスレッドの外からの呼び出しが、何も変えずに断られることを確かめる。</summary>
    public sealed class MemoryDatabaseThreadTests
    {
        TemporaryFolder folder;
        string databasePath;

        /// <summary>テストごとに、空のフォルダを用意する。</summary>
        [SetUp]
        public void SetUp()
        {
            folder = new TemporaryFolder();
            databasePath = folder.File("memory.db");
        }

        /// <summary>フォルダを消す。</summary>
        [TearDown]
        public void TearDown()
        {
            folder.Dispose();
        }

        /// <summary>エラーになった保存は、行われていない。</summary>
        [Test]
        public async Task SaveAsync_OutsideMainThread_SavesNothing()
        {
            await using var database = await OpenAsync();

            await AssertRefusedOutsideMainThreadAsync(
                () => database.Personas.SaveAsync(PersonaSamples.Create(), CancellationToken.None));

            Assert.That(await database.Personas.ListAsync(CancellationToken.None), Is.Empty);
        }

        /// <summary>エラーになったら、ファイルを作っていない。</summary>
        [Test]
        public async Task OpenAsync_OutsideMainThread_CreatesNothing()
        {
            await AssertRefusedOutsideMainThreadAsync(
                async () => await MemoryDatabase.OpenAsync(databasePath, CancellationToken.None));

            Assert.That(File.Exists(databasePath), Is.False);
        }

        /// <summary>どの呼び出しを断ったあとも、メインスレッドからは使える。閉じる処理も始まっていない。</summary>
        [Test]
        public async Task AnyCall_AfterRefusedCalls_Succeeds()
        {
            var none = CancellationToken.None;
            var persona = PersonaSamples.Create();
            await using var database = await OpenAsync();
            var store = database.Personas;

            await AssertRefusedOutsideMainThreadAsync(() => store.SaveAsync(PersonaSamples.Create(), none));
            await AssertRefusedOutsideMainThreadAsync(async () => await store.FindAsync(persona.Id, none));
            await AssertRefusedOutsideMainThreadAsync(async () => await store.ListAsync(none));
            await AssertRefusedOutsideMainThreadAsync(database.DisposeAsync);

            await store.SaveAsync(persona, none);
            Assert.That((await store.ListAsync(none)).Select(saved => saved.Id), Is.EqualTo(new[] { persona.Id }));
        }

        static async UniTask AssertRefusedOutsideMainThreadAsync(Func<UniTask> action)
        {
            await UniTask.RunOnThreadPool(() => AsyncAssert.ThrowsAsync<InvalidOperationException>(action));
        }

        async UniTask<MemoryDatabase> OpenAsync()
        {
            return await MemoryDatabase.OpenAsync(databasePath, CancellationToken.None);
        }
    }
}
