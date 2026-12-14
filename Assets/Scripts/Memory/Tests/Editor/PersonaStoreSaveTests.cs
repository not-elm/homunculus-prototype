using System;
using System.Threading;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using Hmcs.Memory.Sqlite;
using NUnit.Framework;

namespace Hmcs.Memory.Tests.Editor
{
    /// <summary>保存したペルソナを、データベースを開き直して読み戻せることを確かめる。</summary>
    public sealed class PersonaStoreSaveTests
    {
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

        /// <summary>8 つの項目が、どれも別の項目と入れ替わらずに戻る。</summary>
        [Test]
        public async Task SaveAsync_AllFields_SurviveReopen()
        {
            var id = new Guid("0f8fad5b-d9cb-469f-a165-70867728950e");

            var loaded = await SaveAndReloadAsync(new Persona(
                id, "ミナ", 20, PersonaGender.Female, "わたし", "物静か", "星に興味がある", "8時に起きる", "星座を覚える"));

            Assert.That(loaded.Id, Is.EqualTo(id));
            Assert.That(loaded.Name, Is.EqualTo("ミナ"));
            Assert.That(loaded.Age, Is.EqualTo(20));
            Assert.That(loaded.Gender, Is.EqualTo(PersonaGender.Female));
            Assert.That(loaded.FirstPerson, Is.EqualTo("わたし"));
            Assert.That(loaded.InnateTraits, Is.EqualTo("物静か"));
            Assert.That(loaded.CurrentTraits, Is.EqualTo("星に興味がある"));
            Assert.That(loaded.Lifestyle, Is.EqualTo("8時に起きる"));
            Assert.That(loaded.CurrentGoal, Is.EqualTo("星座を覚える"));
        }

        /// <summary>絵文字、改行、引用符は、変わらずに戻る。</summary>
        /// <param name="currentGoal">現在の目標に入れて保存する文。</param>
        [TestCase("星座を覚える🌟\n絵を描く👩‍🎨")]
        [TestCase("1 行目\r\n2 行目\n")]
        [TestCase("It's \"quoted\"; DROP TABLE personas; --")]
        [TestCase("")]
        public async Task SaveAsync_FreeText_IsKeptAsIs(string currentGoal)
        {
            var loaded = await SaveAndReloadAsync(PersonaSamples.Create(currentGoal: currentGoal));

            Assert.That(loaded.CurrentGoal, Is.EqualTo(currentGoal));
        }

        /// <summary>年齢の不詳は、0 にならずに戻る。</summary>
        [Test]
        public async Task SaveAsync_UnknownAge_StaysUnknown()
        {
            var loaded = await SaveAndReloadAsync(PersonaSamples.Create(age: null));

            Assert.That(loaded.Age, Is.Null);
        }

        /// <summary>性別は、4 つとも同じ値で戻る。</summary>
        /// <param name="gender">保存する性別。</param>
        [TestCase(PersonaGender.Male)]
        [TestCase(PersonaGender.Female)]
        [TestCase(PersonaGender.Neither)]
        [TestCase(PersonaGender.Unknown)]
        public async Task SaveAsync_EveryGender_SurvivesReopen(PersonaGender gender)
        {
            var loaded = await SaveAndReloadAsync(PersonaSamples.Create(gender: gender));

            Assert.That(loaded.Gender, Is.EqualTo(gender));
        }

        /// <summary>保存したことのない ID は、エラーではなく null になる。</summary>
        [Test]
        public async Task FindAsync_UnknownId_ReturnsNull()
        {
            await using var database = await OpenAsync();
            await database.Personas.SaveAsync(PersonaSamples.Create(), CancellationToken.None);

            var found = await database.Personas.FindAsync(Guid.NewGuid(), CancellationToken.None);

            Assert.That(found, Is.Null);
        }

        async UniTask<Persona> SaveAndReloadAsync(Persona persona)
        {
            await using (var database = await OpenAsync()) await database.Personas.SaveAsync(persona, CancellationToken.None);

            await using var reopened = await OpenAsync();
            return await reopened.Personas.FindAsync(persona.Id, CancellationToken.None);
        }

        async UniTask<MemoryDatabase> OpenAsync()
        {
            return await MemoryDatabase.OpenAsync(folder.File("memory.db"), CancellationToken.None);
        }
    }
}
