using System;
using NUnit.Framework;

namespace Hmcs.Talk.Tests.Editor
{
    /// <summary>話しかけの吹き出しが、前にある時間の合計が 10 分になるか、話しかけてから 4 時間たつまで残ることを確かめる。</summary>
    public sealed class SpeechStayTests
    {
        static readonly DateTime SpokenAt = new DateTime(2026, 12, 16, 9, 0, 0);

        DateTime now;
        SpeechStay stay;

        /// <summary>テストごとに、9 時に話しかけたところから始める。</summary>
        [SetUp]
        public void SetUp()
        {
            now = SpokenAt;
            stay = new SpeechStay(SpokenAt);
        }

        /// <summary>前に出したままなら、10 分で終わる。</summary>
        [Test]
        public void Advance_InFront_EndsAfterTenMinutes()
        {
            Assert.That(Pass(TimeSpan.FromSeconds(599), true), Is.False);
            Assert.That(Pass(TimeSpan.FromSeconds(1), true), Is.True);
        }

        /// <summary>後ろにある 1 時間は数えない。前に出してから 10 分で終わる。</summary>
        [Test]
        public void Advance_BehindForAnHour_CountsOnlyInFront()
        {
            Assert.That(Pass(TimeSpan.FromMinutes(4), true), Is.False);
            Assert.That(Pass(TimeSpan.FromHours(1), false), Is.False);
            Assert.That(Pass(TimeSpan.FromSeconds(359), true), Is.False);
            Assert.That(Pass(TimeSpan.FromSeconds(1), true), Is.True);
        }

        /// <summary>後ろにあるままなら、話しかけてから 4 時間で終わる。</summary>
        [Test]
        public void Advance_Behind_EndsAfterFourHours()
        {
            Assert.That(Pass(TimeSpan.FromSeconds(4 * 3600 - 1), false), Is.False);
            Assert.That(Pass(TimeSpan.FromSeconds(1), false), Is.True);
        }

        /// <summary>前に出したまま PC が 1 時間眠っても、眠っていた時間を、見ていた時間に入れない。</summary>
        [Test]
        public void Advance_AfterSleepOfPc_StillRemains()
        {
            now = now.AddHours(1);

            Assert.That(stay.Advance(now, true), Is.False);
        }

        /// <summary>時計が戻っても、見ていた時間は減らない。</summary>
        [Test]
        public void Advance_ClockTurnedBack_KeepsSeenTime()
        {
            Pass(TimeSpan.FromMinutes(9), true);
            now = now.AddMinutes(-30);
            stay.Advance(now, true);

            Assert.That(Pass(TimeSpan.FromSeconds(59), true), Is.False);
            Assert.That(Pass(TimeSpan.FromSeconds(1), true), Is.True);
        }

        /// <summary>1 秒ずつ時間を進め、最後に終わったかを返す。</summary>
        /// <param name="duration">進める長さ。</param>
        /// <param name="isInFront">アプリが前にあるか。</param>
        bool Pass(TimeSpan duration, bool isInFront)
        {
            var ended = false;
            for (var i = 0; i < duration.TotalSeconds; i++)
            {
                now = now.AddSeconds(1);
                ended = stay.Advance(now, isInFront);
            }

            return ended;
        }
    }
}
