using System;
using System.Collections.Generic;
using System.Linq;
using Hmcs.Memory;
using Hmcs.Overlay;
using UnityEngine;
using UnityEngine.UIElements;

namespace Hmcs.PlanView
{
    /// <summary>キャラクターの横に開く、計画の画面。今日の予定と今している行動の「計画」と、今日の記録の「ログ」を、札で切り替える。シーンに 1 つ置く。</summary>
    /// <remarks>
    /// 画面に重ねて描くパネルにつないだ、<see cref="PanelRenderer"/> と同じ GameObject に付ける。
    /// 開いている間は、毎フレーム持ち主を読み、変わったときだけ、中の要素を作り直す。
    /// </remarks>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(PanelRenderer))]
    public sealed partial class PlanPanel : MonoBehaviour
    {
        const string PlanName = "plan";
        const string PlanTabName = "plan-tab-plan";
        const string LogTabName = "plan-tab-log";
        const string CloseName = "plan-close";
        const string ListName = "plan-list";
        const string LogName = "plan-log";
        const string EmptyName = "plan-empty";
        const string NoticeName = "plan-notice";
        const string RemakeName = "plan-remake";
        const string OpenClass = "plan--open";
        const string TabSelectedClass = "plan-tab--selected";
        const string ListShownClass = "plan-list--shown";
        const string EmptyShownClass = "plan-empty--shown";
        const string EmptyLastClass = "plan-empty--last";
        const string NoPlanText = "まだ計画がありません。";
        const string NoRecordsText = "まだ記録がありません。";

        PanelRenderer panelRenderer;
        int? loadedVersion;
        VisualElement root;
        VisualElement plan;
        Button planTab;
        Button logTab;
        ScrollView list;
        ScrollView log;
        Label empty;
        Label notice;
        Button remake;
        IReadOnlyList<Collider> trunk;
        Camera eventCamera;
        IPlanSource source;
        int openedFrame;
        bool isPlaced;
        bool showsLog;

        /// <summary>中の要素を作り直したフレーム。配置が行き渡るのは、次のフレームである。</summary>
        int builtFrame;

        /// <summary>持ち主が変わっていなくても、次に読んだときに、中の要素を作り直すか。</summary>
        bool isStale;

        DailyPlan shownPlan;
        int shownIndex;
        bool shownCanRemake;
        bool shownIsRemaking;
        IReadOnlyList<PlanStep> shownSteps;
        int shownStep;
        IReadOnlyList<ActivityRecord> shownRecords;
        ActivityRecord shownRunningStart;

        /// <summary>今の時刻を返す。テストが差し替える。</summary>
        internal Func<DateTime> Clock { get; set; } = () => DateTime.Now;

        /// <summary>計画の画面が開いているか。</summary>
        internal bool IsOpen => trunk != null;

        void Awake()
        {
            panelRenderer = GetComponent<PanelRenderer>();
        }

        void OnEnable()
        {
            panelRenderer.RegisterUIReloadCallback(OnUILoaded);
        }

        void LateUpdate()
        {
            if (!IsOpen) return;

            if (IsCharacterGone())
            {
                Close();
                return;
            }

            if (Time.frameCount > openedFrame) PlaceBesideTrunk();
            ShowLatest();
            if (Time.frameCount > builtFrame) ScrollAsAsked();
        }

        void OnDisable()
        {
            Close();
            panelRenderer.UnregisterUIReloadCallback(OnUILoaded);
        }

        /// <summary>計画の画面を、キャラクターの横に開く。「計画」を出す。すでに開いていれば、中身を変えずに、フォーカスだけを戻す。</summary>
        /// <param name="trunk">キャラクターの頭と胴の当たり判定。この横に出し、動けば付いていく。1 つ以上要る。</param>
        /// <param name="eventCamera">キャラクターを映しているカメラ。</param>
        /// <param name="source">計画と、今の行動と、記録の持ち主。開いている間、毎フレーム読む。</param>
        /// <exception cref="ArgumentException">頭と胴の当たり判定が 1 つもない。</exception>
        /// <exception cref="InvalidOperationException">計画の画面が、まだ読み込まれていない。</exception>
        public void Open(IReadOnlyList<Collider> trunk, Camera eventCamera, IPlanSource source)
        {
            if (trunk == null) throw new ArgumentNullException(nameof(trunk));
            if (eventCamera == null) throw new ArgumentNullException(nameof(eventCamera));
            if (source == null) throw new ArgumentNullException(nameof(source));
            if (trunk.Count == 0) throw new ArgumentException("頭と胴の当たり判定がありません。", nameof(trunk));
            if (plan == null) throw new InvalidOperationException("計画の画面が読み込まれていません。PanelRenderer の設定を確かめてください。");
            if (IsOpen)
            {
                if (isPlaced) plan.Focus();
                return;
            }

            this.trunk = trunk;
            this.eventCamera = eventCamera;
            this.source = source;
            openedFrame = Time.frameCount;
            isPlaced = false;
            plan.style.opacity = 0f;
            plan.AddToClassList(OpenClass);
            StartSession();
        }

