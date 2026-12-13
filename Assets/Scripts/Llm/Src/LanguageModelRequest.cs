using System;
using System.Collections.Generic;
using System.Linq;

namespace Hmcs.Llm
{
    /// <summary>言語モデルへの、1 回の頼み。作ったあとは変わらない。</summary>
    public sealed class LanguageModelRequest
    {
        /// <summary>指示とやり取りから、頼みを作る。</summary>
        /// <param name="instructions">どう振る舞ってほしいかという、モデルへの指示。</param>
        /// <param name="messages">利用者と AI の発言。古い順に並べる。1 つ以上要る。</param>
        /// <exception cref="ArgumentException">
        /// 指示が null か、やり取りが空である。<see cref="ArgumentException.ParamName"/> が、合わない項目を示す。
        /// </exception>
        public LanguageModelRequest(string instructions, IReadOnlyList<ChatMessage> messages)
        {
            Instructions = instructions ?? throw new ArgumentNullException(nameof(instructions));
            Messages = CopyFilled(messages, nameof(messages));
        }

        /// <summary>モデルへの指示。</summary>
        public string Instructions { get; }

        /// <summary>やり取り。古い順に並ぶ。</summary>
        public IReadOnlyList<ChatMessage> Messages { get; }

        static IReadOnlyList<ChatMessage> CopyFilled(IReadOnlyList<ChatMessage> messages, string paramName)
        {
            if (messages == null) throw new ArgumentNullException(paramName);
            if (messages.Count == 0) throw new ArgumentException("発言が 1 つ以上要ります。", paramName);
            if (messages.Contains(null)) throw new ArgumentException("null の発言が混じっています。", paramName);

            return Array.AsReadOnly(messages.ToArray());
        }
    }
}
