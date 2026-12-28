using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Hmcs.Actions.Tests.Editor;
using Hmcs.Remembering.Tests.Editor;
using NUnit.Framework;
using UnityEngine;

namespace Hmcs.Living.Tests.Editor
{
    /// <summary>行動の間に考えさせるときに、行動の表示名と、することの文が、「今していること」として AI に渡ることを確かめる。</summary>
    public sealed class ActionMindTests
    {
        MemorySandbox sandbox;
        FakeAction action;

        /// <summary>テストごとに、空のデータベースと、考える部品と、表示名が「本を読む」の行動を用意する。</summary>
        [SetUp]
        public async Task SetUp()
        {
            sandbox = await MemorySandbox.CreateAsync();
            sandbox.StartThinker();
            action = FakeAction.Create("read", "椅子に座って、本を読む。", "本を読む");
        }

        /// <summary>片付ける。</summary>
        [TearDown]
        public async Task TearDown()
        {
            Object.DestroyImmediate(action);
            await sandbox.DisposeAsync();
        }

        /// <summary>今していることに、行動の表示名と、することの文が入る。することの文がなければ、表示名だけが入る。</summary>
        /// <param name="detail">することの文。</param>
        /// <param name="doing">「今していること」に入るはずの文。</param>
        [TestCase("土星の章を読む", "本を読む: 土星の章を読む")]
        [TestCase("", "本を読む")]
        [TestCase("  ", "本を読む")]
        public async Task ThinkAsync_SendsDisplayNameAndDetail(string detail, string doing)
        {
            var thought = await new ActionMind(sandbox.Thinker).ThinkAsync(action, detail, "土星の環", CancellationToken.None);

            Assert.That(thought, Is.EqualTo(FakeMemoryModel.DefaultThought));
            var material = sandbox.Model.ThoughtCalls.Single().Messages[0].Text;
            Assert.That(material, Does.Contain($"\n\n# 今していること\n{doing}\n\n"));
            Assert.That(material, Does.EndWith("\n\n# 考えること\n土星の環"));
        }
    }
}
