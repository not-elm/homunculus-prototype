using System;
using System.Collections.Generic;
using NUnit.Framework;

namespace Hmcs.Llm.Tests.Editor
{
    /// <summary>頼みが、決まりに合わない値では作れないことを確かめる。</summary>
    public sealed class LanguageModelRequestTests
    {
        /// <summary>やり取りが空なら、作れない。</summary>
        [Test]
        public void Constructor_NoMessages_Throws()
        {
            var error = Assert.Throws<ArgumentException>(() => _ = new LanguageModelRequest("指示", Array.Empty<ChatMessage>()));

            Assert.That(error.ParamName, Is.EqualTo("messages"));
        }

        /// <summary>null の発言が混じっていたら、作れない。</summary>
        [Test]
        public void Constructor_NullMessage_Throws()
        {
            var error = Assert.Throws<ArgumentException>(() => _ = new LanguageModelRequest("指示", new ChatMessage[] { null }));

            Assert.That(error.ParamName, Is.EqualTo("messages"));
        }

        /// <summary>指示や並びが null なら、作れない。</summary>
        [Test]
        public void Constructor_NullArgument_Throws()
        {
            var messages = new[] { new ChatMessage(ChatRole.User, "おはよう") };

            Assert.Throws<ArgumentNullException>(() => _ = new LanguageModelRequest(null, messages));
            Assert.Throws<ArgumentNullException>(() => _ = new LanguageModelRequest("指示", null));
        }

        /// <summary>渡した並びをあとから変えても、頼みは変わらない。</summary>
        [Test]
        public void Messages_SourceChangedLater_StaysSame()
        {
            var source = new List<ChatMessage> { new ChatMessage(ChatRole.User, "おはよう") };
            var request = new LanguageModelRequest("指示", source);

            source.Clear();

            Assert.That(request.Messages.Count, Is.EqualTo(1));
        }

        /// <summary>文が null の発言も、決まっていない話し手の発言も、作れない。</summary>
        [Test]
        public void ChatMessage_InvalidArgument_Throws()
        {
            Assert.Throws<ArgumentNullException>(() => _ = new ChatMessage(ChatRole.User, null));
            Assert.Throws<ArgumentOutOfRangeException>(() => _ = new ChatMessage((ChatRole)99, "おはよう"));
        }
    }
}
