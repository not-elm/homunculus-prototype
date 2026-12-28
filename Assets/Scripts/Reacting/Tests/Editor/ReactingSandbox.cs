using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using Hmcs.Memory;
using Hmcs.Remembering;
using Hmcs.Remembering.Tests.Editor;
using static Hmcs.Memory.Tests.Editor.DailyPlanSamples;

namespace Hmcs.Reacting.Tests.Editor
{
    /// <summary>テスト 1 つぶんの、本物の記憶とデータベース、偽の AI、偽の様子、判断する部品。</summary>
    internal sealed class ReactingSandbox : IUniTaskAsyncDisposable
    {
        readonly MemorySandbox memory;
        readonly CancellationTokenSource lifetime = new CancellationTokenSource();

        ReactingSandbox(MemorySandbox memory)
        {
            this.memory = memory;
            Stage = new FakeReactionStage(text => UtterAsync(ChatSpeaker.Character, text, Now))
            {
                Plan = Create(memory.Persona.Id, (At(16, 9), "本を読む"), (At(16, 12), "昼食を作る")),
                CurrentAction = "星座の本を開く"
            };
            Reactor = new Reactor(
                memory.Keeper, Recall, memory.ChatHistory, Model, Stage, () => Now, Delay.WaitAsync, lifetime.Token);
        }

        /// <summary>判断を答える、偽の AI。</summary>
        internal FakeReactionModel Model { get; } = new FakeReactionModel();

        /// <summary>様子と、頼まれた反応。</summary>
        internal FakeReactionStage Stage { get; }

        /// <summary>判断に使う記憶の、偽の取り出し。</summary>
        internal FakeObservationRecall Recall { get; } = new FakeObservationRecall();

        /// <summary>続けて届くのを待つ、偽の待ち。</summary>
        internal ManualDelay Delay { get; } = new ManualDelay();

        /// <summary>試す相手。もう始めてある。</summary>
        internal Reactor Reactor { get; }

        /// <summary>今の時刻。</summary>
        internal DateTime Now { get; set; } = At(16, 9);

        /// <summary>開発用のログに出た文。</summary>
        internal IReadOnlyList<string> Logs => memory.Logs;

        /// <summary>判断するペルソナ。</summary>
        internal Persona Persona => memory.Persona;

        /// <summary>空のデータベースを開いて作り、判断する部品を始める。</summary>
        internal static async UniTask<ReactingSandbox> CreateAsync()
        {
            var sandbox = new ReactingSandbox(await MemorySandbox.CreateAsync());
            sandbox.Reactor.Start();
            return sandbox;
        }

        /// <summary>時刻を進めて行動を始めたことにし、その観察と、それからの判断が終わるまで待つ。</summary>
        /// <param name="text">行動の文。</param>
        /// <param name="time">始めた時刻。今の時刻も、この時刻にする。</param>
        internal async UniTask ActAsync(string text, DateTime time)
        {
            await StartActingAsync(text, time);
            await SettleAsync();
        }

        /// <summary>時刻を進めて行動を始めたことにし、その観察に重要度と埋め込みが付くまで待つ。判断は待たない。</summary>
        /// <param name="text">行動の文。</param>
        /// <param name="time">始めた時刻。今の時刻も、この時刻にする。</param>
        internal async UniTask StartActingAsync(string text, DateTime time)
        {
            Now = time;
            memory.Keeper.AddObservation(MemorySource.Action, text, time);
            await memory.SettleAsync();
        }

        /// <summary>時刻を進めて、行動の間の考えが残ったことにし、それからの判断が終わるまで待つ。</summary>
        /// <param name="text">考えの文。</param>
        /// <param name="time">考えた時刻。今の時刻も、この時刻にする。</param>
        internal async UniTask ThinkAsync(string text, DateTime time)
        {
            Now = time;
            memory.Keeper.AddThought(text, time);
            await memory.SettleAsync();
            await SettleAsync();
        }

        /// <summary>時刻を進めて、内省の考えが残ったことにし、それからの判断が終わるまで待つ。</summary>
        /// <param name="text">考えの文。</param>
        /// <param name="time">考えた時刻。今の時刻も、この時刻にする。</param>
        internal async UniTask ReflectAsync(string text, DateTime time)
        {
            await StartReflectingAsync(text, time);
            await SettleAsync();
        }

        /// <summary>時刻を進めて、内省の考えが残ったことにし、重要度と埋め込みが付くまで待つ。判断は待たない。</summary>
        /// <param name="text">考えの文。</param>
        /// <param name="time">考えた時刻。今の時刻も、この時刻にする。</param>
        internal async UniTask StartReflectingAsync(string text, DateTime time)
        {
            Now = time;
            await memory.SaveReflectionAsync(text, time);
            memory.Keeper.FillPending();
            await memory.SettleAsync();
        }

        /// <summary>作った時刻を今の時刻と別にして観察を足し、重要度と埋め込みが付いて、それからの判断が終わるまで待つ。</summary>
        /// <param name="source">記憶の出どころ。</param>
        /// <param name="text">記憶の文。</param>
        /// <param name="created">作った時刻。</param>
        internal async UniTask AddObservationAsync(MemorySource source, string text, DateTime created)
        {
            memory.Keeper.AddObservation(source, text, created);
            await memory.SettleAsync();
            await SettleAsync();
        }

        /// <summary>発言を保存する。</summary>
        /// <param name="speaker">話し手。</param>
        /// <param name="text">発言の文。</param>
        /// <param name="time">発言の時刻。</param>
        internal UniTask UtterAsync(ChatSpeaker speaker, string text, DateTime time)
        {
            return memory.ChatHistory.AppendAsync(new ChatUtterance(Persona.Id, speaker, text, time), CancellationToken.None);
        }

        /// <summary>待っている判断と、始めた反応が、すべて終わるまで待つ。</summary>
        internal UniTask SettleAsync()
        {
            return Reactor.WaitUntilIdleAsync().Timeout(TimeSpan.FromSeconds(10));
        }

        /// <summary>1 日を回すのをやめたことにする。</summary>
        internal void Stop()
        {
            lifetime.Cancel();
        }

        /// <summary>保存先を、発言を読めないようにする。</summary>
        internal UniTask BreakUtterancesAsync()
        {
            return memory.ExecuteAsync("DROP TABLE chat_utterances");
        }

        /// <summary>止めて、データベースを片付ける。</summary>
        public async UniTask DisposeAsync()
        {
            lifetime.Cancel();
            await SettleAsync();
            await memory.DisposeAsync();
            lifetime.Dispose();
        }
    }
}
