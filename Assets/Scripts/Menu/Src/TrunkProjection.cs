using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace Hmcs.Menu
{
    /// <summary>頭と胴の当たり判定が、画面のどこに映っているかを調べる。</summary>
    internal static class TrunkProjection
    {
        /// <summary>頭と胴が映っている範囲を囲む四角を、パネルの座標で返す。</summary>
        /// <param name="trunk">頭と胴の当たり判定。1 つ以上ある。</param>
        /// <param name="panel">座標を合わせるパネル。</param>
        /// <param name="camera">キャラクターを映しているカメラ。</param>
        internal static Rect ToPanelRect(IReadOnlyList<Collider> trunk, IPanel panel, Camera camera)
        {
            var min = Vector2.positiveInfinity;
            var max = Vector2.negativeInfinity;
            foreach (var part in trunk)
            {
                for (var corner = 0; corner < 8; corner++)
                {
                    var place = RuntimePanelUtils.CameraTransformWorldToPanel(panel, CornerOf(part.bounds, corner), camera);
                    min = Vector2.Min(min, place);
                    max = Vector2.Max(max, place);
                }
            }

            return Rect.MinMaxRect(min.x, min.y, max.x, max.y);
        }

        static Vector3 CornerOf(Bounds bounds, int corner)
        {
            return new Vector3(
                (corner & 1) == 0 ? bounds.min.x : bounds.max.x,
                (corner & 2) == 0 ? bounds.min.y : bounds.max.y,
                (corner & 4) == 0 ? bounds.min.z : bounds.max.z);
        }
    }
}
