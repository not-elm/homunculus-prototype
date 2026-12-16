using System.Collections;
using NUnit.Framework;
using UnityEngine.TestTools;

namespace Hmcs.PlanView.Tests.Player
{
    /// <summary>計画の画面の場を使うテストの元。テストごとに場を作り、必ず片付ける。</summary>
    /// <remarks>
    /// 準備が失敗したテストでは、<see cref="TearDownAttribute"/> のメソッドは呼ばれない。そのときに残った場は、次の場を作るときか、
    /// 最後の <see cref="OneTimeTearDownAttribute"/> で片付ける。
    /// </remarks>
    public abstract class PlanSandboxTests
    {
        /// <summary>このテストの場。</summary>
        private protected PlanSandbox Sandbox { get; private set; }

        /// <summary>
        /// 場を作り、画面ができるのを待って、入力をテスト用に差し替える。キャラクターは画面の中ほどに置き、
        /// 1 日を回していて、9 時、12 時、15 時に予定が始まる計画があることにする。
        /// </summary>
        [UnitySetUp]
        public IEnumerator CreateSandbox()
        {
            Sandbox?.Dispose();
            Sandbox = new PlanSandbox();
            yield return PlanSandbox.WaitFrames();
            Sandbox.ReplaceInput();
            yield return PlanSandbox.WaitFrames();
            Sandbox.MoveCharacterTo(0.6f);
            Sandbox.Source.Plan = PlanScenes.ThreeEntries();
            Sandbox.Source.CanRemake = true;
        }

        /// <summary>場を片付ける。</summary>
        [TearDown]
        public void DisposeSandbox()
        {
            Sandbox?.Dispose();
        }

        /// <summary>準備が失敗して残った場を片付ける。</summary>
        [OneTimeTearDown]
        public void DisposeLeftSandbox()
        {
            Sandbox?.Dispose();
        }
    }
}
