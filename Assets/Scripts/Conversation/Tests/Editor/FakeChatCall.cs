using System.Linq;
using System.Threading;
using Hmcs.Llm;

namespace Hmcs.Conversation.Tests.Editor
{
    /// <summary>偽の AI が受けた、1 回の頼み。</summary>
    internal sealed class FakeChatCall
    {
        /// <summary>受けた頼みと、取り消しの合図から作る。</summary>
        /// <param name="request">受けた頼み。</param>
        /// <param name="cancellationToken">取り消しの合図。</param>
        internal FakeChatCall(LanguageModelRequest request, CancellationToken cancellationToken)
        {
            Request = request;
            CancellationToken = cancellationToken;
        }

        /// <summary>受けた頼み。</summary>
        internal LanguageModelRequest Request { get; }

        /// <summary>頼みと一緒に受けた、取り消しの合図。</summary>
        internal CancellationToken CancellationToken { get; }

        /// <summary>頼みの中の指示。</summary>
        internal string Instructions => Request.Instructions;

        /// <summary>比べやすいように、頼みの中の発言を、話し手と文の組にする。</summary>
        internal (ChatRole Role, string Text)[] Messages =>
            Request.Messages.Select(message => (message.Role, message.Text)).ToArray();
    }
}
