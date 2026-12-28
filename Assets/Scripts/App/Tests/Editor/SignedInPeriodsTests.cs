using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using Hmcs.Actions.Tests.Editor;
using Hmcs.Memory.Tests.Editor;
using NUnit.Framework;

namespace Hmcs.App.Tests.Editor
{
    /// <summary>サインインしている間だけ、まとまりを回すことを確かめる。データベースも、AI も、キャラクターも使わない。</summary>
    public sealed class SignedInPeriodsTests
    {
        List<string> events;
        CancellationTokenSource appEnd;
        SignedInPeriods periods;
        Func<CancellationToken, UniTask> live;
        bool isSignedIn;

        /// <summary>サインインしていない状態で、起きたことを書き留める、試す相手を作る。</summary>
        [SetUp]
        public void SetUp()
        {
            events = new List<string>();
            appEnd = new CancellationTokenSource();
            isSignedIn = false;
            live = LiveUntilCanceledAsync;
            periods = new SignedInPeriods(() => isSignedIn, token => live(token));
            periods.Ended += () => events.Add("ended");
            periods.Failed += error => events.Add($"failed {error.Message}");
        }

        /// <summary>回っているものを止める。</summary>
        [TearDown]
        public void TearDown()
        {
            appEnd.Cancel();
            appEnd.Dispose();
        }

        /// <summary>サインインしていない間は、まとまりを始めない。サインインしたら、始める。</summary>
        [Test]
        public async Task RunAsync_SignsInLater_StartsThen()
        {
            Run().Forget();
            await Frames.WaitAsync();
            Assert.That(events, Is.Empty);

            isSignedIn = true;
            await Frames.UntilAsync(() => events.Count > 0);

            Assert.That(events, Is.EqualTo(new[] { "start" }));
        }

        /// <summary>サインアウトしたら、終わることを知らせてから、まとまりを取り消す。</summary>
        [Test]
        public async Task RunAsync_SignsOut_ReportsEndThenCancels()
        {
            isSignedIn = true;
            Run().Forget();
            await Frames.UntilAsync(() => events.Contains("start"));

            isSignedIn = false;
            await Frames.UntilAsync(() => events.Contains("canceled"));

            Assert.That(events, Is.EqualTo(new[] { "start", "ended", "canceled" }));
        }

        /// <summary>もう一度サインインしたら、次のまとまりを始める。前のまとまりの片付けが終わるまでは、始めない。</summary>
        [Test]
        public async Task RunAsync_SignsInAgain_StartsAfterCleanup()
        {
            var cleanup = new UniTaskCompletionSource();
            live = async token =>
            {
                await LiveUntilCanceledAsync(token).SuppressCancellationThrow();
                await cleanup.Task;
                events.Add("cleaned");
            };
            isSignedIn = true;
            Run().Forget();
            await Frames.UntilAsync(() => events.Contains("start"));

            isSignedIn = false;
            await Frames.UntilAsync(() => events.Contains("canceled"));
            isSignedIn = true;
            await Frames.WaitAsync();
            Assert.That(events, Is.EqualTo(new[] { "start", "ended", "canceled" }));

            cleanup.TrySetResult();
            await Frames.UntilAsync(() => events.Count >= 5);

            Assert.That(events, Is.EqualTo(new[] { "start", "ended", "canceled", "cleaned", "start" }));
        }

        /// <summary>サインインを待っている間にアプリが終わったら、取り消しで抜ける。</summary>
        [Test]
        public async Task RunAsync_AppEndsWhileWaiting_IsCanceled()
        {
            var running = Run();
            await Frames.WaitAsync();

            appEnd.Cancel();

            await AsyncAssert.ThrowsAsync<OperationCanceledException>(() => running);
            Assert.That(events, Is.Empty);
        }

        /// <summary>まとまりの途中でアプリが終わったら、次のフレームを待たずに取り消し、サインアウトとしては知らせない。</summary>
        [Test]
        public async Task RunAsync_AppEndsWhileLiving_CancelsAtOnce()
        {
            isSignedIn = true;
            var running = Run();
            await Frames.UntilAsync(() => events.Contains("start"));

            appEnd.Cancel();

            Assert.That(events, Is.EqualTo(new[] { "start", "canceled" }));
            await AsyncAssert.ThrowsAsync<OperationCanceledException>(() => running);
            Assert.That(events, Does.Not.Contain("ended"));
        }

        /// <summary>まとまりが失敗したら、知らせて、止まったままにする。サインインし直したら、もう一度始める。</summary>
        [Test]
        public async Task RunAsync_LivingFails_StaysStoppedUntilNextSignIn()
        {
            live = _ =>
            {
                events.Add("start");
                throw new InvalidOperationException("broken");
            };
            isSignedIn = true;
            Run().Forget();
            await Frames.UntilAsync(() => events.Count >= 2);
            await Frames.WaitAsync();
            Assert.That(events, Is.EqualTo(new[] { "start", "failed broken" }));

            live = LiveUntilCanceledAsync;
            isSignedIn = false;
            await Frames.UntilAsync(() => events.Contains("ended"));
            isSignedIn = true;
            await Frames.UntilAsync(() => events.Count >= 4);

            Assert.That(events, Is.EqualTo(new[] { "start", "failed broken", "ended", "start" }));
        }

        /// <summary>サインアウトのときの片付けの失敗は、知らせて、次のサインインを待つ。</summary>
        [Test]
        public async Task RunAsync_CleanupFails_ReportsAndGoesOn()
        {
            live = async token =>
            {
                await LiveUntilCanceledAsync(token).SuppressCancellationThrow();
                throw new InvalidOperationException("close");
            };
            isSignedIn = true;
            Run().Forget();
            await Frames.UntilAsync(() => events.Contains("start"));

            isSignedIn = false;
            await Frames.UntilAsync(() => events.Contains("failed close"));
            isSignedIn = true;
            await Frames.UntilAsync(() => events.Count >= 5);

            Assert.That(events, Is.EqualTo(new[] { "start", "ended", "canceled", "failed close", "start" }));
        }

        UniTask Run()
        {
            return periods.RunAsync(appEnd.Token);
        }

        async UniTask LiveUntilCanceledAsync(CancellationToken token)
        {
            events.Add("start");
            var canceled = new UniTaskCompletionSource();
            using var registration = token.Register(() =>
            {
                events.Add("canceled");
                canceled.TrySetCanceled(token);
            });
            await canceled.Task;
        }
    }
}
