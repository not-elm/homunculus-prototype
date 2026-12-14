using System;
using System.Threading;
using Cysharp.Threading.Tasks;

namespace Hmcs.Llm
{
    /// <summary>言語モデルに、答えを頼む。</summary>
    /// <remarks>
    /// どのメンバーもメインスレッドから呼ぶ。続きもメインスレッドで動く。
    /// ほかのスレッドから呼ぶと <see cref="InvalidOperationException"/> になり、何も送らない。
    /// 前の頼みが終わるのを待たずに、次を頼んでよい。
    /// 取り消しは、送る前にも、答えを受け取っている途中にも効き、<see cref="OperationCanceledException"/> で終わる。
    /// 失敗しても、自動では送り直さない。
    /// 接続が閉じたあとに呼ぶと <see cref="ObjectDisposedException"/> になる。途中で閉じたときは、取り消しとして終わる。
    /// </remarks>
    public interface ILanguageModel
    {
        /// <summary>決まった形の JSON の答えを頼む。</summary>
        /// <param name="request">モデルへの頼み。</param>
        /// <param name="format">求める答えの形。</param>
        /// <param name="cancellationToken">取り消しの合図。</param>
        /// <returns>最後まで届いた答え。</returns>
        /// <exception cref="ArgumentException">頼みか形が null である。または、形が JSON として読めない。</exception>
        /// <exception cref="LlmException">答えを受け取れない。または、答えが JSON として読めない。</exception>
        /// <remarks>値の範囲や件数のように、形だけでは決まらないことは、呼ぶ側で確かめる。</remarks>
        UniTask<LanguageModelAnswer> GenerateJsonAsync(
            LanguageModelRequest request,
            JsonAnswerFormat format,
            CancellationToken cancellationToken);

        /// <summary>文章の答えを頼み、届いたところから受け取る。</summary>
        /// <param name="request">モデルへの頼み。</param>
        /// <param name="onText">
        /// 届いた部分を、届いた順に受け取る。メインスレッドで呼ばれるので、時間のかかることをしない。
        /// ここで投げた例外は、頼んだ側にそのまま届き、続きは受け取らない。
        /// </param>
        /// <param name="cancellationToken">取り消しの合図。</param>
        /// <returns>最後まで届いた答え。渡した部分を順につないだものと同じになる。</returns>
        /// <exception cref="ArgumentNullException">引数が null である。</exception>
        /// <exception cref="LlmException">答えを最後まで受け取れない。それまでに渡した部分は、取り消されない。</exception>
        UniTask<LanguageModelAnswer> StreamTextAsync(
            LanguageModelRequest request,
            Action<string> onText,
            CancellationToken cancellationToken);
    }
}
