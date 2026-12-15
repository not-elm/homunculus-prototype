using System;
using System.Collections.Generic;
using Hmcs.Actions.Host;
using Object = UnityEngine.Object;

namespace Hmcs.Actions.Tests.Editor
{
    /// <summary>テスト 1 つぶんの、登録簿、実行の部品、手で進める時計、テスト用の行動。</summary>
    internal sealed class ActionSandbox : IDisposable
    {
        readonly List<FakeAction> created = new List<FakeAction>();

        /// <summary>時計を 10 時 0 分に合わせて作る。</summary>
        internal ActionSandbox()
        {
            Now = At(10, 0);
            Registry = new ActionRegistry();
            Body = new FakeBody();
            Runner = new ActionRunner(() => Now, Body);
        }

        /// <summary>実行の部品が読む、今の時刻。テストが進める。</summary>
        internal DateTime Now { get; set; }

        /// <summary>空の登録簿。</summary>
        internal ActionRegistry Registry { get; }

        /// <summary>実行の部品が行動に渡す、テスト用の体。</summary>
        internal FakeBody Body { get; }

        /// <summary><see cref="Now"/> を時計にし、<see cref="Body"/> を体にした、実行の部品。</summary>
        internal ActionRunner Runner { get; }

        /// <summary>テストの日の、PC の現地の時刻。</summary>
        /// <param name="hour">時。</param>
        /// <param name="minute">分。</param>
        internal static DateTime At(int hour, int minute)
        {
            return new DateTime(2026, 12, 14, hour, minute, 0);
        }

        /// <summary>テスト用の行動を作る。片付けは <see cref="Dispose"/> が行う。</summary>
        /// <param name="id">行動の識別子。</param>
        /// <param name="description">行動の説明。</param>
        internal FakeAction Create(string id = "wave", string description = "手を振る。")
        {
            var action = FakeAction.Create(id, description);
            created.Add(action);
            return action;
        }

        /// <summary>作った行動を破棄する。</summary>
        public void Dispose()
        {
            foreach (var action in created)
            {
                if (action != null) Object.DestroyImmediate(action);
            }
        }
    }
}