        void OnUILoaded(PanelRenderer source, VisualElement root, int version)
        {
            if (version == loadedVersion) return;

            Close();
            loadedVersion = version;
            this.root = root;
            plan = Require<VisualElement>(root, PlanName);
            planTab = Require<Button>(plan, PlanTabName);
            logTab = Require<Button>(plan, LogTabName);
            list = Require<ScrollView>(plan, ListName);
            log = Require<ScrollView>(plan, LogName);
            empty = Require<Label>(plan, EmptyName);
            notice = Require<Label>(plan, NoticeName);
            remake = Require<Button>(plan, RemakeName);
            Require<Button>(plan, CloseName).clicked += Close;
            ConnectControls();
        }

        static T Require<T>(VisualElement parent, string name) where T : VisualElement
        {
            return parent.Q<T>(name) ?? throw new InvalidOperationException($"計画の画面に、要素 {name} がありません。");
        }

        void ConnectControls()
        {
            plan.RegisterCallback<NavigationCancelEvent>(_ => Close());
            plan.RegisterCallback<KeyDownEvent>(OnKeyDown, TrickleDown.TrickleDown);
            planTab.clicked += () => SwitchTo(false);
            logTab.clicked += () => SwitchTo(true);
            remake.clicked += Remake;
        }

        void OnKeyDown(KeyDownEvent pressed)
        {
            if (pressed.keyCode != KeyCode.Escape) return;

            pressed.StopPropagation();
            Close();
        }

        /// <summary>開いた回ごとの状態を、開いたときのものに戻して、「計画」を出す。</summary>
        void StartSession()
        {
            session++;
            showsLog = false;
            isExpanded = false;
            openRecords.Clear();
            noticeText = null;
            isStale = true;
            ShowLatest();
            scrollAsked = ScrollTarget.CurrentEntry;
        }

        void SwitchTo(bool toLog)
        {
            if (!IsOpen || showsLog == toLog) return;

            showsLog = toLog;
            openRecords.Clear();
            isStale = true;
            scrollAsked = toLog ? ScrollTarget.LogEnd : ScrollTarget.CurrentEntry;
        }

        bool IsCharacterGone()
        {
            return eventCamera == null || trunk.Any(part => part == null || !part.gameObject.activeInHierarchy);
        }

        void PlaceBesideTrunk()
        {
            var place = SidePanelPlacement.Place(
                TrunkProjection.ToPanelRect(trunk, plan.panel, eventCamera), plan.layout.size, root.layout.size);
            plan.style.left = place.x;
            plan.style.top = place.y;
            if (isPlaced) return;

            isPlaced = true;
            plan.style.opacity = 1f;
            plan.Focus();
        }

        /// <summary>持ち主を読み、前に読んだときから変わっていたら、出している側の要素を作り直す。</summary>
        /// <remarks>読むのは、参照と、真偽値と、番号だけである。計画の日が終わっていたら、計画がないものとして扱う。</remarks>
        void ShowLatest()
        {
            var now = Clock();
            var live = source.Plan != null && now < source.Plan.End ? source.Plan : null;
            var index = PlanRows.CurrentIndexOf(live, now);
            var isRemaking = source.IsRemaking || asking > 0;
            if (!isStale && IsShown(live, index, isRemaking)) return;

            if (!ReferenceEquals(live, shownPlan) || index != shownIndex) isExpanded = false;
            var stepMoved = source.CurrentStep != shownStep;
            Remember(live, index, isRemaking);
            Rebuild(now, stepMoved);
        }

        bool IsShown(DailyPlan live, int index, bool isRemaking)
        {
            return ReferenceEquals(live, shownPlan)
                && index == shownIndex
                && source.CanRemake == shownCanRemake
                && isRemaking == shownIsRemaking
                && ReferenceEquals(source.Steps, shownSteps)
                && source.CurrentStep == shownStep
                && ReferenceEquals(source.Records, shownRecords)
                && ReferenceEquals(source.RunningStart, shownRunningStart);
        }

