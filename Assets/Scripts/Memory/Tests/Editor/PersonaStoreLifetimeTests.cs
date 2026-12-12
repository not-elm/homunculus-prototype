using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using NUnit.Framework;

namespace Hmcs.Memory.Tests.Editor
{
    /// <summary>取り消しと、閉じる前後の呼び出しを確かめる。</summary>
    public sealed class PersonaStoreLifetimeTests
    {
        TemporaryFolder folder;
        string databasePath;

        static CancellationToken Canceled => new CancellationToken(true);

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

        /// <summary>取り消し済みなら、開かず、ファイルも作らない。</summary>
        [Test]
        public async Task OpenAsync_AlreadyCanceled_CreatesNothing()
        {
            await AsyncAssert.ThrowsAsync<OperationCanceledException>(
                async () => await PersonaStore.OpenAsync(databasePath, Canceled));

            Assert.That(File.Exists(databasePath), Is.False);
        }

        /// <summary>取り消し済みなら、保存しない。</summary>
        [Test]
        public async Task SaveAsync_AlreadyCanceled_SavesNothing()
        {
            await using var store = await OpenAsync();

            await AsyncAssert.ThrowsAsync<OperationCanceledException>(
                () => store.SaveAsync(PersonaSamples.Create(), Canceled));

            Assert.That(await store.ListAsync(CancellationToken.None), Is.Empty);
        }

        /// <summary>取り消し済みなら、読み込みも一覧も、取り消しで終わる。</summary>
        [Test]
        public async Task Reading_AlreadyCanceled_EndsAsCanceled()
        {
            await using var store = await OpenAsync();

            await AsyncAssert.ThrowsAsync<OperationCanceledException>(
                async () => await store.FindAsync(Guid.NewGuid(), Canceled));
            await AsyncAssert.ThrowsAsync<OperationCanceledException>(
                async () => await store.ListAsync(Canceled));
        }

        /// <summary>取り消しを頼んでいなければ、どの処理も、取り消しとしては終わらない。</summary>
        /// <remarks>Test Framework は、取り消しの例外で終わったテストを成功と数えるので、ほかのテストでは見つからない。</remarks>
        [Test]
        public async Task EveryCall_NotCanceled_DoesNotEndAsCanceled()
        {
            var persona = PersonaSamples.Create();
            var none = CancellationToken.None;
            var (openCanceled, store) = await PersonaStore.OpenAsync(databasePath, none).SuppressCancellationThrow();
            Assert.That(openCanceled, Is.False);

            Assert.That(await store.SaveAsync(persona, none).SuppressCancellationThrow(), Is.False);
            Assert.That((await store.FindAsync(persona.Id, none).SuppressCancellationThrow()).IsCanceled, Is.False);
            Assert.That((await store.FindAsync(Guid.NewGuid(), none).SuppressCancellationThrow()).IsCanceled, Is.False);
            Assert.That((await store.ListAsync(none).SuppressCancellationThrow()).IsCanceled, Is.False);
            Assert.That(await store.DisposeAsync().SuppressCancellationThrow(), Is.False);
        }

        /// <summary>保存の終わりを待たずに閉じても、頼んだ保存はすべて残る。</summary>
        [Test]
        public async Task DisposeAsync_WhileSaving_FinishesEverySave()
        {
            var store = await OpenAsync();
            var saving = UniTask.WhenAll(Enumerable.Range(0, 10).Select(
                _ => store.SaveAsync(PersonaSamples.Create(), CancellationToken.None)));

            await store.DisposeAsync();
            await saving;

            await using var reopened = await OpenAsync();
            Assert.That((await reopened.ListAsync(CancellationToken.None)).Count, Is.EqualTo(10));
        }

        /// <summary>閉じたあとの呼び出しは、閉じていると分かるエラーになり、データベースを開き直さない。</summary>
        [Test]
        public async Task AnyCall_AfterDispose_IsRefused()
        {
            var store = await OpenAsync();
            await store.DisposeAsync();

            await AsyncAssert.ThrowsAsync<ObjectDisposedException>(
                () => store.SaveAsync(PersonaSamples.Create(), CancellationToken.None));
            await AsyncAssert.ThrowsAsync<ObjectDisposedException>(
                async () => await store.FindAsync(Guid.NewGuid(), CancellationToken.None));
            await AsyncAssert.ThrowsAsync<ObjectDisposedException>(
                async () => await store.ListAsync(CancellationToken.None));
            Assert.DoesNotThrow(() => File.Move(databasePath, folder.File("moved.db")), "ファイルが開き直されています。");
        }

        async UniTask<PersonaStore> OpenAsync()
        {
            return await PersonaStore.OpenAsync(databasePath, CancellationToken.None);
        }
    }
}
