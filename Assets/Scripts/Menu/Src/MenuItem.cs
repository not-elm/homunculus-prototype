using System;

namespace Hmcs.Menu
{
    /// <summary>メニューの項目。表示する名前と、選ばれたときの処理と、出すかどうかの条件を持つ。</summary>
    internal sealed class MenuItem
    {
        /// <summary>項目を作る。</summary>
        /// <param name="label">表示する名前。</param>
        /// <param name="onSelected">選ばれたときの処理。</param>
        /// <param name="isShown">項目を出すかを返す処理。いつも出すなら null。</param>
        /// <exception cref="ArgumentException">名前が空か、空白だけである。</exception>
        internal MenuItem(string label, Action onSelected, Func<bool> isShown)
        {
            if (string.IsNullOrWhiteSpace(label)) throw new ArgumentException("項目の名前が空です。", nameof(label));

            Label = label;
            OnSelected = onSelected ?? throw new ArgumentNullException(nameof(onSelected));
            IsShown = isShown ?? (() => true);
        }

        /// <summary>表示する名前。</summary>
        internal string Label { get; }

        /// <summary>選ばれたときの処理。</summary>
        internal Action OnSelected { get; }

        /// <summary>項目を出すかを返す処理。</summary>
        internal Func<bool> IsShown { get; }
    }
}
