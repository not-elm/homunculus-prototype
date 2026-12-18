using System;
using Hmcs.Planning;
using Hmcs.Remembering;

namespace Hmcs.Living
{
    /// <summary>1 日を回している間に始めた行動を、観察の記憶として足すように頼む。</summary>
    /// <remarks>
    /// どのメンバーもメインスレッドから呼ぶ。文は、行動の「することの文」のまま、作った時刻は、始めたと知らされたときの時計の時刻にする。
    /// 足すのは頼むだけで、待たない。行動の終わりと、始めずに飛ばした行動は、記憶にしない。
    /// </remarks>
    public sealed class ActionObserver
    {
        readonly MemoryKeeper keeper;
        readonly Func<DateTime> clock;

        /// <summary>記憶を足す部品と、時計から作る。</summary>
        /// <param name="keeper">記憶を足す部品。</param>
        /// <param name="clock">PC の現地の時刻を返す。行動を始めたと知らされるたびに呼ぶ。</param>
        public ActionObserver(MemoryKeeper keeper, Func<DateTime> clock)
        {
            this.keeper = keeper ?? throw new ArgumentNullException(nameof(keeper));
            this.clock = clock ?? throw new ArgumentNullException(nameof(clock));
        }

        /// <summary>1 日を回す役の、行動を始めた知らせを受け取り始める。</summary>
        /// <param name="loop">1 日を回す役。</param>
        public void Follow(DayLoop loop)
        {
            if (loop == null) throw new ArgumentNullException(nameof(loop));

            loop.StepStarted += Observe;
        }

        void Observe(ActionStep step)
        {
            keeper.AddObservation(MemorySource.Action, step.Detail, clock());
        }
    }
}
