namespace Hmcs.Llm.OpenAI
{
    /// <summary>ブラウザーが持って戻ってきた結果。</summary>
    internal sealed class SignInCallbackResult
    {
        /// <summary>読んだ項目から作る。</summary>
        /// <param name="code">鍵と引き換える番号。断られたなら null。</param>
        /// <param name="clientId">渡された、アプリの番号。なければ null。</param>
        /// <param name="error">断られた理由の名前。断られていなければ null。</param>
        internal SignInCallbackResult(string code, string clientId, string error)
        {
            Code = code;
            ClientId = clientId;
            Error = error;
        }

        /// <summary>鍵と引き換える番号。断られたなら null。</summary>
        internal string Code { get; }

        /// <summary>渡された、アプリの番号。なければ null。</summary>
        internal string ClientId { get; }

        /// <summary>断られた理由の名前。断られていなければ null。</summary>
        internal string Error { get; }
    }
}
