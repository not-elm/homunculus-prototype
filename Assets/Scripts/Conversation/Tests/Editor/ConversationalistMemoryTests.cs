using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using Hmcs.Memory.Tests.Editor;
using Hmcs.Remembering;
using NUnit.Framework;
using static Hmcs.Memory.Tests.Editor.ChatSamples;
using static Hmcs.Memory.Tests.Editor.DailyPlanSamples;

namespace Hmcs.Conversation.Tests.Editor
{
    /// <summary>返事のために選んだ記憶を、「覚えていること」として AI に渡すことを確かめる。</summary>
    public sealed class ConversationalistMemoryTests
    {
        const string UseOnlyWhenFitting = "「覚えていること」は、話の流れに合うときだけ使う。全部を話題にしない。";
        const string StartedIsNotFinished = "「始めたこと」は、その時刻に始めたことで、終えたとは限らない。";

        ConversationSandbox sandbox;

        /// <summary>テストごとに、空のデータベースを用意する。</summary>
        [SetUp]
        public async Task SetUp()
        {
            sandbox = await ConversationSandbox.CreateAsync();
        }

        /// <summary>データベースを片付ける。</summary>
        [TearDown]
        public async Task TearDown()
        {
            await sandbox.DisposeAsync();
        }

        /// <summary>
        /// 12 月 17 日 21 時 10 分の会話の記憶と、12 月 18 日 12 時 6 分に始めたことの記憶が選ばれたら、その順に、文と一緒に入る。
        /// 覚えていることの使い方の 2 つも入る。
        /// </summary>
        [Test]
        public async Task ReplyAsync_MemoriesRecalled_SendsThemWithUsage()
        {
            sandbox.Recall.Memories.Add(Memory(MemorySource.Conversation, "利用者と星の話をした。", At(17, 21, 10)));
            sandbox.Recall.Memories.Add(Memory(MemorySource.Action, "星座の本を開く", At(18, 12, 6)));

            var instructions = await SayForInstructionsAsync();

            Assert.That(instructions, Does.Contain(
                "# 覚えていること\n- 12/17 21:10 会話: 利用者と星の話をした。\n- 12/18 12:06 始めたこと: 星座の本を開く"));
            Assert.That(instructions, Does.Contain(UseOnlyWhenFitting));
            Assert.That(instructions, Does.Contain(StartedIsNotFinished));
        }

        /// <summary>
        /// 12 月 19 日 15 時 0 分の内省の記憶が選ばれたら、その時刻の「考えたこと」として、文と一緒に入る。
        /// 考えたことの使い方（確かめたことではないので、決めつけて話さない）も入る。
        /// </summary>
        [Test]
        public async Task ReplyAsync_ThoughtRecalled_SendsItWithUsage()
        {
            sandbox.Recall.Memories.Add(new MemoryRecord(
                sandbox.Persona.Id, MemoryKind.Reflection, MemorySource.Reflection, "利用者は、星の話になると楽しそうだ", At(19, 15)));

            var instructions = await SayForInstructionsAsync();

            Assert.That(instructions, Does.Contain("# 覚えていること\n- 12/19 15:00 考えたこと: 利用者は、星の話になると楽しそうだ"));
            Assert.That(instructions, Does.Contain(
                "「考えたこと」は、自分で振り返って思ったことで、確かめたことではない。利用者について考えたことを、決めつけて話さない。"));
        }

        /// <summary>12 月 29 日 14 時 0 分の、行動の間の考えが選ばれたら、「始めたこと」ではなく「考えたこと」として入る。</summary>
        [Test]
        public async Task ReplyAsync_ActionThoughtRecalled_SendsItAsThought()
        {
            sandbox.Recall.Memories.Add(new MemoryRecord(
                sandbox.Persona.Id, MemoryKind.Thought, MemorySource.Action, "環が氷だと知って、少し身近に感じた", At(29, 14)));

            var instructions = await SayForInstructionsAsync();

            Assert.That(instructions, Does.Contain("# 覚えていること\n- 12/29 14:00 考えたこと: 環が氷だと知って、少し身近に感じた"));
        }

        /// <summary>選ばれた記憶がなければ、覚えていることがないと伝えて、返事を頼む。</summary>
        [Test]
        public async Task ReplyAsync_NothingRecalled_SendsNone()
        {
            Assert.That(await SayForInstructionsAsync(), Does.Contain("# 覚えていること\nなし"));
        }

        /// <summary>取り出しの部品を渡さずに作った会話の部品も、覚えていることがないと伝えて、返事を頼む。</summary>
        [Test]
        public async Task ReplyAsync_WithoutRecall_SendsNone()
        {
            var talker = new Conversationalist(sandbox.Model, sandbox.ChatHistory, () => sandbox.Now);
            sandbox.Model.Reply("うん。");

            await talker.ReplyAsync(sandbox.Persona, "ねえ", null, _ => { }, CancellationToken.None);

            Assert.That(sandbox.Model.Calls.Single().Instructions, Does.Contain("# 覚えていること\nなし"));
        }

        /// <summary>取り出しには、今の利用者の発言を最後にした、新しいほうから 4 つの発言を渡す。</summary>
        [Test]
        public async Task ReplyAsync_LongHistory_RecallsWithLatestFour()
        {
            for (var i = 1; i <= 5; i++)
            {
                var text = $"発言 {i}";
                await sandbox.AppendAsync(i % 2 == 1 ? User(sandbox.Persona.Id, text, At(13, 9, i)) : Character(sandbox.Persona.Id, text, At(13, 9, i)));
            }

            sandbox.Model.Reply("うん。");
            await sandbox.SayAsync("今の発言");

            Assert.That(
                sandbox.Recall.Calls.Single().Select(utterance => utterance.Text),
                Is.EqualTo(new[] { "発言 3", "発言 4", "発言 5", "今の発言" }));
        }

        /// <summary>初めての発言なら、取り出しには、今の利用者の発言だけを渡す。</summary>
        [Test]
        public async Task ReplyAsync_FirstUtterance_RecallsWithItOnly()
        {
            await SayForInstructionsAsync();

            Assert.That(sandbox.Recall.Calls.Single().Select(utterance => utterance.Text), Is.EqualTo(new[] { "ねえ" }));
        }

        /// <summary>記憶を選んでいる間に取り消すと、取り消しとして終わり、利用者の発言は残り、AI に返事は頼まない。</summary>
        [Test]
        public async Task ReplyAsync_CanceledWhileRecalling_EndsAsCanceledWithoutAsking()
        {
            sandbox.Recall.HoldUntilCanceled();
            using var cancellation = new CancellationTokenSource();

            var saying = sandbox.SayAsync("ねえ", cancellationToken: cancellation.Token);
            await UniTask.WaitUntil(() => sandbox.Recall.Calls.Count == 1);
            cancellation.Cancel();

            await AsyncAssert.ThrowsAsync<OperationCanceledException>(async () => await saying);
            Assert.That(await sandbox.HistoryTextsAsync(), Is.EqualTo(new[] { "ねえ" }));
            Assert.That(sandbox.Model.Calls, Is.Empty);
        }

        async UniTask<string> SayForInstructionsAsync()
        {
            sandbox.Model.Reply("うん。");
            await sandbox.SayAsync("ねえ");
            return sandbox.Model.Calls.Single().Instructions;
        }

        MemoryRecord Memory(MemorySource source, string text, DateTime created)
        {
            var utterances = source == MemorySource.Conversation ? new UtteranceRange(1, 2) : null;
            return new MemoryRecord(sandbox.Persona.Id, MemoryKind.Observation, source, text, created, utterances);
        }
    }
}
