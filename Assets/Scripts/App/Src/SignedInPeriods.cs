using System;
using System.Threading;
using Cysharp.Threading.Tasks;

namespace Hmcs.App
{
    /// <summary>サインインしている間を 1 つのまとまりにして、渡された処理を回す。サインインし直すたびに、もう一度始める。</summary>
    /// <remarks>
    /// 処理が失敗で終わったら、サインインしたままでも、次にサインインし直すまで始めない。
    /// メインスレッドから使う。知らせも、メインスレッドで起きる。
    /// </remarks>
    internal sealed class SignedInPeriods
    {
        readonly Func<bool> isSignedIn;
        readonly Func<CancellationToken, UniTask> live;

        /// <summary>サインインの調べ方と、まとまりの中で回す処理から作る。</summary>
        /// <param name="isSignedIn">サインインしているか。毎フレーム呼ぶ。</param>
        /// <param name="live">まとまり 1 つぶんの処理。渡す合図は、サインアウトでも、アプリの終わりでも取り消される。</param>
        internal SignedInPeriods(Func<bool> isSignedIn, Func<CancellationToken, UniTask> live)
        {
            this.isSignedIn = isSignedIn ?? throw new ArgumentNullException(nameof(isSignedIn));
            this.live = live ?? throw new ArgumentNullException(nameof(live));
        }

        /// <summary>サインインが終わった。まとまりを取り消す直前に起きる。アプリの終わりでは、起きない。</summary>
        internal event Action Ended;

        /// <summary>まとまりの処理が、取り消しのほかの理由で、失敗して終わった。</summary>
        internal event Action<Exception> Failed;

        /// <summary>サインインを待ってまとまりを回すことを、取り消されるまでくり返す。</summary>
        /// <param name="cancellationToken">アプリの終わりの合図。</param>
        /// <exception cref="OperationCanceledException">取り消された。</exception>
        internal async UniTask RunAsync(CancellationToken cancellationToken)
        {
            while (true)
            {
                await UniTask.WaitUntil(isSignedIn, cancellationToken: cancellationToken);
                await LiveWhileSignedInAsync(cancellationToken);
            }
        }

        /// <summary>まとまりを 1 つ回し、サインインが終わったら取り消して、片付くのを待つ。</summary>
        /// <param name="cancellationToken">アプリの終わりの合図。</param>
        async UniTask LiveWhileSignedInAsync(CancellationToken cancellationToken)
        {
            using var period = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            var living = LiveReportingFailureAsync(period.Token);
            try
            {
                await UniTask.WaitWhile(isSignedIn, cancellationToken: cancellationToken);
                Ended?.Invoke();
            }
            finally
            {
                period.Cancel();
                // NOTE: 片付く前に次のまとまりを始めると、同じデータベースを 2 つで開いてしまう。
                await living;
            }
        }

        async UniTask LiveReportingFailureAsync(CancellationToken cancellationToken)
        {
            try
            {
                await live(cancellationToken);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                // NOTE: サインアウトか、アプリの終わりである。失敗ではないので、知らせない。
            }
            catch (Exception error)
            {
                Failed?.Invoke(error);
            }
        }
    }
}
