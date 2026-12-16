using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;

namespace Hmcs.PlanView.Tests.Player
{
    internal sealed partial class PlanSandbox
    {
        /// <summary>計画の画面の面。</summary>
        internal VisualElement Plan => planRoot.Q("plan");

        /// <summary>「計画」の札。</summary>
        internal Button PlanTab => planRoot.Q<Button>("plan-tab-plan");

        /// <summary>「ログ」の札。</summary>
        internal Button LogTab => planRoot.Q<Button>("plan-tab-log");

        /// <summary>閉じるボタン。</summary>
        internal Button CloseButton => planRoot.Q<Button>("plan-close");

        /// <summary>予定の一覧。</summary>
        internal ScrollView List => planRoot.Q<ScrollView>("plan-list");

        /// <summary>記録の一覧。</summary>
        internal ScrollView Log => planRoot.Q<ScrollView>("plan-log");

        /// <summary>計画や記録が、まだないことを出す文。</summary>
        internal Label Empty => planRoot.Q<Label>("plan-empty");

        /// <summary>作り直せなかった知らせの文。</summary>
        internal Label Notice => planRoot.Q<Label>("plan-notice");

        /// <summary>作り直すボタン。</summary>
        internal Button RemakeButton => planRoot.Q<Button>("plan-remake");

        /// <summary>予定の行。最初の予定を待っていることを出す行は含まない。</summary>
        internal List<VisualElement> Rows =>
            List.Query(className: "plan-row").Where(row => !row.ClassListContains("plan-row--wait")).ToList();

        /// <summary>予定の行の、時刻の文と、することの文。</summary>
        internal IEnumerable<(string Time, string Activity)> RowTexts =>
            Rows.Select(row => (TextOf(row, "plan-row__time"), TextOf(row, "plan-row__activity")));

        /// <summary>今の予定の行。なければ null。</summary>
        internal VisualElement CurrentRow => List.Q(className: "plan-row--now");

        /// <summary>最初の予定を待っていることを出す行。なければ null。</summary>
        internal VisualElement WaitRow => List.Q(className: "plan-row--wait");

        /// <summary>「いま」の札の付いた行。なければ null。</summary>
        internal VisualElement Mark => List.Q(className: "plan-now");

        /// <summary>「いま」の札の横の文。札がなければ null。</summary>
        internal string MarkDetail => Mark == null ? null : TextOf(Mark, "plan-now__detail");

        /// <summary>「いま」の札の横の、時刻の範囲の文。出ていなければ null。</summary>
        internal string MarkSpan => Mark == null ? null : TextOf(Mark, "plan-now__span");

        /// <summary>開いた行動の一覧の中の行。「いま」の札の付いた行も含む。開いていなければ空。</summary>
        internal List<VisualElement> StepRows =>
            List.Q(className: "plan-steps")?.Children().ToList() ?? new List<VisualElement>();

        /// <summary>記録の行。</summary>
        internal List<VisualElement> LogRows => Log.Query(className: "log-row").ToList();

        /// <summary>記録の行の、時刻の文、要約、補足。補足のない行は、補足が null である。</summary>
        internal IEnumerable<(string Time, string Summary, string Note)> LogTexts =>
            LogRows.Select(row => (TextOf(row, "plan-row__time"), TextOf(row, "log-row__summary"), TextOf(row, "log-row__sub")));

        /// <summary>メニューが開いているか。</summary>
        internal bool IsMenuOpen => IsShown(menuRoot.Q("menu-backdrop"));

        /// <summary>メニューに並んでいる項目。</summary>
        internal List<Button> MenuItems => menuRoot.Query<Button>().ToList();

        /// <summary>会話の画面が開いているか。</summary>
        internal bool IsTalkOpen => IsShown(talkRoot.Q("talk"));

        /// <summary>会話の画面の入力欄。</summary>
        internal TextField TalkInput => talkRoot.Q<TextField>("talk-input");

        /// <summary>会話の画面の、送るボタン。</summary>
        internal Button TalkSendButton => talkRoot.Q<Button>("talk-send");

        /// <summary>重なる順が、メニュー、会話の画面、計画の画面の順に上であるか。</summary>
        internal bool IsStackedInOrder => OrderOf(Menu) > OrderOf(Talk) && OrderOf(Talk) > OrderOf(Panel);

        /// <summary>画面の大きさ。計画の画面の座標で返す。</summary>
        internal Vector2 PanelSize => planRoot.layout.size;

        /// <summary>場にある、画面を描くパネルの数。</summary>
        internal int PanelCount => Object.FindObjectsByType<PanelRenderer>().Length;

        /// <summary>計画の画面の中の、フォーカスのある要素。なければ null。</summary>
        internal Focusable FocusedInPlan => planRoot.panel.focusController.focusedElement;

        /// <summary>要素が、画面に出ているかを調べる。</summary>
        /// <param name="element">調べる要素。</param>
        internal static bool IsShown(VisualElement element)
        {
            return element.resolvedStyle.display == DisplayStyle.Flex;
        }

        /// <summary>行が、山形の印を持つかを調べる。</summary>
        /// <param name="row">調べる行。</param>
        internal static bool HasOpenMark(VisualElement row)
        {
            return row.Q(className: "plan-row__open") != null;
        }

        /// <summary>行の山形の印が、閉じられることを示す向き（上向き）かを調べる。</summary>
        /// <param name="row">調べる行。</param>
        internal static bool IsOpenMarkUp(VisualElement row)
        {
            return row.Q(className: "plan-row__open--up") != null;
        }

        /// <summary>要素が、一覧の見えている範囲に収まっているかを調べる。</summary>
        /// <param name="scroll">一覧。</param>
        /// <param name="element">調べる要素。</param>
        internal static bool IsInView(ScrollView scroll, VisualElement element)
        {
            var view = scroll.contentViewport.worldBound;
            return element.worldBound.yMin >= view.yMin - 0.5f && element.worldBound.yMax <= view.yMax + 0.5f;
        }

        /// <summary>要素の中の、クラスの付いた最初の文を返す。</summary>
        /// <param name="parent">探す要素。</param>
        /// <param name="className">文のクラス。</param>
        /// <returns>文。なければ null。</returns>
        internal static string TextOf(VisualElement parent, string className)
        {
            return parent.Q<Label>(className: className)?.text;
        }

        static float OrderOf(Component panelOwner)
        {
            return panelOwner.GetComponent<PanelRenderer>().panelSettings.sortingOrder;
        }
    }
}
