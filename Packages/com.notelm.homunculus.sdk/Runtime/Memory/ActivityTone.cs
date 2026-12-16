namespace Hmcs.Memory
{
    /// <summary>記録の調子。記録を並べる画面が、行の目立たせ方を決めるのに使う。種類とは別に持つ。</summary>
    public enum ActivityTone
    {
        /// <summary>ふつうの記録。</summary>
        Normal,

        /// <summary>控えめに出す記録。途中でやめたことや、何も変わらなかったことに使う。</summary>
        Quiet,

        /// <summary>失敗の記録。</summary>
        Failed
    }
}
