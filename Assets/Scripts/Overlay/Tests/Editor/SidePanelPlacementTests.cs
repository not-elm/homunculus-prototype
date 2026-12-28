using NUnit.Framework;
using UnityEngine;

namespace Hmcs.Overlay.Tests.Editor
{
    /// <summary>キャラクターの横に出す画面の場所の計算を確かめる。</summary>
    public sealed class SidePanelPlacementTests
    {
        static readonly Vector2 Size = new Vector2(320f, 300f);
        static readonly Vector2 Panel = new Vector2(1200f, 800f);

        /// <summary>左に空きがあれば、頭と胴の左に、12px 空けて出す。上の端は、頭と胴の上の端にそろえる。</summary>
        [Test]
        public void Place_RoomOnLeft_PutsLeftOfTrunkAlignedToTop()
        {
            var place = SidePanelPlacement.Place(new Rect(500f, 200f, 200f, 400f), Size, Panel);

            Assert.That(place, Is.EqualTo(new Vector2(168f, 200f)));
        }

        /// <summary>左にちょうど収まるときは、左に出す。</summary>
        [Test]
        public void Place_ExactlyFitsOnLeft_PutsLeft()
        {
            var place = SidePanelPlacement.Place(new Rect(332f, 200f, 200f, 400f), Size, Panel);

            Assert.That(place.x, Is.EqualTo(0f));
        }

        /// <summary>左に収まらなければ、頭と胴の右に、12px 空けて出す。</summary>
        [Test]
        public void Place_NoRoomOnLeft_PutsRightOfTrunk()
        {
            var place = SidePanelPlacement.Place(new Rect(100f, 200f, 200f, 400f), Size, Panel);

            Assert.That(place, Is.EqualTo(new Vector2(312f, 200f)));
        }

        /// <summary>左右のどちらにも収まらなければ、画面の右の端に寄せる。左の端も超えない。</summary>
        [Test]
        public void Place_NoRoomOnEitherSide_StaysInsidePanel()
        {
            var place = SidePanelPlacement.Place(new Rect(100f, 200f, 1000f, 400f), Size, Panel);

            Assert.That(place.x, Is.EqualTo(880f));
            Assert.That(place.x, Is.GreaterThanOrEqualTo(0f));
        }

        /// <summary>画面の下にはみ出すなら、下の端が画面の下の端に重なる所まで、上へ寄せる。</summary>
        [Test]
        public void Place_TrunkAtBottom_MovesUpToStayInside()
        {
            var place = SidePanelPlacement.Place(new Rect(500f, 700f, 200f, 300f), Size, Panel);

            Assert.That(place.y, Is.EqualTo(500f));
        }

        /// <summary>頭と胴の上の端が画面の上に出ていても、画面の上の端を超えない。</summary>
        [Test]
        public void Place_TrunkAboveTop_StaysInsidePanel()
        {
            var place = SidePanelPlacement.Place(new Rect(500f, -50f, 200f, 400f), Size, Panel);

            Assert.That(place.y, Is.EqualTo(0f));
        }

        /// <summary>画面より高いときは、上の端を画面の上の端に合わせる。</summary>
        [Test]
        public void Place_TallerThanPanel_AlignsToTop()
        {
            var place = SidePanelPlacement.Place(new Rect(500f, 200f, 200f, 400f), new Vector2(320f, 900f), Panel);

            Assert.That(place.y, Is.EqualTo(0f));
        }
    }
}
