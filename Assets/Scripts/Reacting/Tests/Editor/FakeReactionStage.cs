using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using Hmcs.Memory;

namespace Hmcs.Reacting.Tests.Editor
{
    /// <summary>様子をテストが決められ、頼まれた話しかけと作り直しを覚える、偽のキャラクター。</summary>
    internal sealed class FakeReactionStage : IReactionStage
    {
        readonly Func<string, UniTask> saveSpeech;

        /// <summary>話しかけた文の残し方から作る。</summary>
        /// <param name="saveSpeech">話しかけた文を、キャラクターの発言として保存する処理。</param>
        internal FakeReactionStage(Func<string, UniTask> saveSpeech)
        {
            this.saveSpeech = saveSpeech;
        }

        /// <inheritdoc />
        public DailyPlan Plan { get; internal set; }

        /// <inheritdoc />
        public string CurrentAction { get; internal set; }

        /// <inheritdoc />
        public bool IsSleeping { get; internal set; }

        /// <inheritdoc />
        public bool CanSpeak { get; internal set; } = true;

        /// <inheritdoc />
        public bool CanReplan { get; internal set; } = true;

        /// <summary>話しかけた文。話しかけた順に並ぶ。</summary>
        internal List<string> Speeches { get; } = new List<string>();

        /// <summary>頼まれた作り直しの理由。頼まれた順に並ぶ。</summary>
        internal List<string> ReplanReasons { get; } = new List<string>();

        /// <summary>話しかけることを、この失敗で終わらせる。null なら、話しかける。</summary>
        internal Exception SpeechError { get; set; }

        /// <summary>作り直しを、この失敗で終わらせる。null なら、成功する。</summary>
        internal Exception ReplanError { get; set; }

        /// <summary>作り直しを、この合図が終わるまで待たせる。null なら、待たせない。</summary>
        internal UniTaskCompletionSource ReplanGate { get; set; }

        /// <inheritdoc />
        public async UniTask<bool> SpeakAsync(
            string text, Func<CancellationToken, UniTask<bool>> canStillSpeak, CancellationToken cancellationToken)
        {
            if (!await canStillSpeak(cancellationToken)) return false;
            if (SpeechError != null) throw SpeechError;

            await saveSpeech(text);
            Speeches.Add(text);
            return true;
        }

        /// <inheritdoc />
        public async UniTask ReplanAsync(string reason, CancellationToken cancellationToken)
        {
            ReplanReasons.Add(reason);
            if (ReplanGate != null) await ReplanGate.Task.AttachExternalCancellation(cancellationToken);
            if (ReplanError != null) throw ReplanError;
        }
    }
}
