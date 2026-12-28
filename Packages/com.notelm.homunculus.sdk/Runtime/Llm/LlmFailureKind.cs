namespace Hmcs.Llm
{
    /// <summary>頼んだことを終えられなかったときの、呼ぶ側の動きが変わる種類。</summary>
    public enum LlmFailureKind
    {
        /// <summary>待てば直る。混雑、通信の失敗、時間切れなど。</summary>
        Temporary,

        /// <summary>利用者の手当てが要る。サインインしていない、使えないアカウントやモデル、残高の不足など。</summary>
        NeedsUserAction,

        /// <summary>頼み方の誤り。同じ頼みを繰り返しても直らない。</summary>
        InvalidRequest,

        /// <summary>使えない答え。断られた、途中で終わった、求めた形と違うなど。</summary>
        UnusableAnswer,

        /// <summary>利用の上限に達した。いつ明けるかは分からないが、待てば明ける。</summary>
        UsageLimitReached
    }
}
