namespace Hmcs.Remembering
{
    /// <summary>記憶の種類。</summary>
    public enum MemoryKind
    {
        /// <summary>観察。キャラクターに起きたこと、したこと、話したこと。</summary>
        Observation,

        /// <summary>考え。キャラクターが考えたこと。</summary>
        Thought,

        /// <summary>内省。記憶を振り返って、引き出したこと。</summary>
        Reflection
    }
}
