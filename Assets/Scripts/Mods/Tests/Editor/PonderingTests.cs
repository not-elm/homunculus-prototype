using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using Hmcs.Mods.BuiltIn;
using NUnit.Framework;

namespace Hmcs.Mods.Tests.Editor
{
    /// <summary>考えごとが、何を、いつ、何回考えさせ、何をログに書くかを確かめる。</summary>
    public sealed class PonderingTests
    {
        const string Detail = "土星の環がどうして消えないのかを考える";
        const string First = "氷の粒が、落ちる速さで回り続けているからだと気づいた。";
        const string Second = "粒どうしがぶつかって、少しずつ減っているのかもしれない。";
        const string Third = "いつか消えるなら、今見られるのは運がいい。";
        const string AnyConcern = "今、いちばん気になっていること。";
        const int TopicLimit = 4000;

        /// <summary>始めたらすぐに、待たずに、することについて考えさせる。</summary>
        [Test]
        public void RunAsync_AtStart_ThinksAboutDetailWithoutWaiting()
        {
            var context = new FakeActionContext(Detail, First);
            var delay = new HeldDelay();

            new Pondering(context, delay.WaitAsync).RunAsync(CancellationToken.None).Forget();

            Assert.That(context.Topics, Is.EqualTo(new[] { Detail }));
        }

        /// <summary>することが決まっていなければ、今いちばん気になっていることを考えさせる。</summary>
        /// <param name="detail">この実行ですること。</param>
        [TestCase("")]
        [TestCase(" 　\n")]
        public void RunAsync_BlankDetail_ThinksAboutCurrentConcern(string detail)
        {
            var context = new FakeActionContext(detail, First);

            new Pondering(context, new HeldDelay().WaitAsync).RunAsync(CancellationToken.None).Forget();

            Assert.That(context.Topics, Is.EqualTo(new[] { AnyConcern }));
        }

        /// <summary>することと前の考えが長くても、どの回も、先頭から、口の上限に収まる長さだけを考えさせる。</summary>
        [Test]
        public async Task RunAsync_VeryLongTexts_KeepsEveryTopicWithinLimit()
        {
            var longDetail = new string('星', 5000);
            var context = new FakeActionContext(longDetail, new string('環', 5000), null, null);

            await new Pondering(context, PassAsync).RunAsync(CancellationToken.None);

            Assert.That(context.Topics, Has.Count.EqualTo(3).And.All.Length.LessThanOrEqualTo(TopicLimit));
            Assert.That(context.Topics, Is.All.StartWith("星星星"));
            Assert.That(longDetail, Does.StartWith(context.Topics[0]));
            Assert.That(context.Topics[1], Does.Contain("環環環"));
        }

        /// <summary>長い文を縮めるとき、2 つで 1 文字になる文字を、途中で切らない。</summary>
        /// <param name="lead">前に置く、1 つで 1 文字になる文字の数。</param>
        [TestCase(0)]
        [TestCase(1)]
        public void RunAsync_LongDetailOfSurrogatePairs_DoesNotSplitPair(int lead)
        {
            var detail = new string('a', lead) + string.Concat(Enumerable.Repeat("🪐", 2500));
            var context = new FakeActionContext(detail, First);

            new Pondering(context, new HeldDelay().WaitAsync).RunAsync(CancellationToken.None).Forget();

            Assert.That(char.IsHighSurrogate(context.Topics[0][^1]), Is.False);
        }

        /// <summary>考えを受け取ってから 20 分たつまでは、次を考えさせない。たったら、することと、前の考えを入れて、その先を考えさせる。</summary>
        [Test]
        public void RunAsync_AfterInterval_ThinksFurtherFromPreviousThought()
        {
            var context = new FakeActionContext(Detail, First, Second);
            var delay = new HeldDelay();

            new Pondering(context, delay.WaitAsync).RunAsync(CancellationToken.None).Forget();
            var beforeInterval = context.Topics.Count;
            delay.Pass();

            Assert.That(beforeInterval, Is.EqualTo(1));
            Assert.That(delay.Requests[0], Is.EqualTo(TimeSpan.FromMinutes(20)));
            Assert.That(context.Topics, Has.Count.EqualTo(2));
            Assert.That(context.Topics[1], Does.StartWith(Detail).And.Contain("その先を考える").And.Contain(First));
        }

