using UnityEngine;

namespace Hmcs.PlanView
{
    /// <summary>計画の画面を出す場所を決める計算。座標は、左上が原点で、下へ行くほど y が大きい。</summary>
    internal static class PlanPanelPlacement
    {
        const float Gap = 12f;

        /// <summary>計画の画面の場所を決める。頭と胴の左に出し、左に収まらなければ右に出す。画面からははみ出さない。</summary>
        /// <param name="trunk">頭と胴が映っている四角。</param>
        /// <param name="size">計画の画面の大きさ。</param>
        /// <param name="panel">画面の大きさ。</param>
        /// <returns>計画の画面の、左上の位置。</returns>
        internal static Vector2 Place(Rect trunk, Vector2 size, Vector2 panel)
        {
            var left = trunk.xMin - Gap - size.x;
            var x = left >= 0f ? left : trunk.xMax + Gap;
            var y = Mathf.Min(trunk.yMin, panel.y - size.y);
            return new Vector2(Mathf.Max(0f, Mathf.Min(x, panel.x - size.x)), Mathf.Max(0f, y));
        }
    }
}
