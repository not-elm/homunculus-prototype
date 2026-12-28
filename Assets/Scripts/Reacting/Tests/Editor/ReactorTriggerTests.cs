using System;
using System.Linq;
using System.Threading.Tasks;
using Hmcs.Llm;
using Hmcs.Memory;
using Hmcs.Remembering;
using Hmcs.Remembering.Tests.Editor;
using NUnit.Framework;
using static Hmcs.Memory.Tests.Editor.DailyPlanSamples;

namespace Hmcs.Reacting.Tests.Editor
{
    /// <summary>いつ反応を判断し、いつ判断しないかを確かめる。</summary>
    public sealed class ReactorTriggerTests
    {
        ReactingSandbox sandbox;

        /// <summary>テストごとに、空のデータベースと、判断する部品を用意する。</summary>
        [SetUp]
        public async Task SetUp()
        {
            sandbox = await ReactingSandbox.CreateAsync();
        }

        /// <summary>片付ける。</summary>
        [TearDown]
        public async Task TearDown()
        {
            await sandbox.DisposeAsync();
        }

        /// <summary>行動を始めて、その観察に重要度と埋め込みが付くと、その行動について、判断が 1 回頼まれる。</summary>
        [Test]
        public async Task ActionStarted_JudgesOnce()
        {
            await sandbox.ActAsync("星座の本を開く", At(16, 9, 20));

            Assert.That(sandbox.Model.Observations.Single(), Is.EqualTo(new[] { "- 12/16 09:20 始めたこと: 星座の本を開く" }));
            Assert.That(sandbox.Recall.Requests.Single(), Is.EqualTo(new[] { "星座の本を開く" }));
            Assert.That(sandbox.Delay.Requests, Is.EqualTo(new[] { TimeSpan.FromSeconds(15) }));
        }

        /// <summary>会話の観察からは、判断しない。</summary>
        [Test]
        public async Task ConversationRemembered_DoesNotJudge()
        {
            sandbox.Now = At(16, 9, 20);

            await sandbox.AddObservationAsync(MemorySource.Conversation, "利用者と星の話をした。", At(16, 9, 20));

            Assert.That(sandbox.Model.Calls, Is.Empty);
        }

        /// <summary>作ってから 10 分より長くたった観察からは、判断しない。10 分ちょうどなら、判断する。</summary>
        /// <param name="minutes">作ってからたった分。</param>
        /// <param name="calls">判断を頼む回数。</param>
        [TestCase(10, 1)]
        [TestCase(11, 0)]
        [TestCase(24 * 60, 0)]
        public async Task OldObservationFilled_DoesNotJudge(int minutes, int calls)
        {
            sandbox.Now = At(16, 9, 20);

            await sandbox.AddObservationAsync(MemorySource.Action, "本を読む", At(16, 9, 20).AddMinutes(-minutes));

            Assert.That(sandbox.Model.Calls.Count, Is.EqualTo(calls));
        }

        /// <summary>3 つの考えが続けて届いたら、15 秒の間、次が届かなくなるまで待ち、まとめて 1 回で判断する。</summary>
        [Test]
        public async Task ReflectionsInARow_JudgesOnceAfterQuiet()
        {
            sandbox.Delay.IsHeld = true;
            await sandbox.StartReflectingAsync("星が好きになってきた。", At(16, 9, 20));
            await sandbox.StartReflectingAsync("朝は落ち着く。", At(16, 9, 20));
            sandbox.Delay.Pass();
            await MemorySandbox.UntilAsync(() => sandbox.Delay.Requests.Count == 2);
            await sandbox.StartReflectingAsync("冬の星座を調べたい。", At(16, 9, 20));
            sandbox.Delay.Pass();
            await MemorySandbox.UntilAsync(() => sandbox.Delay.Requests.Count == 3);
            Assert.That(sandbox.Model.Calls, Is.Empty);

            sandbox.Delay.Pass();
            await sandbox.SettleAsync();

            Assert.That(sandbox.Model.Observations.Single(), Is.EqualTo(new[]
            {
                "- 12/16 09:20 考えたこと: 星が好きになってきた。", "- 12/16 09:20 考えたこと: 朝は落ち着く。",
                "- 12/16 09:20 考えたこと: 冬の星座を調べたい。"
            }));
        }

        /// <summary>
        /// 9 時に判断したあと、9 時 40 分に始めた行動では判断せず、10 時 10 分に始めた行動の判断に、2 つの行動が入る。
        /// 9 時の行動は、もう入らない。
        /// </summary>
        [Test]
        public async Task ActionsWithinAnHour_AreJudgedTogetherLater()
        {
            await sandbox.ActAsync("本を開く", At(16, 9));

            await sandbox.ActAsync("お茶をいれる", At(16, 9, 40));
            Assert.That(sandbox.Model.Calls.Count, Is.EqualTo(1));

            await sandbox.ActAsync("窓を拭く", At(16, 10, 10));
            Assert.That(sandbox.Model.Observations[1], Is.EqualTo(new[]
            {
                "- 12/16 09:40 始めたこと: お茶をいれる", "- 12/16 10:10 始めたこと: 窓を拭く"
            }));
        }

