using System;
using UnityEngine;
using UnityEngine.UIElements;

namespace Hmcs.PlanView
{
    public sealed partial class PlanPanel
    {
        const string RowClass = "plan-row";
        const string PastRowClass = "plan-row--past";
        const string CurrentRowClass = "plan-row--now";
        const string WaitRowClass = "plan-row--wait";
        const string LineClass = "plan-row__line";
        const string TimeClass = "plan-row__time";
        const string ActivityClass = "plan-row__activity";
        const string OpenableClass = "plan-openable";
        const string OpenMarkClass = "plan-row__open";
        const string OpenMarkUpClass = "plan-row__open--up";
        const string OpenIconClass = "plan-row__open-icon";
        const string StepsClass = "plan-steps";
        const string StepClass = "plan-step";
        const string PastStepClass = "plan-step--past";
        const string StepDetailClass = "plan-step__detail";
        const string StepTimeClass = "plan-step__time";
        const string MarkClass = "plan-now";
        const string MarkLabelClass = "plan-now__label";
        const string MarkBodyClass = "plan-now__body";
        const string MarkDetailClass = "plan-now__detail";
        const string MarkSpanClass = "plan-now__span";
        const string MarkText = "いま";

        readonly object currentEntryKey = new object();

        /// <summary>今の予定の行を開いて、行動の一覧を出しているか。</summary>
        bool isExpanded;

        /// <summary>今の予定の行。なければ null。</summary>
        VisualElement currentRow;

        /// <summary>「いま」の札の付いた行。出していなければ null。</summary>
        VisualElement currentMark;

        /// <summary>次のフレームに、見える所まで送るもの。</summary>
        ScrollTarget scrollAsked;

        /// <summary>「計画」の行を作り直す。</summary>
        /// <param name="now">今の時刻。</param>
        /// <param name="stepMoved">今している行動が、前に読んだときから移ったか。</param>
        /// <returns>予定の行が 1 つ以上あれば、真。</returns>
        bool ShowPlan(DateTime now, bool stepMoved)
        {
            var table = PlanRows.Create(shownPlan, shownSteps, shownStep, shownCanRemake, now);
            if (!table.CanExpand) isExpanded = false;

            list.Clear();
            currentRow = null;
            currentMark = null;
            if (table.NowKind == PlanNowKind.WaitingForFirstEntry) list.Add(CreateWaitRow(table));
            for (var index = 0; index < table.Rows.Count; index++)
            {
                list.Add(index == table.CurrentIndex ? CreateCurrentRow(table) : CreateRow(table.Rows[index]));
            }

            if (isExpanded && stepMoved) scrollAsked = ScrollTarget.CurrentEntry;
            return table.Rows.Count > 0;
        }

        VisualElement CreateWaitRow(PlanTable table)
        {
            var row = CreateBox(RowClass);
            row.AddToClassList(WaitRowClass);
            row.Add(currentMark = CreateMark(table.NowDetail, null));
            return row;
        }

        VisualElement CreateRow(PlanRow row)
        {
            var element = CreateBox(RowClass);
            if (row.Phase == PlanPhase.Past) element.AddToClassList(PastRowClass);
            if (row.MinHeight > 0f) element.style.minHeight = row.MinHeight;

            var line = CreateBox(LineClass);
            line.Add(CreateLabel(row.TimeText, TimeClass));
            line.Add(CreateLabel(row.Activity, ActivityClass));
            element.Add(line);
            return element;
        }

        /// <summary>今の予定の行を作る。行動に分けてあれば、押して開けるようにする。</summary>
        /// <param name="table">「計画」に出すもの。</param>
        VisualElement CreateCurrentRow(PlanTable table)
        {
            var row = CreateRow(table.Rows[table.CurrentIndex]);
            row.AddToClassList(CurrentRowClass);
            currentRow = row;
            if (table.CanExpand) MakeOpenable(row, isExpanded, ToggleSteps);

            if (isExpanded) row.Add(CreateSteps(table));
            else if (table.NowKind != PlanNowKind.None) row.Add(currentMark = CreateMark(table.NowDetail, table.NowSpan));

            return row;
        }

