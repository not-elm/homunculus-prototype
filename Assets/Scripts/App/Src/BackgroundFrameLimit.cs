using System;
using UnityEngine;

namespace Hmcs.App
{
    /// <summary>アプリが後ろにある間だけ、画面を描く回数を、1 秒に 30 回までに抑える。前に戻ったら、元の回数に戻す。</summary>
    /// <remarks>メインスレッドから使う。</remarks>
    internal sealed class BackgroundFrameLimit : IDisposable
    {
        /// <summary>後ろにある間の、1 秒に描く回数の上限。</summary>
        const int BackFrameRate = 30;

        /// <summary>抑える前の、描く回数の決まり。抑えていなければ null。</summary>
        int? frontFrameRate;

        /// <summary>前に出たか、後ろに回ったかの知らせを受け始め、今の様子に合わせる。</summary>
        internal void Start()
        {
            Application.focusChanged += UseFocus;
            UseFocus(Application.isFocused);
        }

        /// <summary>描く回数を、アプリが前にあるかに合わせる。</summary>
        /// <param name="isFocused">アプリが前にあるか。</param>
        internal void UseFocus(bool isFocused)
        {
            if (isFocused) Restore();
            else Limit();
        }

        /// <summary>知らせを受けるのをやめ、描く回数を元に戻す。</summary>
        public void Dispose()
        {
            Application.focusChanged -= UseFocus;
            Restore();
        }

        void Limit()
        {
            if (frontFrameRate != null) return;

            var front = Application.targetFrameRate;
            frontFrameRate = front;
            Application.targetFrameRate = front > 0 ? Math.Min(front, BackFrameRate) : BackFrameRate;
        }

        void Restore()
        {
            if (frontFrameRate is not { } front) return;

            Application.targetFrameRate = front;
            frontFrameRate = null;
        }
    }
}
