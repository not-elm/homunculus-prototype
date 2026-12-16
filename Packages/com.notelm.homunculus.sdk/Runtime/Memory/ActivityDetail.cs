using System;

namespace Hmcs.Memory
{
    /// <summary>記録の詳しい中身の 1 組。見出しと文からなる。作ったあとは変わらない。</summary>
    public sealed class ActivityDetail
    {
        /// <summary>値を確かめて、組を作る。</summary>
        /// <param name="label">見出し。なければ、空の文か null を渡す。</param>
        /// <param name="text">文。空や空白だけにはできない。</param>
        /// <exception cref="ArgumentException">
        /// 値が決まりに合わない。<see cref="ArgumentException.ParamName"/> が、合わない項目を示す。
        /// </exception>
        public ActivityDetail(string label, string text)
        {
            Label = StorableText.Require(label ?? "", nameof(label));
            Text = StorableText.RequireFilled(text, nameof(text));
        }

        /// <summary>見出し。なければ空の文。null にはならない。</summary>
        public string Label { get; }

        /// <summary>文。空でも空白だけでもない。</summary>
        public string Text { get; }
    }
}
