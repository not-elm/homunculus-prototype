using System;

namespace Hmcs.Llm
{
    /// <summary>やり取りの中の、1 つの発言。</summary>
    public sealed class ChatMessage
    {
        /// <summary>話し手と文から、発言を作る。</summary>
        /// <param name="role">話し手。</param>
        /// <param name="text">発言の文。</param>
        /// <exception cref="ArgumentException">話し手が決まったものではないか、文が null である。</exception>
        public ChatMessage(ChatRole role, string text)
        {
            Role = Enum.IsDefined(typeof(ChatRole), role)
                ? role
                : throw new ArgumentOutOfRangeException(nameof(role), role, "決まっている話し手ではありません。");
            Text = text ?? throw new ArgumentNullException(nameof(text));
        }

        /// <summary>話し手。</summary>
        public ChatRole Role { get; }

        /// <summary>文。</summary>
        public string Text { get; }
    }
}
