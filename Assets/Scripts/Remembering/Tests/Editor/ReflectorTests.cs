using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using NUnit.Framework;
using static Hmcs.Memory.Tests.Editor.DailyPlanSamples;

namespace Hmcs.Remembering.Tests.Editor
{
    /// <summary>1 回の内省で、問いを作り、問いごとに記憶を選んで考えを頼み、根拠と一緒に残すことを確かめる。</summary>
    public sealed class ReflectorTests
    {
        MemorySandbox sandbox;

        /// <summary>テストごとに、空のデータベースと、記憶を足す部品を用意する。</summary>
        [SetUp]
        public async Task SetUp()
        {
            sandbox = await MemorySandbox.CreateAsync();
        }

        /// <summary>片付ける。</summary>
        [TearDown]
        public async Task TearDown()
        {
            await sandbox.DisposeAsync();
        }

        /// <summary>
        /// 3 つの問いで内省すると、問いの埋め込みの頼みは 1 回で、考えの頼みは問いの順に 3 回され、
        /// どの頼みにも、人物像と、その問いと、1 から 15 まで番号の付いた記憶が入る。
        /// </summary>
        [Test]
        public async Task Reflect_ThreeQuestions_EmbedsOnceAndAsksEach()
        {
            await sandbox.SaveFilledObservationsAsync(20, 2);

            await sandbox.StartReflectorAsync();

            var questions = FakeMemoryModel.DefaultQuestions;
            Assert.That(sandbox.Model.QuestionCalls.Count, Is.EqualTo(1));
            Assert.That(sandbox.Embedder.Requests.Where(request => request.Intersect(questions).Any()), Is.EqualTo(new[] { questions }));
            Assert.That(sandbox.Model.InsightQuestions, Is.EqualTo(questions));
            foreach (var call in sandbox.Model.InsightCalls)
            {
                var lines = FakeMemoryModel.NumberedLinesOf(call);
                Assert.That(call.Messages[0].Text, Does.Contain($"名前: {sandbox.Persona.Name}"));
                Assert.That(lines.Select(line => line.Substring(0, line.IndexOf('.'))), Is.EqualTo(Enumerable.Range(1, 15).Select(i => $"{i}")));
            }
        }

        /// <summary>記憶が 120 件あれば、問いの頼みには、新しいほうから 100 件の記憶が、作った時刻の古い順に入る。</summary>
        [Test]
        public async Task Reflect_ManyMemories_AsksQuestionsWithNewestHundred()
        {
            await sandbox.SaveFilledObservationsAsync(120, 1);

            await sandbox.StartReflectorAsync();

            var material = sandbox.Model.QuestionCalls.Single().Messages[0].Text;
            var lines = material.Split('\n').Where(line => line.StartsWith("- ")).ToArray();
            Assert.That(material, Does.Contain($"名前: {sandbox.Persona.Name}"));
            Assert.That(lines.Length, Is.EqualTo(100));
            Assert.That(lines.First(), Does.EndWith("始めたこと: 行動 20"));
            Assert.That(lines.Last(), Does.EndWith("始めたこと: 行動 119"));
        }

        /// <summary>行動の間の考えも、「考えたこと」として、問いの頼みに入る。</summary>
        [Test]
        public async Task Reflect_QuestionsIncludeThought()
        {
            await sandbox.SaveFilledObservationsAsync(4, 10);
            await sandbox.SaveFilledThoughtAsync("行動の間に考えたこと", At(16, 13));

            await sandbox.StartReflectorAsync();

            var material = sandbox.Model.QuestionCalls.Single().Messages[0].Text;
            Assert.That(material, Does.Contain("- 12/16 13:00 考えたこと: 行動の間に考えたこと"));
        }

        /// <summary>前の内省の記憶と、重要度がまだ付いていない観察も、問いの頼みに入る。</summary>
        [Test]
        public async Task Reflect_QuestionsIncludePreviousReflectionAndUnfilled()
        {
            await sandbox.SaveFilledObservationsAsync(4, 10);
            await sandbox.SaveObservationAsync("まだ重要度のない観察", At(16, 12));
            await sandbox.SaveFilledReflectionAsync("前に考えたこと", At(16, 13));

            await sandbox.StartReflectorAsync();

            var material = sandbox.Model.QuestionCalls.Single().Messages[0].Text;
            Assert.That(material, Does.Contain("- 12/16 12:00 始めたこと: まだ重要度のない観察"));
            Assert.That(material, Does.Contain("- 12/16 13:00 考えたこと: 前に考えたこと"));
        }

        /// <summary>重要度と埋め込みの付いた前の内省の記憶も、問いで選ばれて、考えの頼みに入る。</summary>
        [Test]
        public async Task Reflect_PreviousReflection_IsSelectedForInsight()
        {
            await sandbox.SaveFilledObservationsAsync(4, 10);
            await sandbox.SaveFilledReflectionAsync("前に考えたこと", At(16, 13));
            sandbox.Model.ReplyQuestions("利用者は何が好きか。");

            await sandbox.StartReflectorAsync();

            var lines = FakeMemoryModel.NumberedLinesOf(sandbox.Model.InsightCalls.Single());
            Assert.That(lines, Has.Some.EndsWith("12/16 13:00 考えたこと: 前に考えたこと"));
        }

