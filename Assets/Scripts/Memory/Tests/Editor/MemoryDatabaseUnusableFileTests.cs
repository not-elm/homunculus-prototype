using System;
using System.IO;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using Hmcs.Memory.Sqlite;
using NUnit.Framework;
using SQLite;

namespace Hmcs.Memory.Tests.Editor
{
    /// <summary>使えないファイルを開こうとしたとき、エラーになり、ファイルを壊さないことを確かめる。</summary>
    public sealed class MemoryDatabaseUnusableFileTests
    {
        const int PageSize = 4096;
        const byte Garbage = 0xFF;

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

        /// <summary>新しい版のアプリが作ったデータベースは、版が新しいと分かるエラーで断り、中身を変えない。</summary>
        [Test]
        public async Task OpenAsync_NewerVersion_IsRefusedAndUnchanged()
        {
            await CreateDatabaseAsync(99);
            var before = File.ReadAllBytes(databasePath);

            await AsyncAssert.ThrowsAsync<NotSupportedException>(OpenAsync);

            AssertUnchangedAndReleased(before);
        }

        /// <summary>版の番号が負のデータベースは、開けないと分かるエラーにし、中身を変えない。</summary>
        [Test]
        public async Task OpenAsync_NegativeVersion_FailsAndLeavesFileUnchanged()
        {
            await CreateDatabaseAsync(-1);
            var before = File.ReadAllBytes(databasePath);

            await AsyncAssert.ThrowsAsync<IOException>(OpenAsync);

            AssertUnchangedAndReleased(before);
        }

        /// <summary>データベースではないファイルは、開けないと分かるエラーにし、中身を変えない。</summary>
        [Test]
        public async Task OpenAsync_NotDatabase_FailsAndLeavesFileUnchanged()
        {
            var before = Encoding.UTF8.GetBytes(new string('x', 4096));
            File.WriteAllBytes(databasePath, before);

            var error = await AsyncAssert.ThrowsAsync<IOException>(OpenAsync);

            Assert.That(error.InnerException, Is.InstanceOf<SQLiteException>());
            AssertUnchangedAndReleased(before);
        }

        /// <summary>フォルダがなくてファイルを作れないときも、開けないと分かるエラーにする。</summary>
        [Test]
        public async Task OpenAsync_MissingFolder_Fails()
        {
            databasePath = folder.File(Path.Combine("missing", "memory.db"));

            await AsyncAssert.ThrowsAsync<IOException>(OpenAsync);
        }

        /// <summary>途中が壊れたデータベースでは、読み込みも一覧も、「ない」ではなくエラーになる。</summary>
        [Test]
        public async Task Reading_BrokenPages_Fails()
        {
            var persona = PersonaSamples.Create();
            await using (var database = await MemoryDatabase.OpenAsync(databasePath, CancellationToken.None))
            {
                await database.Personas.SaveAsync(persona, CancellationToken.None);
            }

            BreakAllButFirstPage();

            await using var broken = await MemoryDatabase.OpenAsync(databasePath, CancellationToken.None);
            await AsyncAssert.ThrowsAsync<IOException>(
                async () => await broken.Personas.FindAsync(persona.Id, CancellationToken.None));
            await AsyncAssert.ThrowsAsync<IOException>(
                async () => await broken.Personas.ListAsync(CancellationToken.None));
        }

        /// <summary>名前が決まりに合わない行は、引数の誤りではなく、読めなかったと分かるエラーになる。</summary>
        /// <remarks>タブだけの名前は、SQLite の trim が取り除かないので、表の CHECK を通る。</remarks>
        [Test]
        public async Task Reading_BlankNameInRow_Fails()
        {
            var persona = PersonaSamples.Create();
            await using var database = await MemoryDatabase.OpenAsync(databasePath, CancellationToken.None);
            await database.Personas.SaveAsync(persona, CancellationToken.None);
            await UniTask.RunOnThreadPool(() => RewriteRow("UPDATE personas SET name = ?", "\t"));

            var findError = await AsyncAssert.ThrowsAsync<IOException>(
                async () => await database.Personas.FindAsync(persona.Id, CancellationToken.None));
            var listError = await AsyncAssert.ThrowsAsync<IOException>(
                async () => await database.Personas.ListAsync(CancellationToken.None));

            Assert.That(findError.InnerException, Is.InstanceOf<ArgumentException>());
            Assert.That(listError.InnerException, Is.InstanceOf<ArgumentException>());
        }

        /// <summary>ID の形が崩れた行があると、一覧は、読めなかったと分かるエラーになる。</summary>
        [Test]
        public async Task ListAsync_BrokenIdInRow_Fails()
        {
            await using var database = await MemoryDatabase.OpenAsync(databasePath, CancellationToken.None);
            await database.Personas.SaveAsync(PersonaSamples.Create(), CancellationToken.None);
            await UniTask.RunOnThreadPool(() => RewriteRow("UPDATE personas SET id = ?", "broken"));

            var error = await AsyncAssert.ThrowsAsync<IOException>(
                async () => await database.Personas.ListAsync(CancellationToken.None));

            Assert.That(error.InnerException, Is.InstanceOf<FormatException>());
        }

        async UniTask CreateDatabaseAsync(int version)
        {
            await (await MemoryDatabase.OpenAsync(databasePath, CancellationToken.None)).DisposeAsync();
            await UniTask.RunOnThreadPool(() => WriteVersion(version));
        }

        void WriteVersion(int version)
        {
            using var connection = new SQLiteConnection(databasePath);
            connection.Execute($"PRAGMA user_version = {version}");
        }

        /// <summary>ほかのツールと同じように、別の接続から行を書き換える。</summary>
        /// <param name="sql">実行する SQL。値を入れる所は「?」にする。</param>
        /// <param name="value">「?」に入れる値。</param>
        void RewriteRow(string sql, string value)
        {
            using var connection = new SQLiteConnection(databasePath);
            connection.Execute(sql, value);
        }

        /// <summary>表の形と版が入った 1 ページ目だけを残し、行の入ったページを壊す。</summary>
        void BreakAllButFirstPage()
        {
            var bytes = File.ReadAllBytes(databasePath);
            Array.Fill(bytes, Garbage, PageSize, bytes.Length - PageSize);
            File.WriteAllBytes(databasePath, bytes);
        }

        async UniTask OpenAsync()
        {
            await MemoryDatabase.OpenAsync(databasePath, CancellationToken.None);
        }

        void AssertUnchangedAndReleased(byte[] before)
        {
            var movedPath = folder.File("moved.db");

            Assert.DoesNotThrow(() => File.Move(databasePath, movedPath), "ファイルが占有されたままです。");
            Assert.That(File.ReadAllBytes(movedPath), Is.EqualTo(before));
        }
    }
}