        void Remember(DailyPlan live, int index, bool isRemaking)
        {
            shownPlan = live;
            shownIndex = index;
            shownCanRemake = source.CanRemake;
            shownIsRemaking = isRemaking;
            shownSteps = source.Steps;
            shownStep = source.CurrentStep;
            shownRecords = source.Records;
            shownRunningStart = source.RunningStart;
            isStale = false;
        }

        /// <summary>出している側の要素を作り直す。フォーカスが画面の中にあったら、作り直したあとも、画面の中に残す。</summary>
        /// <param name="now">今の時刻。</param>
        /// <param name="stepMoved">今している行動が、前に読んだときから移ったか。</param>
        void Rebuild(DateTime now, bool stepMoved)
        {
            var hadFocus = FocusedInside() != null;
            var focused = FocusedRowKey();
            var hasRows = showsLog ? ShowLog() : ShowPlan(now, stepMoved);
            list.EnableInClassList(ListShownClass, !showsLog && hasRows);
            log.EnableInClassList(ListShownClass, showsLog && hasRows);
            empty.text = showsLog ? NoRecordsText : NoPlanText;
            empty.EnableInClassList(EmptyShownClass, !hasRows);
            empty.EnableInClassList(EmptyLastClass, showsLog);
            planTab.EnableInClassList(TabSelectedClass, !showsLog);
            logTab.EnableInClassList(TabSelectedClass, showsLog);
            ShowFooter();
            builtFrame = Time.frameCount;
            if (focused != null) FocusRow(focused);
            else if (hadFocus && !(FocusedInside() is VisualElement kept && kept.enabledInHierarchy)) plan.Focus();
        }

        /// <summary>画面の中の、フォーカスのある要素を返す。</summary>
        /// <returns>フォーカスのある要素。画面の中にフォーカスがなければ null。</returns>
        VisualElement FocusedInside()
        {
            return plan.focusController?.focusedElement is VisualElement focused && (focused == plan || plan.Contains(focused))
                ? focused
                : null;
        }

        /// <summary>フォーカスのある行を、作り直したあとも見つけられる形で返す。</summary>
        /// <returns>今の予定の行なら <see cref="currentEntryKey"/>、記録の行ならその記録、行にフォーカスがなければ null。</returns>
        object FocusedRowKey()
        {
            var focused = FocusedInside();
            if (focused == null) return null;
            if (ReferenceEquals(focused, currentRow)) return currentEntryKey;

            return logRows.FirstOrDefault(pair => ReferenceEquals(pair.Value, focused)).Key;
        }

        /// <summary>作り直した行にフォーカスを戻す。その行がもうなければ、画面の根に移す。</summary>
        /// <remarks>
        /// 行を作り直すと、フォーカスのあった要素がなくなる。作り直すボタンは、押すと押せなくなる。
        /// そのままだと、Esc がどこにも届かなくなる。
        /// </remarks>
        /// <param name="key"><see cref="FocusedRowKey"/> が返した、行の手がかり。</param>
        void FocusRow(object key)
        {
            var row = ReferenceEquals(key, currentEntryKey)
                ? currentRow
                : key is ActivityRecord record && logRows.TryGetValue(record, out var found) ? found : null;
            if (row != null && row.focusable) row.Focus();
            else plan.Focus();
        }

        static Label CreateLabel(string text, string className)
        {
            var label = new Label(text) { enableRichText = false, parseEscapeSequences = false };
            label.AddToClassList(className);
            return label;
        }

        static VisualElement CreateBox(string className)
        {
            var box = new VisualElement();
            box.AddToClassList(className);
            return box;
        }

        /// <summary>計画の画面を閉じる。開いていなければ、何もしない。</summary>
        public void Close()
        {
            if (!IsOpen) return;

            trunk = null;
            eventCamera = null;
            source = null;
            noticeText = null;
            scrollAsked = ScrollTarget.None;
            BlurInside();
            ForgetRows();
            plan.RemoveFromClassList(OpenClass);
        }

        void BlurInside()
        {
            FocusedInside()?.Blur();
        }

        void ForgetRows()
        {
            list.Clear();
            log.Clear();
            logRows.Clear();
            openRecords.Clear();
            currentRow = null;
            currentMark = null;
            shownPlan = null;
            shownSteps = null;
            shownRecords = null;
            shownRunningStart = null;
        }
    }
}
