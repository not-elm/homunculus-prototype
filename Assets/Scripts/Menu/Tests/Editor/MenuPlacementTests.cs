using NUnit.Framework;
using UnityEngine;

namespace Hmcs.Menu.Tests.Editor
{
    /// <summary>メニューが、頭と胴の横に、画面からはみ出さずに置かれることを確かめる。</summary>
    public sealed class MenuPlacementTests
    {
        static readonly Vector2 Panel = new Vector2(800f, 600f);
        static readonly Vector2 Menu = new Vector2(160f, 100f);

        /// <summary>右に空きがあれば、頭と胴の右に、間を空けて、上の端をそろえて置く。</summary>
        [Test]
        public void Place_RoomOnRight_IsRightOfTrunk()
        {
            var trunk = new Rect(300f, 200f, 100f, 250f);

            var place = MenuPlacement.Place(trunk, Menu, Panel);

            Assert.That(place, Is.EqualTo(new Vector2(412f, 200f)));
        }

        /// <summary>右にちょうど収まるなら、右に置く。</summary>
        [Test]
        public void Place_ExactlyFitsOnRight_IsRightOfTrunk()
        {
            var trunk = new Rect(528f, 200f, 100f, 250f);

            var place = MenuPlacement.Place(trunk, Menu, Panel);

            Assert.That(place, Is.EqualTo(new Vector2(640f, 200f)));
        }

        /// <summary>右に収まらなければ、頭と胴の左に、間を空けて置く。</summary>
        [Test]
        public void Place_NoRoomOnRight_IsLeftOfTrunk()
        {
            var trunk = new Rect(600f, 200f, 100f, 250f);

            var place = MenuPlacement.Place(trunk, Menu, Panel);

            Assert.That(place, Is.EqualTo(new Vector2(428f, 200f)));
        }

        /// <summary>左右のどちらにも収まらなければ、体に重なっても、全体を画面の中に置く。</summary>
        [Test]
        public void Place_NoRoomOnEitherSide_StaysInsidePanel()
        {
            var trunk = new Rect(50f, 200f, 700f, 250f);

            var place = MenuPlacement.Place(trunk, Menu, Panel);

            AssertInsidePanel(place);
        }

        /// <summary>キャラクターが画面の外にいても、全体を画面の中に置く。</summary>
        /// <param name="x">頭と胴の左の端。</param>
        /// <param name="y">頭と胴の上の端。</param>
        [TestCase(300f, -120f)]
        [TestCase(300f, 580f)]
        [TestCase(-900f, 200f)]
        [TestCase(1500f, 200f)]
        public void Place_TrunkOutsidePanel_StaysInsidePanel(float x, float y)
        {
            var place = MenuPlacement.Place(new Rect(x, y, 100f, 250f), Menu, Panel);

            AssertInsidePanel(place);
        }

        /// <summary>メニューが画面より大きければ、左上をそろえて、頭の項目から見えるようにする。</summary>
        [Test]
        public void Place_MenuLargerThanPanel_AlignsToTopLeft()
        {
            var place = MenuPlacement.Place(new Rect(300f, 200f, 100f, 250f), new Vector2(900f, 700f), Panel);

            Assert.That(place, Is.EqualTo(Vector2.zero));
        }

        static void AssertInsidePanel(Vector2 place)
        {
            Assert.That(place.x, Is.InRange(0f, Panel.x - Menu.x));
            Assert.That(place.y, Is.InRange(0f, Panel.y - Menu.y));
        }
    }
}
