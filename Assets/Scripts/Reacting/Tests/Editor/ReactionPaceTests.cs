using System;
using System.Linq;
using Hmcs.Memory;
using NUnit.Framework;
using static Hmcs.Memory.Tests.Editor.ChatSamples;
using static Hmcs.Memory.Tests.Editor.DailyPlanSamples;

namespace Hmcs.Reacting.Tests.Editor
{
    /// <summary>自分から話しかける間隔が、最後の発言と、返事がなかった回数から決まることを確かめる。</summary>
    public sealed class ReactionPaceTests
    {
        static readonly Guid PersonaId = Guid.NewGuid();

        /// <summary>まだ話したことがなければ、いつでも話しかけてよい。</summary>
        [Test]
        public void NextSpeechTime_NoUtterances_IsAnytime()
        {
            Assert.That(ReactionPace.NextSpeechTime(Array.Empty<ChatUtterance>()), Is.EqualTo(DateTime.MinValue));
        }

        /// <summary>利用者と話し終えたら、最後の返事から 1 時間空ける。</summary>
        [Test]
        public void NextSpeechTime_AfterReply_IsOneHourLater()
        {
            var recent = new[] { FromUser(At(16, 14, 4)), FromCharacter(At(16, 14, 5)) };

            Assert.That(ReactionPace.NextSpeechTime(recent), Is.EqualTo(At(16, 15, 5)));
        }

        /// <summary>利用者の発言が最後なら、その発言から 1 時間空ける。</summary>
        [Test]
        public void NextSpeechTime_UserSpokeLast_IsOneHourLater()
        {
            var recent = new[] { FromCharacter(At(16, 9)), FromUser(At(16, 12)) };

            Assert.That(ReactionPace.NextSpeechTime(recent), Is.EqualTo(At(16, 13)));
        }

        /// <summary>話しかけに返事がなければ、2 時間空ける。前に話していても、話していなくても、同じである。</summary>
        /// <param name="talkedBefore">前に、利用者と 1 往復話しているか。</param>
        [TestCase(true)]
        [TestCase(false)]
        public void NextSpeechTime_OneUnanswered_IsTwoHoursLater(bool talkedBefore)
        {
            var before = talkedBefore ? new[] { FromUser(At(16, 7)), FromCharacter(At(16, 7, 1)) } : Array.Empty<ChatUtterance>();

            var next = ReactionPace.NextSpeechTime(before.Append(FromCharacter(At(16, 9))).ToArray());

            Assert.That(next, Is.EqualTo(At(16, 11)));
        }

        /// <summary>続けて 2 回以上返事がなければ、4 時間空ける。それより延びることはない。</summary>
        /// <param name="unanswered">続けて返事がなかった回数。最後の話しかけは 11 時である。</param>
        [TestCase(2)]
        [TestCase(3)]
        [TestCase(10)]
        public void NextSpeechTime_MoreUnanswered_IsFourHoursLater(int unanswered)
        {
            var recent = Enumerable.Range(0, unanswered).Select(i => FromCharacter(At(16, 11).AddHours(i + 1 - unanswered))).ToArray();

            Assert.That(ReactionPace.NextSpeechTime(recent), Is.EqualTo(At(16, 15)));
        }

        /// <summary>返事がなかったあとでも、利用者が話しかけて、それに返事をしたら、間隔は 1 時間に戻る。</summary>
        [Test]
        public void NextSpeechTime_UserCameBack_ReturnsToOneHour()
        {
            var recent = new[]
            {
                FromCharacter(At(16, 9)), FromCharacter(At(16, 11)), FromUser(At(16, 12)), FromCharacter(At(16, 12, 1))
            };

            Assert.That(ReactionPace.NextSpeechTime(recent), Is.EqualTo(At(16, 13, 1)));
        }

        /// <summary>返事を作れなかったあとの話しかけは、返事と見分けられないので、返事がなかった回数に数えない。</summary>
        [Test]
        public void NextSpeechTime_SpeechAfterFailedReply_CountsAsReply()
        {
            var recent = new[] { FromUser(At(16, 12)), FromCharacter(At(16, 13)) };

            Assert.That(ReactionPace.NextSpeechTime(recent), Is.EqualTo(At(16, 14)));
        }

        static ChatUtterance FromUser(DateTime time)
        {
            return User(PersonaId, "こんにちは", time);
        }

        static ChatUtterance FromCharacter(DateTime time)
        {
            return Character(PersonaId, "やあ。", time);
        }
    }
}
