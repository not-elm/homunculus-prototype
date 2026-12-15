using NUnit.Framework;
using UnityEngine;

namespace Hmcs.Talk.Tests.Editor
{
    /// <summary>会話の画面が、頭と胴の横に、画面からはみ出さずに置かれることを確かめる。</summary>
    public sealed class TalkPlacementTests
    {
        const float EntryHeight = 40f;

        static readonly Vector2 Panel = new Vector2(1200f, 800f);
        static readonly Vector2 Talk = new Vector2(320f, 150f);

        /// <summary>右に空きがあれば、頭と胴の右に、間を空けて置く。入力欄の上の端は、頭と胴の縦の真ん中にそろう。</summary>
        [Test]
        public void Place_RoomOnRight_IsRightOfTrunkAtMiddleHeight()
        {
            var trunk = new Rect(500f, 200f, 100f, 300f);

            var place = TalkPlacement.Place(trunk, Talk, EntryHeight, Panel);

            Assert.That(place.x, Is.EqualTo(612f));
            Assert.That(EntryTop(place), Is.EqualTo(350f));
        }

        /// <summary>右にちょうど収まるなら、右に置く。</summary>
        [Test]
        public void Place_ExactlyFitsOnRight_IsRightOfTrunk()
        {
            var trunk = new Rect(768f, 200f, 100f, 300f);

            var place = TalkPlacement.Place(trunk, Talk, EntryHeight, Panel);

            Assert.That(place.x, Is.EqualTo(880f));
        }

        /// <summary>右に収まらなければ、頭と胴の左に、間を空けて置く。</summary>
        [Test]
        public void Place_NoRoomOnRight_IsLeftOfTrunk()
        {
            var trunk = new Rect(1000f, 200f, 100f, 300f);

            var place = TalkPlacement.Place(trunk, Talk, EntryHeight, Panel);

            Assert.That(place.x, Is.EqualTo(668f));
            Assert.That(EntryTop(place), Is.EqualTo(350f));
        }

        /// <summary>左右のどちらにも収まらなければ、体に重なっても、全体を画面の中に置く。</summary>
        [Test]
        public void Place_NoRoomOnEitherSide_StaysInsidePanel()
        {
            var trunk = new Rect(50f, 200f, 1100f, 300f);

            var place = TalkPlacement.Place(trunk, Talk, EntryHeight, Panel);

            AssertInsidePanel(place);
        }

        /// <summary>頭と胴の縦の真ん中が画面の下の端に近ければ、入力欄の下の端を、画面の下の端にそろえる。</summary>
        [Test]
        public void Place_TrunkNearBottomEdge_AlignsToBottomEdge()
        {
            var trunk = new Rect(500f, 700f, 100f, 180f);

            var place = TalkPlacement.Place(trunk, Talk, EntryHeight, Panel);

            Assert.That(place.y, Is.EqualTo(0f));
        }

        /// <summary>頭と胴の縦の真ん中が画面の上の端に近ければ、吹き出しの上の端を、画面の上の端にそろえる。</summary>
        [Test]
        public void Place_TrunkNearTopEdge_AlignsToTopEdge()
        {
            var trunk = new Rect(500f, -20f, 100f, 120f);

            var place = TalkPlacement.Place(trunk, Talk, EntryHeight, Panel);

            Assert.That(TopOf(place), Is.EqualTo(0f));
        }

        /// <summary>キャラクターが画面の外にいても、全体を画面の中に置く。</summary>
        /// <param name="x">頭と胴の左の端。</param>
        /// <param name="y">頭と胴の上の端。</param>
        [TestCase(500f, -900f)]
        [TestCase(500f, 1500f)]
        [TestCase(-900f, 200f)]
        [TestCase(1900f, 200f)]
        public void Place_TrunkOutsidePanel_StaysInsidePanel(float x, float y)
        {
            var place = TalkPlacement.Place(new Rect(x, y, 100f, 300f), Talk, EntryHeight, Panel);

            AssertInsidePanel(place);
        }

        /// <summary>会話の画面が画面より大きければ、左上をそろえる。</summary>
        [Test]
        public void Place_TalkLargerThanPanel_AlignsToTopLeft()
        {
            var large = new Vector2(1300f, 900f);

            var place = TalkPlacement.Place(new Rect(500f, 200f, 100f, 300f), large, EntryHeight, Panel);

            Assert.That(place.x, Is.EqualTo(0f));
            Assert.That(Panel.y - place.y - large.y, Is.EqualTo(0f));
        }

        static float EntryTop(Vector2 place)
        {
            return Panel.y - place.y - EntryHeight;
        }

        static float TopOf(Vector2 place)
        {
            return Panel.y - place.y - Talk.y;
        }

        static void AssertInsidePanel(Vector2 place)
        {
            Assert.That(place.x, Is.InRange(0f, Panel.x - Talk.x));
            Assert.That(place.y, Is.InRange(0f, Panel.y - Talk.y));
        }
    }
}
