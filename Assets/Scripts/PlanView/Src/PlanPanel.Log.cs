using System;
using System.Collections.Generic;
using Hmcs.Memory;
using UnityEngine.UIElements;

namespace Hmcs.PlanView
{
    public sealed partial class PlanPanel
    {
        const string LogRowClass = "log-row";
        const string ThinLogRowClass = "log-row--thin";
        const string OpenLogRowClass = "log-row--open";
        const string LogBodyClass = "log-row__body";
        const string LogSummaryClass = "log-row__summary";
        const string LogSubClass = "log-row__sub";
        const string LogSubNoticeClass = "log-row__sub--notice";
        const string LogDetailClass = "log-detail";
        const string LogDetailLineClass = "log-detail__line";
        const string LogDetailLabelClass = "log-detail__label";
        const string LogDetailTextClass = "log-detail__text";
        const float EndSlack = 1f;

        /// <summary>開ける記録の行。開いた行と、フォーカスのあった行を、作り直したあとに見つけるために覚える。</summary>
        readonly Dictionary<ActivityRecord, VisualElement> logRows = new Dictionary<ActivityRecord, VisualElement>();

        /// <summary>行を開いてある記録。</summary>
        readonly HashSet<ActivityRecord> openRecords = new HashSet<ActivityRecord>();

        /// <summary>「ログ」の行を作り直す。いちばん下まで送ってあったなら、作り直したあとも、いちばん下まで送る。</summary>
        /// <returns>行が 1 つ以上あれば、真。</returns>
        bool ShowLog()
        {
            var rows = PlanLogRows.Create(
                shownRecords ?? Array.Empty<ActivityRecord>(),
                shownSteps ?? Array.Empty<PlanStep>(),
                shownStep,
                shownCanRemake);
            var wasAtEnd = log.verticalScroller.value >= log.verticalScroller.highValue - EndSlack;

            log.Clear();
            logRows.Clear();
            foreach (var row in rows) log.Add(CreateLogRow(row));

            if (wasAtEnd && scrollAsked == ScrollTarget.None) scrollAsked = ScrollTarget.LogEnd;
            return rows.Count > 0;
        }

        VisualElement CreateLogRow(PlanLogRow row)
        {
            var isOpen = row.Record != null && openRecords.Contains(row.Record);
            var element = CreateBox(LogRowClass);
            if (row.Tone == ActivityTone.Quiet) element.AddToClassList(ThinLogRowClass);
            if (isOpen) element.AddToClassList(OpenLogRowClass);

            var line = CreateBox(LineClass);
            line.Add(CreateLabel(row.TimeText, TimeClass));
            line.Add(CreateLogBody(row, isOpen));
            element.Add(line);
            if (!row.CanExpand) return element;

            logRows[row.Record] = element;
            MakeOpenable(element, isOpen, () => ToggleRecord(row.Record));
            return element;
        }

        void ToggleRecord(ActivityRecord record)
        {
            if (!IsOpen) return;
            if (!openRecords.Remove(record)) openRecords.Add(record);

            isStale = true;
        }

        /// <summary>記録の行の、要約と補足を作る。開いた行なら、その下に詳しい中身を並べる。</summary>
        /// <param name="row">行に出すもの。</param>
        /// <param name="isOpen">行を開いてあるか。</param>
        static VisualElement CreateLogBody(PlanLogRow row, bool isOpen)
        {
            var body = CreateBox(LogBodyClass);
            body.Add(CreateLabel(row.Summary, LogSummaryClass));
            if (row.Note.Length > 0)
            {
                var note = CreateLabel(row.Note, LogSubClass);
                if (row.Tone == ActivityTone.Failed) note.AddToClassList(LogSubNoticeClass);
                body.Add(note);
            }

            if (isOpen) AddDetails(body, row.Details);
            return body;
        }

        /// <summary>詳しい中身を、順に足す。見出しのない組は文だけを、見出しのある組は、見出しと文を並べて出す。</summary>
        /// <param name="body">足す先。</param>
        /// <param name="details">詳しい中身。</param>
        static void AddDetails(VisualElement body, IReadOnlyList<ActivityDetail> details)
        {
            VisualElement group = null;
            foreach (var detail in details)
            {
                if (detail.Label.Length == 0)
                {
                    body.Add(CreateLabel(detail.Text, LogSubClass));
                    group = null;
                    continue;
                }

                if (group == null) body.Add(group = CreateBox(LogDetailClass));
                group.Add(CreateDetailLine(detail));
            }
        }

        static VisualElement CreateDetailLine(ActivityDetail detail)
        {
            var line = CreateBox(LogDetailLineClass);
            line.Add(CreateLabel(detail.Label, LogDetailLabelClass));
            line.Add(CreateLabel(detail.Text, LogDetailTextClass));
            return line;
        }
    }
}
