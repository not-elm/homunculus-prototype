using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using Hmcs.Memory.Sqlite;
using NUnit.Framework;

namespace Hmcs.Memory.Tests.Editor
{
    /// <summary>一覧の順番と、同じ ID の保存が上書きになることを確かめる。</summary>
    public sealed class PersonaStoreListTests
    {
        static readonly Guid FirstId = new Guid("cccccccc-0000-0000-0000-000000000000");
        static readonly Guid SecondId = new Guid("bbbbbbbb-0000-0000-0000-000000000000");
        static readonly Guid ThirdId = new Guid("aaaaaaaa-0000-0000-0000-000000000000");

        TemporaryFolder folder;

        /// <summary>テストごとに、空のフォルダを用意する。</summary>
        [SetUp]
        public void SetUp()
        {
            folder = new TemporaryFolder();
        }

        /// <summary>フォルダを消す。</summary>
        [TearDown]
        public void TearDown()
        {
            folder.Dispose();
        }

        /// <summary>まだ 1 体もなければ、空の一覧になる。</summary>
        [Test]
        public async Task ListAsync_NewDatabase_ReturnsEmpty()
        {
            await using var database = await OpenAsync();

            Assert.That(await database.Personas.ListAsync(CancellationToken.None), Is.Empty);
        }

        /// <summary>続けて保存した 3 体が、開き直しても保存した順に並ぶ。ID は逆の順なので、ID の順に並べると失敗する。</summary>
        [Test]
        public async Task ListAsync_AfterReopen_KeepsSavedOrder()
        {
            await using (var database = await OpenAsync()) await SaveAllAsync(database.Personas, FirstId, SecondId, ThirdId);

            await using (var database = await OpenAsync())
            {
                Assert.That(await ListIdsAsync(database.Personas), Is.EqualTo(new[] { FirstId, SecondId, ThirdId }));
            }
        }

        /// <summary>並びを指定しないと逆の順に返る設定でも、保存した順に並ぶ。</summary>
        [Test]
        public async Task ListAsync_UnorderedReadsReversed_KeepsSavedOrder()
        {
            await using var database = await OpenAsync();
            await SaveAllAsync(database.Personas, FirstId, SecondId, ThirdId);

            await ReverseUnorderedReadsAsync(database);

            Assert.That(await ListIdsAsync(database.Personas), Is.EqualTo(new[] { FirstId, SecondId, ThirdId }));
        }

        /// <summary>同じ ID で保存すると、ID のほかの 8 つの項目がすべて置き換わり、数は増えない。</summary>
        [Test]
        public async Task SaveAsync_SameId_ReplacesEveryField()
        {
            await using var database = await OpenAsync();
            await database.Personas.SaveAsync(PersonaSamples.Create(id: FirstId), CancellationToken.None);

            await database.Personas.SaveAsync(
                new Persona(FirstId, "ソラ", null, PersonaGender.Neither, "ぼく", "活発", "絵が好き", "夜型", "絵を描く"),
                CancellationToken.None);

            var saved = (await database.Personas.ListAsync(CancellationToken.None)).Single();
            Assert.That(saved.Name, Is.EqualTo("ソラ"));
            Assert.That(saved.Age, Is.Null);
            Assert.That(saved.Gender, Is.EqualTo(PersonaGender.Neither));
            Assert.That(saved.FirstPerson, Is.EqualTo("ぼく"));
            Assert.That(saved.InnateTraits, Is.EqualTo("活発"));
            Assert.That(saved.CurrentTraits, Is.EqualTo("絵が好き"));
            Assert.That(saved.Lifestyle, Is.EqualTo("夜型"));
            Assert.That(saved.CurrentGoal, Is.EqualTo("絵を描く"));
        }

        /// <summary>上書きしても、一覧の順番は変わらない。</summary>
        [Test]
        public async Task SaveAsync_SameId_KeepsOrder()
        {
            await using var database = await OpenAsync();
            await SaveAllAsync(database.Personas, FirstId, SecondId);

            await database.Personas.SaveAsync(PersonaSamples.Create(id: FirstId, name: "ソラ"), CancellationToken.None);

            Assert.That(await ListIdsAsync(database.Personas), Is.EqualTo(new[] { FirstId, SecondId }));
        }

        /// <summary>終わるのを待たずに続けて保存しても、最後に頼んだものが残る。</summary>
        [Test]
        public async Task SaveAsync_WithoutWaiting_LastRequestWins()
        {
            await using var database = await OpenAsync();
            var store = database.Personas;

            await UniTask.WhenAll(Enumerable.Range(1, 10).Select(number => store.SaveAsync(
                PersonaSamples.Create(id: FirstId, currentGoal: $"目標 {number}"), CancellationToken.None)));

            var saved = await store.FindAsync(FirstId, CancellationToken.None);
            Assert.That(saved.CurrentGoal, Is.EqualTo("目標 10"));
        }

        static async UniTask SaveAllAsync(IPersonaStore store, params Guid[] ids)
        {
            foreach (var id in ids) await store.SaveAsync(PersonaSamples.Create(id: id), CancellationToken.None);
        }

        static async UniTask<Guid[]> ListIdsAsync(IPersonaStore store)
        {
            return (await store.ListAsync(CancellationToken.None)).Select(persona => persona.Id).ToArray();
        }

        /// <summary>並びを指定しない読み込みが、逆の順に返るようにする。</summary>
        /// <remarks>設定は接続ごとに持つので、データベースと同じ接続で変える。</remarks>
        /// <param name="database">読み込みの順番を変えるデータベース。</param>
        static async UniTask ReverseUnorderedReadsAsync(MemoryDatabase database)
        {
            await database.RunAsync(
                connection => connection.Execute("PRAGMA reverse_unordered_selects = ON"), CancellationToken.None);
        }

        async UniTask<MemoryDatabase> OpenAsync()
        {
            return await MemoryDatabase.OpenAsync(folder.File("memory.db"), CancellationToken.None);
        }
    }
}