        void ToggleSteps()
        {
            if (!IsOpen) return;

            isExpanded = !isExpanded;
            isStale = true;
            if (isExpanded) scrollAsked = ScrollTarget.CurrentEntry;
        }

        /// <summary>行を、押すか、フォーカスを当てて決定すると、開閉できるようにし、山形の印を付ける。</summary>
        /// <remarks>開閉は、次に持ち主を読むときに行う。イベントの途中で、届け先の行を作り直さないためである。</remarks>
        /// <param name="row">開閉できるようにする行。最初の子が、時刻と文の並びである。</param>
        /// <param name="isOpen">今、開いているか。印の向きを決める。</param>
        /// <param name="toggle">開閉を頼む処理。</param>
        static void MakeOpenable(VisualElement row, bool isOpen, Action toggle)
        {
            row.focusable = true;
            row.AddToClassList(OpenableClass);
            row.RegisterCallback<ClickEvent>(_ => toggle());
            row.RegisterCallback<NavigationSubmitEvent>(_ => toggle());

            var mark = CreateBox(OpenMarkClass);
            if (isOpen) mark.AddToClassList(OpenMarkUpClass);
            mark.Add(CreateBox(OpenIconClass));
            row[0].Add(mark);
        }

        /// <summary>今の予定を分けた行動の一覧を作る。行動をしていなければ、考えていることを、これからの行動の前に置く。</summary>
        /// <param name="table">「計画」に出すもの。</param>
        VisualElement CreateSteps(PlanTable table)
        {
            var steps = CreateBox(StepsClass);
            var isThinking = table.NowKind == PlanNowKind.Thinking;
            foreach (var step in table.Steps)
            {
                if (isThinking && step.Phase == PlanPhase.Ahead && currentMark == null) steps.Add(currentMark = CreateMark(table.NowDetail, null));
                steps.Add(CreateStep(step));
            }

            if (isThinking && currentMark == null) steps.Add(currentMark = CreateMark(table.NowDetail, null));
            return steps;
        }

        VisualElement CreateStep(PlanStepRow step)
        {
            if (step.Phase == PlanPhase.Now) return currentMark = CreateMark(step.Detail, step.SpanText);

            var row = CreateBox(StepClass);
            row.Add(CreateLabel(step.Detail, StepDetailClass));
            if (step.Phase == PlanPhase.Past) row.AddToClassList(PastStepClass);
            else row.Add(CreateLabel(step.StartText, StepTimeClass));

            return row;
        }

        /// <summary>「いま」の札と、文と、あれば時刻を並べた行を作る。</summary>
        /// <param name="detail">札の横に出す文。</param>
        /// <param name="span">文の下に出す、始まりから終わりまでの時刻の文。出さないなら null。</param>
        static VisualElement CreateMark(string detail, string span)
        {
            var body = CreateBox(MarkBodyClass);
            body.Add(CreateLabel(detail, MarkDetailClass));
            if (span != null) body.Add(CreateLabel(span, MarkSpanClass));

            var mark = CreateBox(MarkClass);
            mark.Add(CreateLabel(MarkText, MarkLabelClass));
            mark.Add(body);
            return mark;
        }

        /// <summary>頼まれていた所まで、一覧を送る。要素を作り直した次のフレームから呼ぶ。配置が行き渡ってからでないと、送れない。</summary>
        void ScrollAsAsked()
        {
            var entry = isExpanded ? currentMark ?? currentRow : currentRow ?? currentMark;
            if (scrollAsked == ScrollTarget.LogEnd) log.scrollOffset = new Vector2(0f, log.verticalScroller.highValue);
            else if (scrollAsked == ScrollTarget.CurrentEntry && entry != null) list.ScrollTo(entry);

            scrollAsked = ScrollTarget.None;
        }

        /// <summary>一覧を送って、見える所まで出すもの。</summary>
        enum ScrollTarget
        {
            /// <summary>送らない。</summary>
            None,

            /// <summary>「計画」の、今の予定の行。行動の一覧を開いているときは、「いま」の札の付いた行。</summary>
            CurrentEntry,

            /// <summary>「ログ」の、いちばん下。</summary>
            LogEnd
        }
    }
}
