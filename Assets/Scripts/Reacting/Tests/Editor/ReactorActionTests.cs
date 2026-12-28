using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Hmcs.Llm;
using Hmcs.Memory;
using Hmcs.Remembering.Tests.Editor;
using NUnit.Framework;
using static Hmcs.Memory.Tests.Editor.DailyPlanSamples;

namespace Hmcs.Reacting.Tests.Editor
{
    /// <summary>判断の答えのとおりに、話しかけ、計画の作り直しを頼むことと、失敗しても止まらないことを確かめる。</summary>
    public sealed class ReactorActionTests
    {
        const string Speech = "星座の本、半分まで読めたよ。";
        const string Reason = "冬の星座を調べたくなったので、15:00 からの散歩を星座の本を読むことに変える";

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

        /// <summary>何もしないという答えなら、話しかけず、計画の作り直しも頼まない。</summary>
        [Test]
        public async Task DoesNothing_WhenAnswerIsNothing()
        {
            sandbox.Model.Reply();

            await sandbox.ActAsync("本を開く", At(16, 9, 20));

            AssertNothingDone();
            Assert.That(sandbox.Logs, Does.Contain("[Reacting] 反応を判断した（観察: 1 件、話しかける: しない、計画を変える: しない）。"));
        }

        /// <summary>話しかけるという答えなら、その文で話しかける。計画の作り直しは頼まない。</summary>
        [Test]
        public async Task Speaks_WhenAnswerSpeaks()
        {
            sandbox.Model.Reply(speech: Speech);

            await sandbox.ActAsync("本を開く", At(16, 9, 20));

            Assert.That(sandbox.Stage.Speeches, Is.EqualTo(new[] { Speech }));
            Assert.That(sandbox.Stage.ReplanReasons, Is.Empty);
        }

        /// <summary>計画を変えるという答えなら、その理由で作り直しを頼む。</summary>
        [Test]
        public async Task Replans_WhenAnswerReplans()
        {
            sandbox.Model.Reply(reason: Reason);

            await sandbox.ReflectAsync("冬の星座を調べたい。", At(16, 9, 20));

            Assert.That(sandbox.Stage.ReplanReasons, Is.EqualTo(new[] { Reason }));
            Assert.That(sandbox.Stage.Speeches, Is.Empty);
        }

        /// <summary>両方を答えたら、作り直しが終わるのを待たずに、話しかける。</summary>
        [Test]
        public async Task SpeaksWithoutWaitingForReplan()
        {
            var gate = new Cysharp.Threading.Tasks.UniTaskCompletionSource();
            sandbox.Stage.ReplanGate = gate;
            sandbox.Model.Reply(Speech, Reason);

            await sandbox.StartActingAsync("本を開く", At(16, 9, 20));
            await MemorySandbox.UntilAsync(() => sandbox.Stage.Speeches.Count == 1);

            Assert.That(sandbox.Stage.ReplanReasons, Is.EqualTo(new[] { Reason }));
            gate.TrySetResult();
            await sandbox.SettleAsync();
        }

        /// <summary>
        /// 判断の答えを待っている間に、利用者が発言を送ったら、話しかけるという答えが届いても、話しかけない。
        /// 計画の作り直しは、頼む。
        /// </summary>
        [Test]
        public async Task UserSpokeWhileJudging_DropsSpeechOnly()
        {
            var gate = sandbox.Model.ReplyLater(Speech, Reason);
            await sandbox.StartActingAsync("本を開く", At(16, 9, 20));
            await MemorySandbox.UntilAsync(() => sandbox.Model.Calls.Count == 1);

            await sandbox.UtterAsync(ChatSpeaker.User, "おはよう", At(16, 9, 20));
            gate.TrySetResult();
            await sandbox.SettleAsync();

            Assert.That(sandbox.Stage.Speeches, Is.Empty);
            Assert.That(sandbox.Stage.ReplanReasons, Is.EqualTo(new[] { Reason }));
            Assert.That(sandbox.Logs, Does.Contain("[Reacting] もう話しかけられなくなっていたので、話しかけなかった。"));
        }

