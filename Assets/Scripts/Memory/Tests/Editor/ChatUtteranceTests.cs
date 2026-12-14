using System;
using NUnit.Framework;

namespace Hmcs.Memory.Tests.Editor
{
    /// <summary>発言の値の決まりを確かめる。</summary>
    public sealed class ChatUtteranceTests
    {
        static readonly Guid PersonaId = new Guid("0f8fad5b-d9cb-469f-a165-70867728950e");

        static DateTime Morning => new DateTime(2026, 12, 13, 10, 0, 5);

        /// <summary>渡した 4 つの項目を、そのまま持つ。</summary>
        /// <param name="speaker">話し手。</param>
        [TestCase(ChatSpeaker.User)]
        [TestCase(ChatSpeaker.Character)]
        public void Constructor_Values_AreKept(ChatSpeaker speaker)
        {
            var utterance = new ChatUtterance(PersonaId, speaker, " おはよう🌟\nよく眠れた？ ", Morning);

            Assert.That(utterance.PersonaId, Is.EqualTo(PersonaId));
            Assert.That(utterance.Speaker, Is.EqualTo(speaker));
            Assert.That(utterance.Text, Is.EqualTo(" おはよう🌟\nよく眠れた？ "));
            Assert.That(utterance.Time, Is.EqualTo(Morning));
        }

        /// <summary>時刻の種類は、渡したものによらずにそろう。保存して読み戻したものと、食い違わないようにする。</summary>
        [Test]
        public void Constructor_LocalTime_IsKeptWithoutKind()
        {
            var utterance = new ChatUtterance(
                PersonaId, ChatSpeaker.User, "おはよう", DateTime.SpecifyKind(Morning, DateTimeKind.Local));

            Assert.That(utterance.Time, Is.EqualTo(Morning));
            Assert.That(utterance.Time.Kind, Is.EqualTo(DateTimeKind.Unspecified));
        }

        /// <summary>秒より細かい時刻は、切り捨てる。</summary>
        [Test]
        public void Constructor_FinerThanSecond_IsCutOff()
        {
            Assert.That(Create(Morning.AddSeconds(0.7)).Time, Is.EqualTo(Morning));
            Assert.That(Create(Morning.AddTicks(TimeSpan.TicksPerSecond - 1)).Time, Is.EqualTo(Morning));
            Assert.That(Create(Morning.AddTicks(1)).Time.Ticks, Is.EqualTo(Morning.Ticks));
        }

        /// <summary>文が空か空白だけなら断る。</summary>
        /// <param name="text">空か空白だけの文。</param>
        [TestCase(null)]
        [TestCase("")]
        [TestCase("　\n")]
        public void Constructor_BlankText_IsRejected(string text)
        {
            AssertRejected("text", () => new ChatUtterance(PersonaId, ChatSpeaker.User, text, Morning));
        }

        /// <summary>データベースに正しく残せない文字を含む文は断る。</summary>
        [Test]
        public void Constructor_TextThatCannotBeStored_IsRejected()
        {
            // NOTE: 属性の引数に書くと、壊れた文字はコンパイルのときに別の文字へ変わるので、ここで並べる。
            foreach (var text in new[] { "a\0b", "a\ud83d", "\udf1fa" })
            {
                AssertRejected("text", () => new ChatUtterance(PersonaId, ChatSpeaker.Character, text, Morning));
            }
        }

        /// <summary>話し手が、決まった 2 つのどちらでもなければ断る。</summary>
        /// <param name="speaker">決まっていない話し手の番号。</param>
        [TestCase(-1)]
        [TestCase(2)]
        public void Constructor_UndefinedSpeaker_IsRejected(int speaker)
        {
            AssertRejected("speaker", () => new ChatUtterance(PersonaId, (ChatSpeaker)speaker, "おはよう", Morning));
        }

        /// <summary>キャラクターの ID が空なら断る。</summary>
        [Test]
        public void Constructor_EmptyPersonaId_IsRejected()
        {
            AssertRejected("personaId", () => new ChatUtterance(Guid.Empty, ChatSpeaker.User, "おはよう", Morning));
        }

        static ChatUtterance Create(DateTime time)
        {
            return new ChatUtterance(PersonaId, ChatSpeaker.User, "おはよう", time);
        }

        static void AssertRejected(string expectedParamName, TestDelegate create)
        {
            var error = Assert.Catch<ArgumentException>(create);

            Assert.That(error.ParamName, Is.EqualTo(expectedParamName));
        }
    }
}
