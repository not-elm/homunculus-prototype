using System;

namespace Hmcs.Llm
{
    /// <summary>頼んだことを、終えられなかった。</summary>
    /// <remarks>文には、API キーも、頼んだ文章も、モデルの答えも入れない。</remarks>
    public sealed class LlmException : Exception
    {
        /// <summary>失敗の種類と説明から作る。</summary>
        /// <param name="kind">失敗の種類。</param>
        /// <param name="message">失敗の説明。</param>
        /// <param name="innerException">元になった例外。なければ null。</param>
        /// <param name="retryAfter">接続先が知らせた、次に頼むまでに待つ時間。知らせがなければ null。</param>
        /// <param name="usage">接続先が知らせた、使った量。知らせがなければ null。</param>
        public LlmException(
            LlmFailureKind kind,
            string message,
            Exception innerException = null,
            TimeSpan? retryAfter = null,
            TokenUsage usage = null) : base(message, innerException)
        {
            Kind = kind;
            RetryAfter = retryAfter;
            Usage = usage;
        }

        /// <summary>失敗の種類。</summary>
        public LlmFailureKind Kind { get; }

        /// <summary>接続先が知らせた、次に頼むまでに待つ時間。知らせがなければ null。</summary>
        public TimeSpan? RetryAfter { get; }

        /// <summary>接続先が知らせた、使った量。知らせがなければ null。</summary>
        public TokenUsage Usage { get; }
    }
}