        /// <summary>答えを待っている間に、眠ったか、画面で話しかけられなくなったら、話しかけない。</summary>
        /// <param name="slept">眠ったか。眠っていなければ、画面で話しかけられなくなっている。</param>
        [TestCase(true)]
        [TestCase(false)]
        public async Task SceneChangedWhileJudging_DropsSpeech(bool slept)
        {
            var gate = sandbox.Model.ReplyLater(Speech);
            await sandbox.StartActingAsync("本を開く", At(16, 9, 20));
            await MemorySandbox.UntilAsync(() => sandbox.Model.Calls.Count == 1);

            sandbox.Stage.IsSleeping = slept;
            sandbox.Stage.CanSpeak = slept;
            gate.TrySetResult();
            await sandbox.SettleAsync();

            Assert.That(sandbox.Stage.Speeches, Is.Empty);
        }

        /// <summary>答えを待っている間に、ほかの作り直しが始まったら、作り直しを重ねない。</summary>
        [Test]
        public async Task ReplanStartedWhileJudging_DropsReplan()
        {
            var gate = sandbox.Model.ReplyLater(reason: Reason);
            await sandbox.StartActingAsync("本を開く", At(16, 9, 20));
            await MemorySandbox.UntilAsync(() => sandbox.Model.Calls.Count == 1);

            sandbox.Stage.CanReplan = false;
            gate.TrySetResult();
            await sandbox.SettleAsync();

            Assert.That(sandbox.Stage.ReplanReasons, Is.Empty);
        }

        /// <summary>
        /// 話しかけたあとは、返事がなければ 2 時間たつまで、話しかけるかを聞かず、行動からの判断もしない。
        /// </summary>
        [Test]
        public async Task AfterSpeech_WaitsTwoHoursWithoutAnswer()
        {
            sandbox.Model.Reply(speech: Speech);
            await sandbox.ActAsync("本を開く", At(16, 9));

            await sandbox.ActAsync("お茶をいれる", At(16, 10, 30));
            Assert.That(sandbox.Model.Calls.Count, Is.EqualTo(1));

            await sandbox.ActAsync("窓を拭く", At(16, 11));
            Assert.That(sandbox.Model.Calls.Count, Is.EqualTo(2));
        }

        /// <summary>反応から作り直しを頼んで 2 時間たつまでは、話しかけるかだけを聞く。2 時間たてば、また両方を聞く。</summary>
        [Test]
        public async Task AfterReplan_WaitsTwoHoursToAskAgain()
        {
            sandbox.Model.Reply(reason: Reason);
            await sandbox.ReflectAsync("冬の星座を調べたい。", At(16, 13));

            await sandbox.ActAsync("本を開く", At(16, 14));
            await sandbox.ActAsync("お茶をいれる", At(16, 15));

            Assert.That(sandbox.Model.Calls[1].Format.Schema, Does.Contain("speak").And.Not.Contain("replan"));
            Assert.That(sandbox.Model.Calls[2].Format.Schema, Does.Contain("speak").And.Contain("replan"));
        }

        /// <summary>使えない答えなら、話しかけず、計画も変えない。ログには種類だけを出す。</summary>
        [Test]
        public async Task UnusableAnswer_DoesNothing()
        {
            sandbox.Model.ReplyText($"{{\"speak\": true, \"speech\": \"  \", \"replan\": true, \"reason\": \"{Reason}\"}}");

            await sandbox.ActAsync("本を開く", At(16, 9, 20));

            AssertNothingDone();
            Assert.That(sandbox.Logs, Does.Contain("[Reacting] 反応を判断できなかった（LlmException: UnusableAnswer）。"));
        }

