using System.Threading;
using System.Threading.Tasks;
using Hmcs.Llm.OpenAI;

namespace Hmcs.Llm.Tests.Player
{
    /// <summary>いつも同じ鍵を渡す、サインインの代わり。</summary>
    internal sealed class FixedAccess : IChatGptAccess
    {
        readonly string token;

        /// <summary>渡す鍵を決める。</summary>
        /// <param name="token">渡す鍵。</param>
        internal FixedAccess(string token)
        {
            this.token = token;
        }

        /// <inheritdoc />
        public Task<string> GetTokenAsync(string rejected, CancellationToken cancellationToken)
        {
            return Task.FromResult(token);
        }

        /// <inheritdoc />
        public void NoteUsage(bool isLimited)
        {
        }
    }
}
