using System;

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
