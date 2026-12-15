using UnityEngine;

namespace Hmcs.Talk
{
    /// <summary>会話の画面を出す場所を決める計算。座標は、左上が原点で、下へ行くほど y が大きい。</summary>
    internal static class TalkPlacement
    {
        const float Gap = 12f;

        /// <summary>会話の画面の場所を決める。頭と胴の右に出し、右に収まらなければ左に出す。画面からははみ出さない。</summary>
        /// <param name="trunk">頭と胴が映っている四角。</param>
        /// <param name="talk">会話の画面の大きさ。</param>
        /// <param name="entryHeight">入力欄の並びの高さ。入力欄の上の端を、頭と胴の縦の真ん中にそろえる。</param>
        /// <param name="panel">画面の大きさ。</param>
        /// <returns>x は、画面の左の端から、会話の画面の左の端までの距離。y は、画面の下の端から、会話の画面の下の端までの距離。</returns>
        internal static Vector2 Place(Rect trunk, Vector2 talk, float entryHeight, Vector2 panel)
        {
            var right = trunk.xMax + Gap;
            var left = trunk.xMin - Gap - talk.x;
            var x = right + talk.x <= panel.x ? right : left;
            var bottomEdge = Mathf.Max(talk.y, Mathf.Min(trunk.center.y + entryHeight, panel.y));
            return new Vector2(Mathf.Max(0f, Mathf.Min(x, panel.x - talk.x)), panel.y - bottomEdge);
        }
    }
}
