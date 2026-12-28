namespace Hmcs.App
{
    public partial class EntryPoint
    {
        /// <summary>アプリが後ろにある間だけ、画面を描く回数を抑え始める。アプリを終えるときに、やめる。</summary>
        void LimitFramesInBackground()
        {
            var limit = new BackgroundFrameLimit();
            limit.Start();
            destroyCancellationToken.Register(limit.Dispose);
        }
    }
}
