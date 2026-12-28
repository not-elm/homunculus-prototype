using System;
using System.Collections.Generic;
using Hmcs.Actions.Host;
using Hmcs.Memory;
using Object = UnityEngine.Object;

namespace Hmcs.Actions.Tests.Editor
{
    /// <summary>テスト 1 つぶんの、登録簿、実行の部品、手で進める時計、テスト用の行動と考えさせる口、行動が書いた文。</summary>
    internal sealed class ActionSandbox : IDisposable
    {
        static readonly Guid NotePersonaId = new Guid("7c1d7f0e-2b8a-4f43-9a4e-1f6f3a1d2c55");

        readonly List<FakeAction> created = new List<FakeAction>();

        /// <summary>時計を 10 時 0 分に合わせて作る。</summary>
        internal ActionSandbox()
        {
            Now = At(10, 0);
            Registry = new ActionRegistry();
            Body = new FakeBody();
            Mind = new FakeMind();
            Runner = new ActionRunner(() => Now, Body, WriteNote, Mind);
        }

        /// <summary>実行の部品が読む、今の時刻。テストが進める。</summary>
        internal DateTime Now { get; set; }

        /// <summary>空の登録簿。</summary>
        internal ActionRegistry Registry { get; }

        /// <summary>実行の部品が行動に渡す、テスト用の体。</summary>
        internal FakeBody Body { get; }

        /// <summary>実行の部品が行動に使わせる、テスト用の考えさせる口。</summary>
        internal FakeMind Mind { get; }

        /// <summary><see cref="Now"/> を時計にし、<see cref="Body"/> を体にし、<see cref="Mind"/> に考えさせる、実行の部品。</summary>
        internal ActionRunner Runner { get; }

        /// <summary>行動がログに書き、書き手が受け取った文。受け取った順に並ぶ。</summary>
        internal List<string> Notes { get; } = new List<string>();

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
        /// <param name="displayName">行動の表示名。null なら、識別子を入れる。</param>
        internal FakeAction Create(string id = "wave", string description = "手を振る。", string displayName = null)
        {
            var action = FakeAction.Create(id, description, displayName);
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

        /// <summary>アプリの書き手と同じく、文から記録を作ってから、文を覚える。</summary>
        /// <param name="text">行動が書いた文。</param>
        /// <exception cref="ArgumentException">文が、記録の要約の決まりに合わない。</exception>
        void WriteNote(string text)
        {
            var record = new ActivityRecord(
                NotePersonaId, Now, ActivityKinds.ActionNote, ActivityTone.Normal, text, "", null);
            Notes.Add(record.Summary);
        }
    }
}
