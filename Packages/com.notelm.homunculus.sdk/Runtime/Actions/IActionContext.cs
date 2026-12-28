using System;
using System.Threading;
using Cysharp.Threading.Tasks;

namespace Hmcs.Actions
{
    /// <summary>実行中の行動に、アプリが渡すもの。</summary>
    /// <remarks>
    /// 実装するのはアプリだけである。拡張は、受け取ったものを使うだけにして、自分では実装しない。
    /// アプリは、あとからメンバーを足すことがある。
    /// </remarks>
    public interface IActionContext
    {
        /// <summary>持ち時間の終わり。PC の現地の時刻である。</summary>
        DateTime EndsAt { get; }

        /// <summary>この行動をするキャラクターの体。null にはならない。</summary>
        ICharacterBody Body { get; }

        /// <summary>この実行で、具体的にすること。たとえば「土星の章を読む」。決まっていなければ空の文で、null にはならない。</summary>
        /// <remarks>AI が、キャラクターの計画に合わせて書いた文である。利用者のことが入りうるので、<c>Debug.Log</c> には出さない。</remarks>
        string Detail { get; }

        /// <summary>渡したことについて、キャラクターに、本人として考えさせる。</summary>
        /// <remarks>
        /// 人物像、今していること、関係する記憶は、アプリが付けて AI に頼む。考えた文は 1〜3 文で返る。
        /// 考えた文は、アプリがキャラクターの記憶に残し、あとの返事や、次の考えの材料にする。
        /// 計画の画面の「ログ」には出ない。見せたいときは、<see cref="LogActivity"/> で書く。
        /// すぐには返らない。AI の答えを待つうえ、前に考え始めてから 5 分たっていなければ、たつまで待つ。持ち時間が先に来ると、考えは残らない。
        /// 考えている間もしぐさを続けたいときは、しぐさの終わりを待たずに、考えさせる。
        /// 渡した文は、AI のサービスに送られる。送ってよい文だけを渡す。
        /// メインスレッドから呼ぶ。スレッドプールで待ったあとは、<c>UniTask.SwitchToMainThread()</c> で戻ってから呼ぶ。
        /// </remarks>
        /// <param name="topic">考えること。4,000 文字までで渡す。</param>
        /// <param name="cancellationToken">
        /// 取り消しの合図。ふだんは、<see cref="ActionDefinition.RunAsync"/> で受け取ったものを渡す。渡していなくても、行動が止められたら、考えるのをやめる。
        /// </param>
        /// <returns>
        /// 考えた文。AI の利用の上限に達しているときや、つながらないときなど、考えられなかったときは null。null でも、行動はそのまま続けてよい。
        /// </returns>
        /// <exception cref="ArgumentException">考えることが、null、空、空白だけのどれかか、4,000 文字を超えている。</exception>
        /// <exception cref="InvalidOperationException">メインスレッドの外から呼んだ。</exception>
        /// <exception cref="OperationCanceledException">取り消されたか、行動が止められたか、行動がもう終わっている。</exception>
        UniTask<string> ThinkAsync(string topic, CancellationToken cancellationToken);

        /// <summary>計画の画面の「ログ」に、文を 1 つ書く。種類と時刻は、アプリが付ける。</summary>
        /// <remarks>
        /// 利用者が読む文なので、したことが伝わる 1 行にする。開発のための記録には、<c>Debug.Log</c> を使う。
        /// 呼んだその場で書き、保存は待たない。保存に失敗しても、例外は返らない。
        /// メインスレッドから呼ぶ。スレッドプールで待ったあとは、<c>UniTask.SwitchToMainThread()</c> で戻ってから書く。
        /// 行動が終わったあとに呼んだときは、何もしない。止まるよう伝えられたあとに書いた文も、ログに出ないことがある。
        /// </remarks>
        /// <param name="text">書く文。</param>
        /// <exception cref="ArgumentException">
        /// 文が null、空、空白だけのどれかか、保存できない文字（NUL、対になっていないサロゲート）を含んでいる。
        /// </exception>
        /// <exception cref="InvalidOperationException">メインスレッドの外から呼んだ。</exception>
        void LogActivity(string text);
    }
}