        /// <summary>作ってから 1 時間より長くたった観察は、判断していなくても、次の判断に入れない。</summary>
        [Test]
        public async Task ObservationOlderThanAnHour_IsNotJudged()
        {
            await sandbox.ActAsync("本を開く", At(16, 9));
            await sandbox.ActAsync("お茶をいれる", At(16, 9, 5));

            await sandbox.ActAsync("窓を拭く", At(16, 10, 10));

            Assert.That(sandbox.Model.Observations[1], Is.EqualTo(new[] { "- 12/16 10:10 始めたこと: 窓を拭く" }));
        }

        /// <summary>前の判断が失敗していても、1 時間たつまで、行動からは判断せず、同じ観察も 2 度判断しない。</summary>
        [Test]
        public async Task JudgementFailed_StillWaitsAnHour()
        {
            sandbox.Model.Fail(new LlmException(LlmFailureKind.Temporary, "混んでいます。"));
            await sandbox.ActAsync("本を開く", At(16, 9));

            await sandbox.ActAsync("お茶をいれる", At(16, 9, 59));
            Assert.That(sandbox.Model.Calls.Count, Is.EqualTo(1));

            await sandbox.ActAsync("窓を拭く", At(16, 10));
            Assert.That(sandbox.Model.Observations[1], Is.EqualTo(new[]
            {
                "- 12/16 09:59 始めたこと: お茶をいれる", "- 12/16 10:00 始めたこと: 窓を拭く"
            }));
        }

        /// <summary>考えたことは、前の判断から 1 時間たっていなくても、判断する。</summary>
        [Test]
        public async Task ReflectionWithinAnHour_IsJudged()
        {
            await sandbox.ActAsync("本を開く", At(16, 9));

            await sandbox.ReflectAsync("星が好きになってきた。", At(16, 9, 40));

            Assert.That(sandbox.Model.Observations[1], Is.EqualTo(new[] { "- 12/16 09:40 考えたこと: 星が好きになってきた。" }));
        }

        /// <summary>行動の間の考えも、判断のきっかけになり、「考えたこと」として頼みに入る。</summary>
        [Test]
        public async Task ActionThought_IsJudged()
        {
            await sandbox.ThinkAsync("環が氷だと知って、少し身近に感じた", At(16, 9, 20));

            Assert.That(sandbox.Model.Observations.Single(), Is.EqualTo(new[] { "- 12/16 09:20 考えたこと: 環が氷だと知って、少し身近に感じた" }));
        }

        /// <summary>
        /// 行動の間の考えは、前の判断から 1 時間たつまで、判断のきっかけにならない。その間の考えは、次の判断に、行動と一緒に入る。
        /// </summary>
        [Test]
        public async Task ActionThoughtWithinAnHour_IsJudgedTogetherLater()
        {
            await sandbox.ActAsync("本を開く", At(16, 9));

            await sandbox.ThinkAsync("環が氷だと知って、少し身近に感じた", At(16, 9, 30));
            Assert.That(sandbox.Model.Calls.Count, Is.EqualTo(1));

            await sandbox.ActAsync("窓を拭く", At(16, 10, 10));
            Assert.That(sandbox.Model.Observations[1], Is.EqualTo(new[]
            {
                "- 12/16 09:30 考えたこと: 環が氷だと知って、少し身近に感じた", "- 12/16 10:10 始めたこと: 窓を拭く"
            }));
        }

        /// <summary>最後の発言から 20 分しかたっていなければ、計画を変えられても、行動の間の考えからは判断しない。</summary>
        [Test]
        public async Task ActionThoughtSoonAfterTalk_DoesNotJudge()
        {
            await TalkAsync(At(16, 9));

            await sandbox.ThinkAsync("環が氷だと知って、少し身近に感じた", At(16, 9, 20));

            Assert.That(sandbox.Model.Calls, Is.Empty);
        }

        /// <summary>判断の間に届いた考えは、その判断が終わってから、次の判断に入る。</summary>
        [Test]
        public async Task ReflectionWhileJudging_GoesToNextJudgement()
        {
            var gate = sandbox.Model.ReplyLater();
            await sandbox.StartReflectingAsync("星が好きになってきた。", At(16, 9));
            await MemorySandbox.UntilAsync(() => sandbox.Model.Calls.Count == 1);

            await sandbox.StartReflectingAsync("朝は落ち着く。", At(16, 9, 1));
            Assert.That(sandbox.Model.Calls.Count, Is.EqualTo(1));
            gate.TrySetResult();
            await sandbox.SettleAsync();

            Assert.That(sandbox.Model.Observations[1], Is.EqualTo(new[] { "- 12/16 09:01 考えたこと: 朝は落ち着く。" }));
        }

