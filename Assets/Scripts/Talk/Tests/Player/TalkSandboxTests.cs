using System.Collections;
using NUnit.Framework;
using UnityEngine.TestTools;

namespace Hmcs.Talk.Tests.Player
{
    /// <summary>会話の画面の場を使うテストの元。テストごとに場を作り、必ず片付ける。</summary>
    /// <remarks>
    /// 準備が失敗したテストでは、<see cref="TearDownAttribute"/> のメソッドは呼ばれない。そのときに残った場は、次の場を作るときか、
    /// 最後の <see cref="OneTimeTearDownAttribute"/> で片付ける。
    /// </remarks>
    public abstract class TalkSandboxTests
    {
        /// <summary>このテストの場。</summary>
        private protected TalkSandbox Sandbox { get; private set; }

        /// <summary>場を作り、画面ができるのを待って、入力をテスト用に差し替える。</summary>
        [UnitySetUp]
        public IEnumerator CreateSandbox()
        {
            Sandbox?.Dispose();
            Sandbox = new TalkSandbox();
            yield return TalkSandbox.WaitFrames();
            Sandbox.ReplaceInput();
            yield return TalkSandbox.WaitFrames();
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
