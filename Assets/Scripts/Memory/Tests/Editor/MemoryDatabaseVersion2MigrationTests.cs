using System;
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
    /// <summary>版 2 のデータベースを、ペルソナと計画を残したまま今の版にすることを確かめる。</summary>
    public sealed class MemoryDatabaseVersion2MigrationTests
    {
        /// <summary>版 2 の表。版 2 のときのコードを写したものなので、今のコードに合わせて変えない。</summary>
        const string CreateVersion2Personas = @"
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

        const string CreateVersion2PlanEntries = @"
CREATE TABLE plan_entries (
  persona_id TEXT NOT NULL,
  plan_date  TEXT NOT NULL,
  start      TEXT NOT NULL,
  activity   TEXT NOT NULL CHECK (trim(activity) <> ''),
  PRIMARY KEY (persona_id, plan_date, start)
) STRICT, WITHOUT ROWID";

        const string InsertVersion2Persona = @"
INSERT INTO personas
  (id, name, age, gender, first_person, innate_traits, current_traits, lifestyle, current_goal)
VALUES (?, ?, ?, ?, ?, ?, ?, ?, ?)";

        const string InsertVersion2PlanEntry =
            "INSERT INTO plan_entries (persona_id, plan_date, start, activity) VALUES (?, ?, ?, ?)";

        static readonly Guid PersonaId = new Guid("f0000000-0000-0000-0000-000000000001");

        TemporaryFolder folder;
        string databasePath;

        /// <summary>テストごとに、ペルソナ 1 体とその計画が入った版 2 のファイルを用意する。</summary>
        [SetUp]
        public async Task SetUp()
        {
            folder = new TemporaryFolder();
            databasePath = folder.File("memory.db");
            await UniTask.RunOnThreadPool(CreateVersion2File);
        }

        /// <summary>フォルダを消す。</summary>
        [TearDown]
        public void TearDown()
        {
            folder.Dispose();
        }

        /// <summary>版 2 のファイルを開くと、ペルソナと計画が同じ値で残り、発言も保存できる。</summary>
        [Test]
        public async Task OpenAsync_Version2_KeepsPersonaAndPlanAndAcceptsUtterances()
        {
            await using var database = await OpenAsync();

            var persona = (await database.Personas.ListAsync(CancellationToken.None)).Single();
            Assert.That(persona.Id, Is.EqualTo(PersonaId));
            Assert.That(persona.Name, Is.EqualTo("ミナ"));
            Assert.That(persona.CurrentGoal, Is.EqualTo("星座を覚える🌟"));

            var plan = await database.DailyPlans.FindLatestAsync(PersonaId, new DateTime(2026, 12, 13), CancellationToken.None);
            Assert.That(DailyPlanSamples.ToPairs(plan), Is.EqualTo(new[]
            {
                (DailyPlanSamples.At(13, 9), "本を読む📚"), (DailyPlanSamples.At(14, 1), "眠る")
            }));

            var utterance = User(PersonaId, "おはよう", AtSecond(13, 10, 0, 5));
            await database.ChatHistory.AppendAsync(utterance, CancellationToken.None);
            var loaded = await database.ChatHistory.ReadLatestAsync(PersonaId, 10, CancellationToken.None);
            Assert.That(ToTuples(loaded), Is.EqualTo(ToTuples(new[] { utterance })));
        }

        /// <summary>版 3 への引き継ぎに失敗したら、開けないと分かるエラーにし、ファイルを変えず、占有もしない。</summary>
        [Test]
        public async Task OpenAsync_MigrationToVersion3Fails_LeavesFileUnchanged()
        {
            await UniTask.RunOnThreadPool(() => Execute("CREATE TABLE chat_utterances (note TEXT)"));
            var before = File.ReadAllBytes(databasePath);

            await AsyncAssert.ThrowsAsync<IOException>(async () => await OpenAsync());

            var movedPath = folder.File("moved.db");
            Assert.DoesNotThrow(() => File.Move(databasePath, movedPath), "ファイルが占有されたままです。");
            Assert.That(File.ReadAllBytes(movedPath), Is.EqualTo(before));
        }

        void CreateVersion2File()
        {
            Execute(CreateVersion2Personas);
            Execute(CreateVersion2PlanEntries);
            Execute(
                InsertVersion2Persona,
                PersonaId.ToString("D"), "ミナ", 20, "female", "わたし", "物静か", "星に興味がある", "8時に起きる", "星座を覚える🌟");
            Execute(InsertVersion2PlanEntry, PersonaId.ToString("D"), "2026-12-13", "2026-12-13T09:00", "本を読む📚");
            Execute(InsertVersion2PlanEntry, PersonaId.ToString("D"), "2026-12-13", "2026-12-14T01:00", "眠る");
            Execute("PRAGMA user_version = 2");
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
