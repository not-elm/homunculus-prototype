using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using Hmcs.Memory.Sqlite;
using NUnit.Framework;
using SQLite;

namespace Hmcs.Memory.Tests.Editor
{
    /// <summary>古い版のデータベースを、ペルソナを残したまま今の版にすることを確かめる。</summary>
    public sealed class MemoryDatabaseMigrationTests
    {
        /// <summary>版 1 の表。版 1 のときのコードを写したものなので、今のコードに合わせて変えない。</summary>
        const string CreateVersion1Personas = @"
CREATE TABLE personas (
  seq            INTEGER PRIMARY KEY,
  id             TEXT    NOT NULL UNIQUE,
  name           TEXT    NOT NULL CHECK (trim(name) <> ''),
  age            INTEGER CHECK (age >= 0),
  gender         TEXT    NOT NULL CHECK (gender IN ('male', 'female', 'neither', 'unknown')),
  first_person   TEXT    NOT NULL CHECK (trim(first_person) <> ''),
  innate_traits  TEXT    NOT NULL,
  current_traits TEXT    NOT NULL,
  lifestyle      TEXT    NOT NULL,
  current_goal   TEXT    NOT NULL
) STRICT";

        const string InsertVersion1Persona = @"
INSERT INTO personas
  (id, name, age, gender, first_person, innate_traits, current_traits, lifestyle, current_goal)
VALUES (?, ?, ?, ?, ?, ?, ?, ?, ?)";

        static readonly Guid FirstId = new Guid("f0000000-0000-0000-0000-000000000001");
        static readonly Guid SecondId = new Guid("00000000-0000-0000-0000-000000000002");

        TemporaryFolder folder;
        string databasePath;

        /// <summary>テストごとに、ペルソナが 2 体入った版 1 のファイルを用意する。</summary>
        [SetUp]
        public async Task SetUp()
        {
            folder = new TemporaryFolder();
            databasePath = folder.File("memory.db");
            await UniTask.RunOnThreadPool(CreateVersion1File);
        }

        /// <summary>フォルダを消す。</summary>
        [TearDown]
        public void TearDown()
        {
            folder.Dispose();
        }

        /// <summary>版 1 のファイルを開くと、ペルソナが同じ順番と値で残り、計画も保存できる。</summary>
        [Test]
        public async Task OpenAsync_Version1_KeepsPersonasAndAcceptsPlans()
        {
            await using var database = await OpenAsync();

            var personas = await database.Personas.ListAsync(CancellationToken.None);
            Assert.That(personas.Select(persona => persona.Id), Is.EqualTo(new[] { FirstId, SecondId }));
            AssertIsFirstPersona(personas[0]);
            AssertIsSecondPersona(personas[1]);

            var plan = DailyPlanSamples.CreateReading(FirstId, 13);
            await database.DailyPlans.SaveAsync(plan, CancellationToken.None);
            var loaded = await database.DailyPlans.FindLatestAsync(FirstId, plan.Date, CancellationToken.None);
            Assert.That(DailyPlanSamples.ToPairs(loaded), Is.EqualTo(DailyPlanSamples.ToPairs(plan)));
        }

        /// <summary>引き継ぎに失敗したら、開けないと分かるエラーにし、ファイルを変えず、占有もしない。</summary>
        [Test]
        public async Task OpenAsync_MigrationFails_LeavesFileUnchanged()
        {
            await UniTask.RunOnThreadPool(() => Execute("CREATE TABLE plan_entries (note TEXT)"));
            var before = File.ReadAllBytes(databasePath);

            await AsyncAssert.ThrowsAsync<IOException>(async () => await OpenAsync());

            var movedPath = folder.File("moved.db");
            Assert.DoesNotThrow(() => File.Move(databasePath, movedPath), "ファイルが占有されたままです。");
            Assert.That(File.ReadAllBytes(movedPath), Is.EqualTo(before));
        }

        static void AssertIsFirstPersona(Persona persona)
        {
            Assert.That(persona.Name, Is.EqualTo("ミナ"));
            Assert.That(persona.Age, Is.EqualTo(20));
            Assert.That(persona.Gender, Is.EqualTo(PersonaGender.Female));
            Assert.That(persona.FirstPerson, Is.EqualTo("わたし"));
            Assert.That(persona.InnateTraits, Is.EqualTo("物静か"));
            Assert.That(persona.CurrentTraits, Is.EqualTo("星に興味がある"));
            Assert.That(persona.Lifestyle, Is.EqualTo("8時に起きる"));
            Assert.That(persona.CurrentGoal, Is.EqualTo("星座を覚える🌟"));
        }

        static void AssertIsSecondPersona(Persona persona)
        {
            Assert.That(persona.Name, Is.EqualTo("ソラ"));
            Assert.That(persona.Age, Is.Null);
            Assert.That(persona.Gender, Is.EqualTo(PersonaGender.Unknown));
            Assert.That(persona.FirstPerson, Is.EqualTo("ぼく"));
            Assert.That(persona.InnateTraits, Is.Empty);
            Assert.That(persona.CurrentTraits, Is.Empty);
            Assert.That(persona.Lifestyle, Is.Empty);
            Assert.That(persona.CurrentGoal, Is.Empty);
        }

        void CreateVersion1File()
        {
            Execute(CreateVersion1Personas);
            Execute(
                InsertVersion1Persona,
                FirstId.ToString("D"), "ミナ", 20, "female", "わたし", "物静か", "星に興味がある", "8時に起きる", "星座を覚える🌟");
            Execute(InsertVersion1Persona, SecondId.ToString("D"), "ソラ", null, "unknown", "ぼく", "", "", "", "");
            Execute("PRAGMA user_version = 1");
        }

        void Execute(string sql, params object[] arguments)
        {
            using var connection = new SQLiteConnection(databasePath);
            connection.Execute(sql, arguments);
        }

        async UniTask<MemoryDatabase> OpenAsync()
        {
            return await MemoryDatabase.OpenAsync(databasePath, CancellationToken.None);
        }
    }
}
