using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using Hmcs.Llm;
using Hmcs.Memory.Tests.Editor;
using NUnit.Framework;
using static Hmcs.Memory.Tests.Editor.DailyPlanSamples;

namespace Hmcs.Remembering.Tests.Editor
{
    /// <summary>行動の間に考えさせると、考えた文が返り、記憶に残ることと、考えられないときに、失敗にせず null を返すことを確かめる。</summary>
    public sealed class ThinkerTests
    {
        const string Doing = "本を読む: 土星の章を読む";
        const string Topic = "土星の環について読んだことを、どう思うか";

        MemorySandbox sandbox;

        /// <summary>テストごとに、空のデータベースと、考える部品を用意し、時計を 12 月 29 日 14 時 0 分 に合わせる。</summary>
        [SetUp]
        public async Task SetUp()
        {
            sandbox = await MemorySandbox.CreateAsync();
            sandbox.Now = At(29, 14);
            sandbox.StartThinker();
        }

        /// <summary>片付ける。</summary>
        [TearDown]
        public async Task TearDown()
        {
            await sandbox.DisposeAsync();
        }

        /// <summary>考えた文が返り、種類が考えで、作った時刻が答えを受け取った時刻の記憶が 1 件残り、重要度と埋め込みが付く。</summary>
        [Test]
        public async Task ThinkAsync_AiAnswers_ReturnsThoughtAndKeepsIt()
        {
            var gate = sandbox.Model.ReplyThoughtLater("環が氷だと知って、少し身近に感じた");
            var thinking = ThinkAsync().Preserve();
            await MemorySandbox.UntilAsync(() => sandbox.Model.ThoughtCalls.Count == 1);
            sandbox.Now = At(29, 14, 1);
            gate.TrySetResult();

            Assert.That(await thinking, Is.EqualTo("環が氷だと知って、少し身近に感じた"));
            await sandbox.SettleAsync();
            var memory = (await sandbox.ReadMemoriesAsync()).Single();
            Assert.That(
                (memory.Kind, memory.Source, memory.Text, memory.Created),
                Is.EqualTo((MemoryKind.Thought, MemorySource.Action, "環が氷だと知って、少し身近に感じた", At(29, 14, 1))));
            Assert.That((memory.Importance, memory.Embedding != null), Is.EqualTo(((int?)FakeMemoryModel.DefaultImportance, true)));
        }

        /// <summary>「考えること」だけを問いにして記憶を選び、人物、今していること、選んだ記憶、考えることを、頼みに入れる。</summary>
        [Test]
        public async Task ThinkAsync_RecallsWithTopicAndSendsMaterial()
        {
            await sandbox.SaveFilledAsync(MemorySource.Action, "星の本を開く", At(29, 13));
            await sandbox.SaveFilledAsync(MemorySource.Conversation, "利用者と星の話をした。", At(27, 21));

            await ThinkAsync();

            Assert.That(sandbox.Embedder.Requests.First(), Is.EqualTo(new[] { Topic }));
            var material = sandbox.Model.ThoughtCalls.Single().Messages[0].Text;
            Assert.That(material, Does.Contain($"名前: {sandbox.Persona.Name}"));
            Assert.That(material, Does.EndWith(
                "# 今\n2026年12月29日（火曜日） 14:00\n\n# 今していること\n本を読む: 土星の章を読む\n\n" +
                "# 覚えていること\n- 12/27 21:00 会話: 利用者と星の話をした。\n- 12/29 13:00 始めたこと: 星の本を開く\n\n" +
                "# 考えること\n" + Topic));
        }

        /// <summary>目標を書き換えたあとは、新しいペルソナとして考える。</summary>
        [Test]
        public async Task ThinkAsync_PersonaReplaced_UsesNewPersona()
        {
            sandbox.Keeper.UsePersona(PersonaSamples.Create(sandbox.Persona.Id, currentGoal: "土星の環を調べる"));

            await ThinkAsync();

            Assert.That(sandbox.Model.ThoughtCalls.Single().Messages[0].Text, Does.Contain("現在の目標: 土星の環を調べる"));
        }

        /// <summary>前に考えたことの記憶に埋め込みが付いたあとで、もう一度考えると、頼みに、前の考えが「考えたこと」として入る。</summary>
        [Test]
        public async Task ThinkAsync_Again_SendsPreviousThought()
        {
            await ThinkAsync();
            await sandbox.SettleAsync();
            sandbox.Now = At(29, 15);

            await ThinkAsync();

            Assert.That(
                sandbox.Model.ThoughtCalls.Last().Messages[0].Text,
                Does.Contain($"# 覚えていること\n- 12/29 14:00 考えたこと: {FakeMemoryModel.DefaultThought}\n\n"));
        }