        /// <summary>眠っている間と、今日の計画がないときは、行動からも、考えたことからも、判断しない。</summary>
        /// <param name="sleeping">眠っているか。眠っていなければ、今日の計画がない。</param>
        [TestCase(true)]
        [TestCase(false)]
        public async Task SleepingOrWithoutPlan_DoesNotJudge(bool sleeping)
        {
            if (sleeping) sandbox.Stage.IsSleeping = true;
            else sandbox.Stage.Plan = null;

            await sandbox.ActAsync("眠る", At(16, 9));
            await sandbox.ReflectAsync("星が好きになってきた。", At(16, 9, 10));

            Assert.That(sandbox.Model.Calls, Is.Empty);
        }

        /// <summary>最後の発言から 20 分しかたっていなければ、行動からは判断しない。1 時間たてば、判断する。</summary>
        [Test]
        public async Task ActionSoonAfterTalk_DoesNotJudge()
        {
            await TalkAsync(At(16, 8, 59));

            await sandbox.ActAsync("本を開く", At(16, 9, 20));
            Assert.That(sandbox.Model.Calls, Is.Empty);

            await sandbox.ActAsync("お茶をいれる", At(16, 10));
            Assert.That(sandbox.Model.Calls.Count, Is.EqualTo(1));
        }

        /// <summary>画面や会話の様子から話しかけられなければ、行動からは判断しない。</summary>
        [Test]
        public async Task ActionWhenStageRefusesSpeech_DoesNotJudge()
        {
            sandbox.Stage.CanSpeak = false;

            await sandbox.ActAsync("本を開く", At(16, 9, 20));

            Assert.That(sandbox.Model.Calls, Is.Empty);
        }

        /// <summary>話しかけられなくても、計画を変えられるなら、考えたことについて判断し、計画を変えるかだけを聞く。</summary>
        [Test]
        public async Task ReflectionSoonAfterTalk_AsksOnlyReplan()
        {
            await TalkAsync(At(16, 9));

            await sandbox.ReflectAsync("星が好きになってきた。", At(16, 9, 20));

            Assert.That(sandbox.Model.Calls.Single().Format.Schema, Does.Contain("replan").And.Not.Contain("speak"));
        }

        /// <summary>話しかけることも、計画を変えることもできなければ、考えたことについても判断しない。</summary>
        [Test]
        public async Task ReflectionWhenNothingIsPossible_DoesNotJudge()
        {
            sandbox.Stage.CanSpeak = false;
            sandbox.Stage.CanReplan = false;

            await sandbox.ReflectAsync("星が好きになってきた。", At(16, 9, 20));

            Assert.That(sandbox.Model.Calls, Is.Empty);
        }

        /// <summary>計画を作り直せなければ、話しかけるかだけを聞く。</summary>
        [Test]
        public async Task ActionWhenCannotReplan_AsksOnlySpeech()
        {
            sandbox.Stage.CanReplan = false;

            await sandbox.ActAsync("本を開く", At(16, 9, 20));

            Assert.That(sandbox.Model.Calls.Single().Format.Schema, Does.Contain("speak").And.Not.Contain("replan"));
        }

        /// <summary>今の様子、最近の発言、選んだ記憶が、頼みに入る。発言は、新しいほうから 10 個までである。</summary>
        [Test]
        public async Task Judge_SendsSceneUtterancesAndMemories()
        {
            for (var i = 1; i <= 12; i++) await sandbox.UtterAsync(ChatSpeaker.User, $"発言 {i} 番", At(15, 20, i));
            sandbox.Recall.Memories = new[]
            {
                new MemoryRecord(sandbox.Persona.Id, MemoryKind.Observation, MemorySource.Action, "窓を拭く", At(15, 10))
            };

            await sandbox.ActAsync("星座の本を開く", At(16, 9, 20));

            var text = sandbox.Model.Calls.Single().Request.Messages.Single().Text;
            Assert.That(text, Does.Contain("# 今\n2026年12月16日（水曜日） 09:20").And.Contain("# 今していること\n星座の本を開く"));
            Assert.That(text, Does.Contain("- 12:00 昼食を作る").And.Contain("- 12/15 10:00 始めたこと: 窓を拭く"));
            Assert.That(text, Does.Contain("発言 3 番").And.Contain("発言 12 番").And.Not.Contain("発言 2 番"));
        }

        /// <summary>発言を読めなければ、判断を頼まず、種類だけをログに出す。</summary>
        [Test]
        public async Task CannotReadUtterances_DoesNotJudge()
        {
            await sandbox.BreakUtterancesAsync();

            await sandbox.ActAsync("本を開く", At(16, 9, 20));

            Assert.That(sandbox.Model.Calls, Is.Empty);
            Assert.That(sandbox.Logs, Does.Contain("[Reacting] 反応を判断できなかった（IOException）。"));
        }

        /// <summary>2 度は始められない。</summary>
        [Test]
        public void Start_Twice_IsRefused()
        {
            Assert.Throws<InvalidOperationException>(() => sandbox.Reactor.Start());
        }

        /// <summary>利用者と 1 往復話したことにする。</summary>
        /// <param name="time">返事をした時刻。</param>
        async Task TalkAsync(DateTime time)
        {
            await sandbox.UtterAsync(ChatSpeaker.User, "おはよう", time.AddMinutes(-1));
            await sandbox.UtterAsync(ChatSpeaker.Character, "おはよう。", time);
        }
    }
}
