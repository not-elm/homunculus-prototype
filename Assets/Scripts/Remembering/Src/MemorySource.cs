namespace Hmcs.Remembering
{
    /// <summary>記憶の出どころ。重要度の基準の例と、記憶の行の種類を選ぶのに使う。</summary>
    public enum MemorySource
    {
        /// <summary>行動。種類が観察なら始めたこと、種類が考えなら、行動の間に考えたことである。</summary>
        Action,

        /// <summary>利用者との会話。</summary>
        Conversation,

        /// <summary>内省。キャラクターが記憶を振り返って考えたこと。種類が内省の記憶だけが持つ。</summary>
        Reflection
    }
}