        /// <summary>判断の頼みが失敗しても、頼み直さず、次の判断はふつうに行う。</summary>
        [Test]
        public async Task JudgementFails_DoesNotRetry()
        {
            sandbox.Model.Fail(new LlmException(LlmFailureKind.Temporary, "混んでいます。"));
            sandbox.Model.Reply(speech: Speech);
            await sandbox.ActAsync("本を開く", At(16, 9));
            Assert.That(sandbox.Model.Calls.Count, Is.EqualTo(1));
            Assert.That(sandbox.Logs, Does.Contain("[Reacting] 反応を判断できなかった（LlmException: Temporary）。"));

            await sandbox.ActAsync("お茶をいれる", At(16, 10));

            Assert.That(sandbox.Stage.Speeches, Is.EqualTo(new[] { Speech }));
        }

        /// <summary>話しかけることに失敗しても、作り直しは頼み、例外は外に出ない。作り直しに失敗しても、同じである。</summary>
        [Test]
        public async Task SpeechAndReplanFail_AreOnlyLogged()
        {
            sandbox.Stage.SpeechError = new IOException("書けません。");
            sandbox.Stage.ReplanError = new InvalidOperationException("断られました。");
            sandbox.Model.Reply(Speech, Reason);

            await sandbox.ActAsync("本を開く", At(16, 9, 20));

            Assert.That(sandbox.Stage.Speeches, Is.Empty);
            Assert.That(sandbox.Stage.ReplanReasons, Is.EqualTo(new[] { Reason }));
            Assert.That(sandbox.Logs, Does.Contain("[Reacting] 話しかけられなかった（IOException）。"));
            Assert.That(sandbox.Logs, Does.Contain("[Reacting] 計画の作り直しを頼めなかった（InvalidOperationException）。"));
        }

        /// <summary>判断の途中で 1 日を回すのをやめたら、頼みを取り消し、そのあとに答えが届いても、何もしない。</summary>
        [Test]
        public async Task StoppedWhileJudging_CancelsAndDoesNothing()
        {
            var gate = sandbox.Model.ReplyLater(Speech, Reason);
            await sandbox.StartActingAsync("本を開く", At(16, 9, 20));
            await MemorySandbox.UntilAsync(() => sandbox.Model.Calls.Count == 1);

            sandbox.Stop();
            gate.TrySetResult();
            await sandbox.SettleAsync();

            Assert.That(sandbox.Model.Calls.Single().CancellationToken.IsCancellationRequested, Is.True);
            AssertNothingDone();
            Assert.That(sandbox.Logs, Has.None.StartsWith("[Reacting]"));
        }

        /// <summary>1 日を回すのをやめたあとに届いた記憶からは、判断を始めない。</summary>
        [Test]
        public async Task ObservationAfterStop_DoesNotJudge()
        {
            sandbox.Stop();

            await sandbox.ActAsync("本を開く", At(16, 9, 20));

            Assert.That(sandbox.Model.Calls, Is.Empty);
        }

        /// <summary>話しかけた文も、計画を変える理由も、観察も、頼みの文も、開発用のログに出ない。失敗したときも同じである。</summary>
        /// <param name="fails">話しかけることと、作り直しに失敗するか。</param>
        [TestCase(false)]
        [TestCase(true)]
        public async Task Logs_NeverContainTexts(bool fails)
        {
            sandbox.Stage.SpeechError = fails ? new IOException(Speech) : null;
            sandbox.Stage.ReplanError = fails ? new InvalidOperationException(Reason) : null;
            sandbox.Model.Reply(Speech, Reason);
            sandbox.Model.ReplyText(Speech + Reason);

            await sandbox.ActAsync("ひみつの本を開く", At(16, 9, 20));
            await sandbox.ReflectAsync("ひみつの考え。", At(16, 9, 40));

            var logs = sandbox.Logs.Where(log => log.StartsWith("[Reacting]", StringComparison.Ordinal)).ToArray();
            Assert.That(logs.Length, Is.GreaterThanOrEqualTo(2));
            foreach (var secret in new[] { "半分まで", "冬の星座", "ひみつ", "ミナ", "受け止めること" })
            {
                Assert.That(sandbox.Logs, Has.None.Contains(secret));
            }
        }

        void AssertNothingDone()
        {
            Assert.That(sandbox.Stage.Speeches, Is.Empty);
            Assert.That(sandbox.Stage.ReplanReasons, Is.Empty);
        }
    }
}
