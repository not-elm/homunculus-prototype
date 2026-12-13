using System.Linq;
using System.Threading;
using Hmcs.Llm;

namespace Hmcs.Planning.Tests.Editor
{
    /// <summary>偽の AI が受けた、1 回の頼み。</summary>
    internal sealed class FakeCall
    {
        /// <summary>受け取ったものから作る。</summary>
        internal FakeCall(LanguageModelRequest request, JsonAnswerFormat format, CancellationToken cancellationToken)
        {
            Request = request;
            Format = format;
            CancellationToken = cancellationToken;
        }

        /// <summary>頼みの中身。</summary>
        internal LanguageModelRequest Request { get; }

        /// <summary>求められた答えの形。</summary>
        internal JsonAnswerFormat Format { get; }

        /// <summary>頼みを取り消すためのもの。</summary>
        internal CancellationToken CancellationToken { get; }

        /// <summary>計画の材料の文。</summary>
        internal string Material => Request.Messages.Single().Text;
    }
}