        /// <summary>問いで選べる記憶が 1 件もなければ、考えは頼まず、内省の記憶も残らない。</summary>
        [Test]
        public async Task Reflect_NoSelectableMemory_DoesNotAskInsight()
        {
            for (var i = 0; i < 4; i++)
            {
                await sandbox.Store.AddAsync(
                    new MemoryRecord(
                        0, sandbox.Persona.Id, MemoryKind.Observation, MemorySource.Action, $"行動 {i}", At(16, 9 + i), At(16, 9 + i), 10,
                        new MemoryEmbedding(new[] { 1f, 0f }, "other-model"), null),
                    CancellationToken.None);
            }

            await sandbox.StartReflectorAsync();

            Assert.That(sandbox.Model.QuestionCalls.Count, Is.EqualTo(1));
            Assert.That(sandbox.Model.InsightCalls, Is.Empty);
            Assert.That(await ReadReflectionsAsync(), Is.Empty);
            Assert.That(sandbox.Logs, Does.Contain("[Memory] 内省した（問い 3 個、残した考え 0 件）。"));
        }

        /// <summary>
        /// 15 時に、考えと根拠の番号 2 と 5 が返ると、種類と出どころが内省で、作った時刻が 15 時の記憶が足され、
        /// 頼みで 2 番と 5 番だった記憶への根拠のつながりが残る。始めたことと終えたことが、ログに出る。
        /// </summary>
        [Test]
        public async Task Reflect_Insight_IsKeptWithEvidence()
        {
            var observations = await sandbox.SaveFilledObservationsAsync(5, 8);
            sandbox.Now = At(16, 15);
            sandbox.Model.ReplyQuestions("利用者は何が好きか。");
            sandbox.Model.ReplyInsight("利用者は、星の話になると楽しそうだ", 2, 5);

            await sandbox.StartReflectorAsync();

            var reflection = (await ReadReflectionsAsync()).Single();
            var evidence = await sandbox.Store.ReadEvidenceAsync(reflection, CancellationToken.None);
            Assert.That(
                (reflection.Source, reflection.Text, reflection.Created),
                Is.EqualTo((MemorySource.Reflection, "利用者は、星の話になると楽しそうだ", At(16, 15))));
            Assert.That(evidence.Select(memory => memory.Seq), Is.EqualTo(new[] { observations[1].Seq, observations[4].Seq }));
            Assert.That(sandbox.Logs, Does.Contain("[Memory] 内省を始めた（観察の重要度の合計 40）。"));
            Assert.That(sandbox.Logs, Does.Contain("[Memory] 内省した（問い 1 個、残した考え 1 件）。"));
        }

        /// <summary>10 件の記憶を渡した頼みに、根拠の番号 3 と 12 が返ると、3 番だった記憶への根拠のつながりだけが残る。</summary>
        [Test]
        public async Task Reflect_NumberNotGiven_IsDropped()
        {
            var observations = await sandbox.SaveFilledObservationsAsync(10, 4);
            sandbox.Model.ReplyQuestions("利用者は何が好きか。");
            sandbox.Model.ReplyInsight("考え", 3, 12);

            await sandbox.StartReflectorAsync();

            var evidence = await sandbox.Store.ReadEvidenceAsync((await ReadReflectionsAsync()).Single(), CancellationToken.None);
            Assert.That(evidence.Select(memory => memory.Seq), Is.EqualTo(new[] { observations[2].Seq }));
        }

        /// <summary>
        /// 根拠の番号がない答えか、渡していない番号だけの答えでは、考えを残さず、ログにそのことだけが出る。合計はそのままである。
        /// </summary>
        /// <param name="evidence">答えの根拠の番号の配列。</param>
        [TestCase("[]")]
        [TestCase("[11, 12]")]
        public async Task Reflect_NoEvidence_KeepsNothing(string evidence)
        {
            await sandbox.SaveFilledObservationsAsync(10, 4);
            sandbox.Model.ReplyQuestions("利用者は何が好きか。");
            sandbox.Model.ReplyInsightText($"{{\"insight\": \"根拠のない考え\", \"evidence\": {evidence}}}");

            await sandbox.StartReflectorAsync();

            Assert.That(await ReadReflectionsAsync(), Is.Empty);
            Assert.That(await sandbox.ReadUnreflectedSumAsync(), Is.EqualTo(40));
            Assert.That(sandbox.Logs, Does.Contain("[Memory] 根拠のない考えを残さなかった。"));
        }

        /// <summary>残した内省の記憶には、記憶を足す部品が、重要度と埋め込みを付ける。</summary>
        [Test]
        public async Task Reflect_Kept_GetsImportanceAndEmbedding()
        {
            await sandbox.SaveFilledObservationsAsync(4, 10);
            sandbox.Model.ReplyQuestions("利用者は何が好きか。");
            sandbox.Model.ReplyImportance(9);

            await sandbox.StartReflectorAsync();

            var reflection = (await ReadReflectionsAsync()).Single();
            Assert.That(sandbox.Model.ImportanceTexts, Is.EqualTo(new[] { reflection.Text }));
            Assert.That(reflection.Importance, Is.EqualTo(9));
            Assert.That(reflection.Embedding.ModelName, Is.EqualTo(FakeEmbeddingModel.ModelName));
        }

        async UniTask<MemoryRecord[]> ReadReflectionsAsync()
        {
            return (await sandbox.ReadMemoriesAsync()).Where(memory => memory.Kind == MemoryKind.Reflection).ToArray();
        }
    }
}
