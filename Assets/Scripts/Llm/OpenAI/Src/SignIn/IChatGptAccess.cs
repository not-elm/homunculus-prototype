using System;
using System.Threading;
using System.Threading.Tasks;

namespace Hmcs.Llm.OpenAI
{
    /// <summary>契約枠で頼むための鍵を渡し、頼んだ結果を受け取る。</summary>
    /// <remarks>どのメンバーも、どのスレッドから呼んでもよい。</remarks>
    internal interface IChatGptAccess
    {
        /// <summary>今使える鍵をもらう。切れそうなら、新しくしてから渡す。</summary>
        /// <param name="rejected">接続先に断られた鍵。なければ null。これと同じ鍵は渡さない。</param>
        /// <param name="cancellationToken">待つのをやめる合図。始めた更新は、やめずに終わらせる。</param>
        /// <exception cref="LlmException">サインインしていないか、鍵を新しくできない。</exception>
        /// <exception cref="OperationCanceledException">取り消された。</exception>
        Task<string> GetTokenAsync(string rejected, CancellationToken cancellationToken);

        /// <summary>契約枠の上限で断られたか、頼みが成功したことを伝える。</summary>
        /// <param name="isLimited">上限で断られたなら真。成功したなら偽。</param>
        void NoteUsage(bool isLimited);
    }
}
