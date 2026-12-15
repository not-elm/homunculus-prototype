using System;
using System.Threading;
using Cysharp.Threading.Tasks;

namespace Hmcs.Talk
{
    /// <summary>利用者の発言に、キャラクターの返事を返す処理。会話の画面が、発言を送るたびに呼ぶ。</summary>
    /// <remarks>
    /// 返事を作れなかったときは、吹き出しに出す知らせの文を持つ <see cref="TalkFailedException"/> で終える。
    /// 取り消されたら、<see cref="OperationCanceledException"/> で終える。
    /// </remarks>
    /// <param name="text">利用者が打ったままの文。</param>
    /// <param name="onText">返事の部分を、届いた順に受け取る処理。メインスレッドで呼ぶ。</param>
    /// <param name="cancellationToken">取り消しの合図。会話の画面を閉じたときに出る。</param>
    public delegate UniTask TalkReply(string text, Action<string> onText, CancellationToken cancellationToken);
}
