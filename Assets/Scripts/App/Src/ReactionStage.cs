using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using Hmcs.Living;
using Hmcs.Memory;
using Hmcs.Reacting;

namespace Hmcs.App
{
    /// <summary>反応の判断を、今の計画と行動、会話の相手、会話の画面、活動のログにつなぐ。</summary>
    internal sealed class ReactionStage : IReactionStage
    {
        /// <summary>眠る行動の識別子。</summary>
        const string SleepActionId = "sleep";

        readonly PlanKeeper planKeeper;
        readonly TalkPartner talkPartner;
        readonly ActivityRecorder recorder;
        readonly Func<bool> canShowSpeech;
        readonly Action<string> showSpeech;

        /// <summary>つなぐ先を決めて作る。</summary>
        /// <param name="planKeeper">計画と、今している行動の持ち主。</param>
        /// <param name="talkPartner">話しかけた文を残す、会話の相手。</param>
        /// <param name="recorder">話しかけたことを記録する部品。</param>
        /// <param name="canShowSpeech">会話の画面が、話しかけた文を出せるか。</param>
        /// <param name="showSpeech">話しかけた文を、会話の画面に出す処理。</param>
        internal ReactionStage(
            PlanKeeper planKeeper, TalkPartner talkPartner, ActivityRecorder recorder, Func<bool> canShowSpeech, Action<string> showSpeech)
        {
            this.planKeeper = planKeeper ?? throw new ArgumentNullException(nameof(planKeeper));
            this.talkPartner = talkPartner ?? throw new ArgumentNullException(nameof(talkPartner));
            this.recorder = recorder ?? throw new ArgumentNullException(nameof(recorder));
            this.canShowSpeech = canShowSpeech ?? throw new ArgumentNullException(nameof(canShowSpeech));
            this.showSpeech = showSpeech ?? throw new ArgumentNullException(nameof(showSpeech));
        }

        /// <inheritdoc />
        public DailyPlan Plan => planKeeper.CanRemake ? planKeeper.Plan : null;

        /// <inheritdoc />
        public string CurrentAction => planKeeper.CurrentAction?.Detail;

        /// <inheritdoc />
        public bool IsSleeping => planKeeper.CurrentAction?.Action.Id == SleepActionId;

        /// <inheritdoc />
        public bool CanSpeak => canShowSpeech();

        /// <inheritdoc />
        public bool CanReplan => planKeeper.CanRemake && !planKeeper.IsRemaking;

        /// <inheritdoc />
        public async UniTask<bool> SpeakAsync(
            string text, Func<CancellationToken, UniTask<bool>> canStillSpeak, CancellationToken cancellationToken)
        {
            var speech = await talkPartner.SpeakAsync(text, canStillSpeak, cancellationToken);
            if (speech == null) return false;

            recorder.RecordSpoken(speech);
            showSpeech(speech.Text);
            return true;
        }

        /// <inheritdoc />
        public UniTask ReplanAsync(string reason, CancellationToken cancellationToken)
        {
            return planKeeper.RemakeForAsync(ReplanTrigger.Reaction, reason, cancellationToken);
        }
    }
}
