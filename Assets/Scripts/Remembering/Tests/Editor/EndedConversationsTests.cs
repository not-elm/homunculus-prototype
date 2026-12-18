using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using static Hmcs.Memory.Tests.Editor.ChatSamples;

namespace Hmcs.Remembering.Tests.Editor
{
    /// <summary>まだ記憶にしていない発言を、区切りで会話に分け、まとめてよい会話を選ぶことを確かめる。</summary>
    public sealed class EndedConversationsTests
    {
        static readonly Guid PersonaId = new Guid("b1c9a3e0-5d1e-4a43-9c7b-2f0b8f5e6d11");

        /// <summary>最後の発言に区切りがあれば、すべての発言を 1 つの会話としてまとめてよい。</summary>
        [Test]
        public void Find_EndAtLast_ReturnsWholeConversation()
        {
            var utterances = new[] { Say(1, 14, 0), Say(2, 14, 2), Say(3, 14, 5, true) };

            Assert.That(SeqsOf(EndedConversations.Find(utterances)), Is.EqualTo(new[] { new long[] { 1, 2, 3 } }));
        }

        /// <summary>区切りがなければ、時間がどれだけあいていても、まとめない。</summary>
        [Test]
        public void Find_NoEnd_ReturnsNothing()
        {
            var utterances = new[] { Say(1, 14, 0), Say(2, 18, 0), Say(3, 23, 59) };

            Assert.That(EndedConversations.Find(utterances), Is.Empty);
        }

        /// <summary>区切りが 2 つあれば、2 つの会話を、古い順に別々にまとめてよい。</summary>
        [Test]
        public void Find_TwoEnds_ReturnsBothSeparately()
        {
            var utterances = new[] { Say(1, 14, 0), Say(2, 14, 1, true), Say(3, 14, 2, true) };

            Assert.That(SeqsOf(EndedConversations.Find(utterances)), Is.EqualTo(new[] { new long[] { 1, 2 }, new long[] { 3 } }));
        }

        /// <summary>最後の区切りより後の発言は、続いている会話なので、まとめない。</summary>
        [Test]
        public void Find_AfterLastEnd_IsNotReturned()
        {
            var utterances = new[] { Say(1, 14, 0), Say(2, 14, 1, true), Say(3, 14, 30) };

            Assert.That(SeqsOf(EndedConversations.Find(utterances)), Is.EqualTo(new[] { new long[] { 1, 2 } }));
        }

        /// <summary>発言の間が大きくあいていても、区切りがなければ、同じ会話にする。</summary>
        [Test]
        public void Find_LongGapWithoutEnd_StaysOneConversation()
        {
            var utterances = new[] { Say(1, 14, 0), Say(2, 18, 0, true) };

            Assert.That(SeqsOf(EndedConversations.Find(utterances)), Is.EqualTo(new[] { new long[] { 1, 2 } }));
        }

        /// <summary>発言がなければ、まとめる会話もない。</summary>
        [Test]
        public void Find_NoUtterances_ReturnsNothing()
        {
            Assert.That(EndedConversations.Find(Array.Empty<NumberedUtterance>()), Is.Empty);
        }

        /// <summary>12 月 16 日の、番号を文にした利用者の発言を作る。</summary>
        /// <param name="seq">発言の番号。</param>
        /// <param name="hour">発言の時。</param>
        /// <param name="minute">発言の分。</param>
        /// <param name="endsConversation">この発言で会話が区切られているか。</param>
        static NumberedUtterance Say(long seq, int hour, int minute, bool endsConversation = false)
        {
            return new NumberedUtterance(seq, User(PersonaId, $"発言 {seq}", AtSecond(16, hour, minute, 0)), endsConversation);
        }

        static long[][] SeqsOf(IReadOnlyList<IReadOnlyList<NumberedUtterance>> conversations)
        {
            return conversations.Select(conversation => conversation.Select(item => item.Seq).ToArray()).ToArray();
        }
    }
}
