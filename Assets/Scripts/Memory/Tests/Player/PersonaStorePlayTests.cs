using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using Hmcs.Memory.Sqlite;
using NUnit.Framework;
using UnityEngine;

namespace Hmcs.Memory.Tests.Player
{
    /// <summary>再生中と、ビルドしたプレイヤーの中で、画面を止めずに保存できることを確かめる。</summary>
    public sealed class PersonaStorePlayTests
    {
        const int WaitingFrames = 10;

        string folder;
        string databasePath;

        /// <summary>テストごとに、空のフォルダを用意する。</summary>
        [SetUp]
        public void SetUp()
        {
            folder = Path.Combine(Application.temporaryCachePath, "Hmcs.Memory.Tests", Guid.NewGuid().ToString("N"));
            databasePath = Path.Combine(folder, "memory.db");
            Directory.CreateDirectory(folder);
        }

        /// <summary>フォルダを、中身ごと消す。</summary>
        [TearDown]
        public void TearDown()
        {
            Directory.Delete(folder, true);
        }

        /// <summary>8 つの項目が、開き直しても同じ値で戻る。</summary>
        [Test]
        public async Task SaveAsync_AllFields_SurviveReopen()
        {
            var persona = CreatePersona();
            await using (var database = await OpenAsync()) await database.Personas.SaveAsync(persona, CancellationToken.None);

            await using var reopened = await OpenAsync();
            var loaded = await reopened.Personas.FindAsync(persona.Id, CancellationToken.None);

            Assert.That(loaded.Name, Is.EqualTo("ミナ"));
            Assert.That(loaded.Age, Is.EqualTo(20));
            Assert.That(loaded.Gender, Is.EqualTo(PersonaGender.Female));
            Assert.That(loaded.FirstPerson, Is.EqualTo("わたし"));
            Assert.That(loaded.InnateTraits, Is.EqualTo("物静か"));
            Assert.That(loaded.CurrentTraits, Is.EqualTo("星に興味がある"));
            Assert.That(loaded.Lifestyle, Is.EqualTo("8時に起きる"));
            Assert.That(loaded.CurrentGoal, Is.EqualTo("星座を覚える🌟\n絵を描く"));
        }

        /// <summary>書き込みを待たされている間もフレームが進み、占有が解けると保存が終わる。</summary>
        [Test]
        public async Task SaveAsync_WhileDatabaseIsLocked_KeepsFramesRunning()
        {
            var persona = CreatePersona();
            await using var database = await OpenAsync();
            await using var blocker = await DatabaseBlocker.BlockWritingAsync(databasePath);

            var saving = database.Personas.SaveAsync(persona, CancellationToken.None);
            await UniTask.DelayFrame(WaitingFrames);
            Assert.That(saving.Status, Is.EqualTo(UniTaskStatus.Pending));

            await blocker.DisposeAsync();
            await saving;
            Assert.That(await database.Personas.FindAsync(persona.Id, CancellationToken.None), Is.Not.Null);
        }

        /// <summary>占有が解けないまま待つ時間の上限を超えると、保存も一覧もエラーになる。</summary>
        [Test]
        public async Task AnyCall_LockedTooLong_Fails()
        {
            await using var writer = await OpenAsync();
            await using var reader = await OpenAsync();

            // NOTE: 一度も読んでいない接続は、読み取りより前の準備で失敗する。読み取りの失敗を見るため、先に読んでおく。
            await reader.Personas.ListAsync(CancellationToken.None);
            await using var blocker = await DatabaseBlocker.BlockEverythingAsync(databasePath);

            var (saveError, listError) = await UniTask.WhenAll(
                CatchAsync(writer.Personas.SaveAsync(CreatePersona(), CancellationToken.None)),
                CatchAsync(reader.Personas.ListAsync(CancellationToken.None).AsUniTask()));

            Assert.That(saveError, Is.InstanceOf<IOException>());
            Assert.That(listError, Is.InstanceOf<IOException>());
        }

        /// <summary>保存が書き込みを待たされている間は、閉じる処理も終わらない。</summary>
        [Test]
        public async Task DisposeAsync_WhileSaveIsWaiting_WaitsForSave()
        {
            var database = await OpenAsync();
            await using var blocker = await DatabaseBlocker.BlockWritingAsync(databasePath);

            var saving = database.Personas.SaveAsync(CreatePersona(), CancellationToken.None);
            var closing = database.DisposeAsync();
            await UniTask.DelayFrame(WaitingFrames);
            var statusWhileWaiting = closing.Status;
            await blocker.DisposeAsync();
            await saving;
            await closing;

            Assert.That(statusWhileWaiting, Is.EqualTo(UniTaskStatus.Pending));
        }

        /// <summary>前の保存を待っている間に取り消すと、その保存は行われず、取り消しとして終わる。</summary>
        [Test]
        public async Task SaveAsync_CanceledWhileQueued_SavesNothing()
        {
            var queued = CreatePersona();
            await using var database = await OpenAsync();
            await using var blocker = await DatabaseBlocker.BlockWritingAsync(databasePath);
            using var cancellation = new CancellationTokenSource();

            var first = database.Personas.SaveAsync(CreatePersona(), CancellationToken.None);
            var second = database.Personas.SaveAsync(queued, cancellation.Token);
            cancellation.Cancel();
            await blocker.DisposeAsync();
            await first;

            Assert.That(await second.SuppressCancellationThrow(), Is.True);
            Assert.That(await database.Personas.FindAsync(queued.Id, CancellationToken.None), Is.Null);
        }

        /// <summary>始まったあとに取り消しても、保存は最後まで行われ、成功として終わる。</summary>
        [Test]
        public async Task SaveAsync_CanceledAfterStart_StillSucceeds()
        {
            var persona = CreatePersona();
            await using var database = await OpenAsync();
            await using var blocker = await DatabaseBlocker.BlockWritingAsync(databasePath);
            using var cancellation = new CancellationTokenSource();

            var saving = database.Personas.SaveAsync(persona, cancellation.Token);
            await UniTask.DelayFrame(WaitingFrames);
            cancellation.Cancel();
            await blocker.DisposeAsync();

            // NOTE: Test Framework は、取り消しの例外で終わったテストを成功と数えるので、ここで値にして確かめる。
            var wasCanceled = await saving.SuppressCancellationThrow();
            Assert.That(wasCanceled, Is.False);
            Assert.That(await database.Personas.FindAsync(persona.Id, CancellationToken.None), Is.Not.Null);
        }

        static Persona CreatePersona()
        {
            return new Persona(
                Guid.NewGuid(),
                "ミナ",
                20,
                PersonaGender.Female,
                "わたし",
                "物静か",
                "星に興味がある",
                "8時に起きる",
                "星座を覚える🌟\n絵を描く");
        }

        /// <summary>処理が投げた例外を返す。成功したら null を返す。</summary>
        /// <param name="running">終わるのを待つ処理。</param>
        static async UniTask<Exception> CatchAsync(UniTask running)
        {
            try
            {
                await running;
                return null;
            }
            catch (Exception error)
            {
                return error;
            }
        }

        async UniTask<MemoryDatabase> OpenAsync()
        {
            return await MemoryDatabase.OpenAsync(databasePath, CancellationToken.None);
        }
    }
}