        /// <summary>記憶を選べなくても、記憶がないものとして考える。</summary>
        [Test]
        public async Task ThinkAsync_CannotRecall_ThinksWithoutMemories()
        {
            await sandbox.SaveFilledAsync(MemorySource.Action, "星の本を開く", At(29, 13));
            sandbox.Embedder.Fail(new LlmException(LlmFailureKind.Temporary, "混んでいます。"));

            Assert.That(await ThinkAsync(), Is.EqualTo(FakeMemoryModel.DefaultThought));
            Assert.That(sandbox.Model.ThoughtCalls.Single().Messages[0].Text, Does.Contain("# 覚えていること\nなし\n"));
        }

        /// <summary>AI に頼めなければ、例外ではなく null を返す。頼み直さず、記憶も残さない。</summary>
        /// <param name="kind">頼みの失敗の種類。</param>
        [TestCase(LlmFailureKind.UsageLimitReached)]
        [TestCase(LlmFailureKind.Temporary)]
        public async Task ThinkAsync_AskingFails_ReturnsNullWithoutRetry(LlmFailureKind kind)
        {
            sandbox.Model.FailThought(new LlmException(kind, "頼めませんでした。"));

            await AssertNoThoughtAsync();
        }

        /// <summary>使えない答えなら、例外ではなく null を返す。頼み直さず、記憶も残さない。</summary>
        /// <param name="answer">答えの全文。</param>
        [TestCase("{\"thought\": \" \\u3000 \"}")]
        [TestCase("{\"thought\": \"土星の\\u0000環\"}")]
        [TestCase("環は氷だった。")]
        public async Task ThinkAsync_UnusableAnswer_ReturnsNullWithoutRetry(string answer)
        {
            sandbox.Model.ReplyThoughtText(answer);

            await AssertNoThoughtAsync();
        }

        /// <summary>考えの記憶を保存できなくても、考えた文は返る。</summary>
        [Test]
        public async Task ThinkAsync_CannotSave_StillReturnsThought()
        {
            await sandbox.RefuseMemoryRowsAsync();

            Assert.That(await ThinkAsync(), Is.EqualTo(FakeMemoryModel.DefaultThought));
            await sandbox.SettleAsync();
            Assert.That(await sandbox.ReadMemoriesAsync(), Is.Empty);
        }

        /// <summary>取り消された合図で頼むと、記憶を選ぶことも、AI に頼むこともせずに、取り消しとして終わる。</summary>
        [Test]
        public async Task ThinkAsync_AlreadyCanceled_AsksNothing()
        {
            using var canceled = new CancellationTokenSource();
            canceled.Cancel();

            await AsyncAssert.ThrowsAsync<OperationCanceledException>(async () => await ThinkAsync(canceled.Token));

            Assert.That(sandbox.Embedder.Requests, Is.Empty);
            Assert.That(sandbox.Model.ThoughtCalls, Is.Empty);
        }

        /// <summary>答えを待っている間に取り消すと、AI の頼みにも伝わる。答えが届いても、取り消しとして終わり、記憶に残さない。</summary>
        [Test]
        public async Task ThinkAsync_CanceledWhileAsking_KeepsNothing()
        {
            var gate = sandbox.Model.ReplyThoughtLater("間に合わなかった考え");
            using var source = new CancellationTokenSource();
            var thinking = ThinkAsync(source.Token).Preserve();
            await MemorySandbox.UntilAsync(() => sandbox.Model.ThoughtCalls.Count == 1);

            source.Cancel();
            Assert.That(sandbox.Model.LastCancellationToken.IsCancellationRequested, Is.True);
            gate.TrySetResult();

            await AsyncAssert.ThrowsAsync<OperationCanceledException>(async () => await thinking);
            await sandbox.SettleAsync();
            Assert.That(await sandbox.ReadMemoriesAsync(), Is.Empty);
        }

        /// <summary>今していることと、考えることは、空白だけにできない。AI には頼まない。</summary>
        /// <param name="doing">今していること。</param>
        /// <param name="topic">考えること。</param>
        [TestCase(" ", Topic)]
        [TestCase(null, Topic)]
        [TestCase(Doing, " ")]
        [TestCase(Doing, null)]
        public async Task ThinkAsync_BlankText_IsRefused(string doing, string topic)
        {
            await AsyncAssert.ThrowsAsync<ArgumentException>(
                async () => await sandbox.Thinker.ThinkAsync(doing, topic, CancellationToken.None));

            Assert.That(sandbox.Model.ThoughtCalls, Is.Empty);
        }

        async UniTask AssertNoThoughtAsync()
        {
            Assert.That(await ThinkAsync(), Is.Null);
            await sandbox.SettleAsync();
            Assert.That(sandbox.Model.ThoughtCalls.Count, Is.EqualTo(1));
            Assert.That(await sandbox.ReadMemoriesAsync(), Is.Empty);
        }

        UniTask<string> ThinkAsync(CancellationToken cancellationToken = default)
        {
            return sandbox.Thinker.ThinkAsync(Doing, Topic, cancellationToken);
        }
    }
}
