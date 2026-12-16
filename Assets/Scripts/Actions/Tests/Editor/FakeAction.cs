using System;
using System.Reflection;
using System.Threading;
using Cysharp.Threading.Tasks;
using UnityEngine;

namespace Hmcs.Actions.Tests.Editor
{
    /// <summary>テスト用の行動。始まった回数と受け取ったものを覚え、終わり方をテストから決める。</summary>
    /// <remarks>何も決めなければ、止められるまで終わらない。</remarks>
    internal sealed class FakeAction : ActionDefinition
    {
        Action ending;
        Exception startError;
        bool finishesOutsideMainThread;
        bool holdsAfterStop;
        bool returnsOnStop;
        CancellationToken stop;

        /// <summary>始まった回数。</summary>
        internal int Starts { get; private set; }

        /// <summary>受け取った、持ち時間の終わり。まだ始まっていなければ null。</summary>
        internal DateTime? EndsAt { get; private set; }

        /// <summary>受け取った体。まだ始まっていなければ null。</summary>
        internal ICharacterBody Body { get; private set; }

        /// <summary>いちばん新しく受け取った、アプリが渡すもの。まだ始まっていなければ null。</summary>
        internal IActionContext Context { get; private set; }

        /// <summary>止まるよう伝えられたか。</summary>
        internal bool StopRequested => stop.IsCancellationRequested;

        /// <summary>識別子、説明、表示名を入れた行動を作る。使い終わったら、作った側が破棄する。</summary>
        /// <param name="id">行動の識別子。</param>
        /// <param name="description">行動の説明。</param>
        /// <param name="displayName">行動の表示名。null なら、識別子を入れる。</param>
        internal static FakeAction Create(string id, string description, string displayName = null)
        {
            var action = CreateInstance<FakeAction>();
            JsonUtility.FromJsonOverwrite(JsonUtility.ToJson(new Values(id, displayName ?? id, description)), action);
            return action;
        }

        /// <inheritdoc />
        public override UniTask RunAsync(IActionContext context, CancellationToken cancellationToken)
        {
            Starts++;
            Context = context;
            EndsAt = context.EndsAt;
            Body = context.Body;
            stop = cancellationToken;
            if (startError != null) throw startError;

            return finishesOutsideMainThread ? FinishOutsideMainThreadAsync() : RunUntilEndedAsync(cancellationToken);
        }

        /// <summary>表示名を、文字を変えずに入れ直す。</summary>
        /// <remarks><see cref="JsonUtility"/> は NUL から後ろを落とすので、保存できない文字を含む表示名は、これで入れる。</remarks>
        /// <param name="displayName">入れる表示名。</param>
        internal void OverwriteDisplayName(string displayName)
        {
            typeof(ActionDefinition)
                .GetField("displayName", BindingFlags.Instance | BindingFlags.NonPublic)
                .SetValue(this, displayName);
        }

        /// <summary>次のフレームで、自分で終わる。</summary>
        internal void Finish()
        {
            ending = () => { };
        }

        /// <summary>次のフレームで、例外を投げて終わる。</summary>
        /// <param name="error">投げる例外。</param>
        internal void Fail(Exception error)
        {
            ending = () => throw error;
        }

        /// <summary>次のフレームで、止められていないのに、取り消しとして終わる。</summary>
        internal void EndAsCanceled()
        {
            ending = () => throw new OperationCanceledException();
        }

        /// <summary>始まってすぐ、待つ前に例外を投げる。</summary>
        /// <param name="error">投げる例外。</param>
        internal void ThrowAtStart(Exception error)
        {
            startError = error;
        }

        /// <summary>ほかのスレッドに移って、そこで終わる。</summary>
        internal void FinishOutsideMainThread()
        {
            finishesOutsideMainThread = true;
        }

        /// <summary>止まるよう伝えられても、<see cref="ReleaseAfterStop"/> まで終わらない。</summary>
        internal void HoldAfterStop()
        {
            holdsAfterStop = true;
        }

        /// <summary><see cref="HoldAfterStop"/> で止めていた片付けを終える。</summary>
        internal void ReleaseAfterStop()
        {
            holdsAfterStop = false;
        }

        /// <summary>止まるよう伝えられたら、取り消しの例外を投げずに、そのまま返る。</summary>
        internal void ReturnOnStop()
        {
            returnsOnStop = true;
        }

        static async UniTask FinishOutsideMainThreadAsync()
        {
            await UniTask.SwitchToThreadPool();
        }

        async UniTask RunUntilEndedAsync(CancellationToken cancellationToken)
        {
            while (ending == null && !cancellationToken.IsCancellationRequested) await UniTask.Yield();

            if (ending != null)
            {
                ending();
                return;
            }

            while (holdsAfterStop) await UniTask.Yield();

            if (!returnsOnStop) cancellationToken.ThrowIfCancellationRequested();
        }

        /// <summary>アセットに入れる値。<see cref="ActionDefinition"/> のフィールドと同じ名前にする。</summary>
        [Serializable]
        sealed class Values
        {
            [SerializeField] string id;
            [SerializeField] string displayName;
            [SerializeField] string description;

            /// <summary>入れる値から作る。</summary>
            /// <param name="id">行動の識別子。</param>
            /// <param name="displayName">行動の表示名。</param>
            /// <param name="description">行動の説明。</param>
            internal Values(string id, string displayName, string description)
            {
                this.id = id;
                this.displayName = displayName;
                this.description = description;
            }
        }
    }
}
