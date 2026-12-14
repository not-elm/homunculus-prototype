using UnityEngine;

namespace Hmcs.Menu
{
    /// <summary>メニューを出す場所を決める計算。座標は、左上が原点で、下へ行くほど y が大きい。</summary>
    internal static class MenuPlacement
    {
        const float Gap = 12f;

        /// <summary>メニューの左上の位置を決める。頭と胴の右に出し、右に収まらなければ左に出す。画面からははみ出さない。</summary>
        /// <param name="trunk">頭と胴が映っている四角。</param>
        /// <param name="menu">メニューの大きさ。</param>
        /// <param name="panel">画面の大きさ。</param>
        internal static Vector2 Place(Rect trunk, Vector2 menu, Vector2 panel)
        {
            var right = trunk.xMax + Gap;
            var left = trunk.xMin - Gap - menu.x;
            var x = right + menu.x <= panel.x ? right : left;
            return new Vector2(KeepInside(x, menu.x, panel.x), KeepInside(trunk.yMin, menu.y, panel.y));
        }

        static float KeepInside(float start, float length, float limit)
        {
            return Mathf.Max(0f, Mathf.Min(start, limit - length));
        }
    }
}
