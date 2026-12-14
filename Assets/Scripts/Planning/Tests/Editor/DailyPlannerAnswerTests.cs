using System;
using System.Threading;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using Hmcs.Llm;
using Hmcs.Memory.Tests.Editor;
using NUnit.Framework;
using static Hmcs.Memory.Tests.Editor.DailyPlanSamples;

namespace Hmcs.Planning.Tests.Editor
{
    /// <summary>AI の答えから、隙間も重なりもない計画ができることを確かめる。</summary>
    public sealed class DailyPlannerAnswerTests
    {
        PlanningSandbox sandbox;

        /// <summary>テストごとに、空のデータベースを用意する。</summary>
        [SetUp]
        public async Task SetUp()
        {
            sandbox = await PlanningSandbox.CreateAsync();
        }

        /// <summary>データベースを片付ける。</summary>
        [TearDown]
        public async Task TearDown()
        {
            await sandbox.DisposeAsync();
        }

        /// <summary>順番の乱れた答えは、始まる時刻の順に並べる。</summary>
        [Test]
        public async Task GetOrCreateAsync_EntriesOutOfOrder_AreSorted()
        {
            sandbox.Model.Reply(("12:00", "昼寝する"), ("01:00", "眠る"), ("9:00", "本を読む"), ("18:00", "歌う"));

            await AssertPlanAsync(
                At(13, 9),
                (At(13, 9), "本を読む"), (At(13, 12), "昼寝する"), (At(13, 18), "歌う"), (At(14, 1), "眠る"));
        }

        /// <summary>最初の予定が遅れて始まる答えでは、計画の始まりから始める。</summary>
        [Test]
        public async Task GetOrCreateAsync_FirstEntryStartsLate_IsMovedToStart()
        {
            sandbox.Model.Reply(("10:00", "本を読む"), ("12:00", "昼寝する"));

            await AssertPlanAsync(At(13, 9), (At(13, 9), "本を読む"), (At(13, 12), "昼寝する"));
        }

        /// <summary>頼んだ時刻より前に終わる予定は入れず、続いている予定は、頼んだ時刻からにする。</summary>
        [Test]
        public async Task GetOrCreateAsync_EntriesBeforeNow_KeepsOnlyOngoingOne()
        {
            sandbox.Model.Reply(("09:00", "本を読む"), ("14:00", "昼寝する"), ("16:00", "歌う"));

            await AssertPlanAsync(At(13, 14, 20), (At(13, 14, 20), "昼寝する"), (At(13, 16), "歌う"));
        }

        /// <summary>頼んだ時刻にちょうど始まる予定があれば、その前の予定は入れない。</summary>
        [Test]
        public async Task GetOrCreateAsync_EntryStartsExactlyNow_ReplacesOngoingOne()
        {
            sandbox.Model.Reply(("09:00", "本を読む"), ("14:20", "昼寝する"));

            await AssertPlanAsync(At(13, 14, 20), (At(13, 14, 20), "昼寝する"));
        }

        /// <summary>同じ時刻に始まる予定は、あとに答えたものだけを入れる。</summary>
        [Test]
        public async Task GetOrCreateAsync_EntriesAtSameTime_KeepsLastOne()
        {
            sandbox.Model.Reply(("09:00", "本を読む"), ("12:00", "昼寝する"), ("12:00", "歌う"), ("13:00", "眠る"));

            await AssertPlanAsync(At(13, 9), (At(13, 9), "本を読む"), (At(13, 12), "歌う"), (At(13, 13), "眠る"));
        }

        /// <summary>時刻かすることが使えない予定だけを除き、残りで計画を作って保存する。</summary>
        [Test]
        public async Task GetOrCreateAsync_SomeEntriesUnusable_KeepsOthers()
        {
            sandbox.Model.ReplyText(@"{""entries"":[
{""start_time"":""24:00"",""activity"":""歌う""}, {""start_time"":""昼ごろ"",""activity"":""歌う""},
{""start_time"":900,""activity"":""歌う""}, {""activity"":""歌う""}, null, 5,
{""start_time"":""10:00"",""activity"":""　""}, {""start_time"":""11:00"",""activity"":null},
{""start_time"":""12:00"",""activity"":""歌う\ud83d""}, {""start_time"":""09:00"",""activity"":""本を読む""}]}");

            await AssertPlanAsync(At(13, 9), (At(13, 9), "本を読む"));

            var saved = await sandbox.Plans.FindLatestAsync(sandbox.Persona.Id, At(13, 0), CancellationToken.None);
            Assert.That(ToPairs(saved), Is.EqualTo(new[] { (At(13, 9), "本を読む") }));
        }

        /// <summary>日付の形をした文も、別の書き方に変えない。</summary>
        [Test]
        public async Task GetOrCreateAsync_ActivityLooksLikeDate_IsKeptAsIs()
        {
            sandbox.Model.Reply(("09:00", "2026-12-13T09:00:00+09:00"));

            await AssertPlanAsync(At(13, 9), (At(13, 9), "2026-12-13T09:00:00+09:00"));
        }

        /// <summary>使える予定が 1 つもない答えは、使えない答えだったと分かる失敗にし、何も保存しない。使った量も知らせる。</summary>
        /// <param name="answer">使える予定のない答えの文。</param>
        [TestCase(@"{""entries"":[]}")]
        [TestCase(@"{""entries"":[{""start_time"":""ひみつ"",""activity"":""ひみつ""}]}")]
        [TestCase(@"{""entries"":""ひみつ""}")]
        [TestCase(@"{""ひみつ"":1}")]
        [TestCase(@"[""ひみつ""]")]
        [TestCase("ひみつ")]
        public async Task GetOrCreateAsync_NoUsableEntry_Fails(string answer)
        {
            var usage = new TokenUsage(100, 20);
            sandbox.Model.ReplyText(answer, usage);

            var error = await AsyncAssert.ThrowsAsync<LlmException>(async () => await sandbox.AskAsync(At(13, 9)));

            Assert.That(error.Kind, Is.EqualTo(LlmFailureKind.UnusableAnswer));
            Assert.That(error.Usage, Is.SameAs(usage));
            Assert.That(error.ToString(), Does.Not.Contain("ひみつ"));
            Assert.That(
                await sandbox.Plans.FindLatestAsync(sandbox.Persona.Id, At(13, 0), CancellationToken.None), Is.Null);
        }

        async UniTask AssertPlanAsync(DateTime now, params (DateTime Start, string Activity)[] expected)
        {
            Assert.That(ToPairs(await sandbox.AskAsync(now)), Is.EqualTo(expected));
        }
    }
}