        /// <summary>考えさせるのは 3 回までで、3 回目は、2 回目の考えの先になる。</summary>
        [Test]
        public async Task RunAsync_LongRun_ThinksThreeTimes()
        {
            var context = new FakeActionContext(Detail, First, Second, Third);

            await new Pondering(context, PassAsync).RunAsync(CancellationToken.None);

            Assert.That(context.Topics, Has.Count.EqualTo(3));
            Assert.That(context.Topics[2], Does.Contain(Second).And.Not.Contain(First));
        }

        /// <summary>考えられなかった回も数に入れ、次の回に、同じことを、もう一度考えさせる。</summary>
        [Test]
        public async Task RunAsync_NoThought_AsksSameTopicAgainAndCountsRound()
        {
            var context = new FakeActionContext(Detail, null, First, null);

            await new Pondering(context, PassAsync).RunAsync(CancellationToken.None);

            Assert.That(context.Topics, Has.Count.EqualTo(3));
            Assert.That(context.Topics[1], Is.EqualTo(context.Topics[0]));
        }

        /// <summary>2 回目に考えられなければ、3 回目は、1 回目の考えの先を、もう一度考えさせる。</summary>
        [Test]
        public async Task RunAsync_NoThoughtInSecondRound_KeepsFirstThoughtAsPrevious()
        {
            var context = new FakeActionContext(Detail, First, null, Third);

            await new Pondering(context, PassAsync).RunAsync(CancellationToken.None);

            Assert.That(context.Topics[2], Is.EqualTo(context.Topics[1]).And.Contain(First));
        }

        /// <summary>考えるたびに、「思ったこと: 」に続けて、考えの文をログに書く。考えられなかった回は、何も書かない。</summary>
        [Test]
        public async Task RunAsync_Thoughts_AreWrittenToLog()
        {
            var context = new FakeActionContext(Detail, First, null, Third);

            await new Pondering(context, PassAsync).RunAsync(CancellationToken.None);

            Assert.That(context.Notes, Is.EqualTo(new[] { "思ったこと: " + First, "思ったこと: " + Third }));
        }

        /// <summary>考えの文の改行は、空白に替えて、1 つの段落にする。</summary>
        /// <param name="lineBreak">改行の書き方。</param>
        [TestCase("\n")]
        [TestCase("\r\n")]
        [TestCase("\n\n")]
        public void RunAsync_ThoughtWithLineBreaks_IsLoggedAsOneParagraph(string lineBreak)
        {
            var context = new FakeActionContext(Detail, First + lineBreak + Second + "\n");

            new Pondering(context, new HeldDelay().WaitAsync).RunAsync(CancellationToken.None).Forget();

            Assert.That(context.Notes, Is.EqualTo(new[] { "思ったこと: " + First + " " + Second }));
        }

        /// <summary>次を待っている間に取り消されたら、すぐに取り消しとして終わり、もう考えさせない。</summary>
        [Test]
        public async Task RunAsync_CanceledWhileWaiting_EndsWithoutThinkingAgain()
        {
            var context = new FakeActionContext(Detail, First);
            using var stop = new CancellationTokenSource();

            var pondering = new Pondering(context, new HeldDelay().WaitAsync).RunAsync(stop.Token);
            var statusBefore = pondering.Status;
            stop.Cancel();
            var wasCanceled = await pondering.SuppressCancellationThrow();

            Assert.That(statusBefore, Is.EqualTo(UniTaskStatus.Pending));
            Assert.That(wasCanceled, Is.True);
            Assert.That(context.Topics, Has.Count.EqualTo(1));
        }

        static UniTask PassAsync(TimeSpan duration, CancellationToken cancellationToken)
        {
            return UniTask.CompletedTask;
        }

        /// <summary>頼まれた長さを覚え、テストが進めるまで終わらない待ち。</summary>
        sealed class HeldDelay
        {
            UniTaskCompletionSource held;

            /// <summary>頼まれた待ちの長さ。頼まれた順に並ぶ。</summary>
            internal List<TimeSpan> Requests { get; } = new List<TimeSpan>();

            /// <summary>頼まれた長さを覚えて待つ。</summary>
            /// <param name="duration">待つ長さ。</param>
            /// <param name="cancellationToken">取り消しの合図。</param>
            internal UniTask WaitAsync(TimeSpan duration, CancellationToken cancellationToken)
            {
                Requests.Add(duration);
                held = new UniTaskCompletionSource();
                return held.Task.AttachExternalCancellation(cancellationToken);
            }

            /// <summary>待ちを終わらせる。</summary>
            internal void Pass()
            {
                held.TrySetResult();
            }
        }
    }
}
