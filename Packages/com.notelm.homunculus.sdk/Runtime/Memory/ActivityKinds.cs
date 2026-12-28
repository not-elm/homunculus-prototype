namespace Hmcs.Memory
{
    /// <summary>記録の種類の名前のうち、アプリが決めているもの。</summary>
    /// <remarks>
    /// 種類は名前で持つ。ここにない名前でも、<see cref="ActivityRecord"/> の名前の決まりに合えば、保存して読み戻せる。
    /// </remarks>
    public static class ActivityKinds
    {
        /// <summary>キャラクターがした行動。始めたことと、終えたことを、アプリが書く。</summary>
        public const string Action = "action";

        /// <summary>実行中の行動が、自分で書いた文。</summary>
        public const string ActionNote = "action-note";

        /// <summary>計画を作ったこと、作り直したこと。</summary>
        public const string Plan = "plan";

        /// <summary>人物像を変えたこと。今は、目標を書き換えたこと。</summary>
        public const string Persona = "persona";

        /// <summary>キャラクターが、起きたことを受けて、自分からしたこと。今は、利用者に話しかけたこと。</summary>
        public const string Reaction = "reaction";
    }
}
