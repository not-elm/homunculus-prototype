using System.Linq;
using System.Threading.Tasks;
using Hmcs.Actions.Tests.Editor;
using NUnit.Framework;
using static Hmcs.Memory.Tests.Editor.DailyPlanSamples;

namespace Hmcs.Living.Tests.Editor
{
    /// <summary>時計が進んだときに、過ぎた行動を飛ばし、日が変われば次の計画に進み、計画が始まる前は待つことを確かめる。</summary>
    public sealed class DayLoopClockTests
    {
        LivingSandbox sandbox;

        /// <summary>テストごとに、空のデータベースと、3 つの行動を用意する。</summary>
        [SetUp]
        public async Task SetUp()
        {
            sandbox = await LivingSandbox.CreateAsync();
        }

        /// <summary>回しているものを止めて、片付ける。</summary>
        [TearDown]
        public async Task TearDown()
        {
            await sandbox.DisposeAsync();
        }

        /// <summary>AI の答えが遅れて、終わりの時刻が過ぎていた行動は、実行せずに飛ばし、知らせもしない。</summary>
        [Test]
        public async Task RunAsync_AnswerArrivesLate_SkipsPastStep()
        {
            await sandbox.SavePlanAsync();
            var held = sandbox.Model.Hold();
            sandbox.Start();
            await sandbox.Model.WaitForCallsAsync(1);

            sandbox.Now = At(13, 9, 25);
            held.TrySetResult(LivingSandbox.StepsAnswer(("09:00", "read", "図鑑を読む"), ("09:20", "stretch", "体を伸ばす")));
            await Frames.UntilAsync(() => sandbox.Stretch.Starts == 1);

            Assert.That(sandbox.Read.Starts, Is.Zero);
            Assert.That(
                sandbox.Events, Is.EqualTo(new[] { "plan 12/13", "schedule 09:00-12:00", "start stretch 09:20-12:00" }));
        }

        /// <summary>時計が大きく進んだら、実行中の行動を終わらせ、残りの行動は実行せずに、今の時刻を含む予定を分ける。</summary>
        [Test]
        public async Task RunAsync_ClockJumpsAhead_SkipsRestAndDecomposesCurrentEntry()
        {
            await sandbox.SavePlanAsync();
            sandbox.Model.ReplySteps(("09:00", "read", "図鑑を読む"), ("09:20", "stretch", "体を伸ばす"));
            sandbox.Model.ReplySteps(("15:00", "sleep", "昼寝をする"));
            sandbox.Start();
            await Frames.UntilAsync(() => sandbox.Read.Starts == 1);

            sandbox.Now = At(13, 15);
            await Frames.UntilAsync(() => sandbox.Sleep.Starts == 1);

            Assert.That(sandbox.Stretch.Starts, Is.Zero);
            Assert.That(sandbox.Events.Skip(3), Is.EqualTo(new[]
            {
                "end read TimeLimitReached", "schedule 15:00-23:00", "start sleep 15:00-23:00"
            }));
        }

        /// <summary>午前 4 時をまたいだら、次の日の計画を作って保存し、その最初の予定を分ける。</summary>
        [Test]
        public async Task RunAsync_DayEnds_CreatesNextDayPlan()
        {
            await sandbox.SavePlanAsync();
            sandbox.Now = At(14, 3);
            sandbox.Model.ReplySteps(("03:00", "sleep", "眠っている"));
            sandbox.Model.Reply(("04:00", "眠る"), ("08:00", "本を読む"));
            sandbox.Model.ReplySteps(("04:00", "sleep", "まだ眠っている"));
            sandbox.Start();
            await Frames.UntilAsync(() => sandbox.Sleep.Starts == 1);

            sandbox.Now = At(14, 4);
            await Frames.UntilAsync(() => sandbox.Sleep.Starts == 2);

            Assert.That(ToPairs(await sandbox.FindPlanAsync(14)), Is.EqualTo(new[] { (At(14, 4), "眠る"), (At(14, 8), "本を読む") }));
            Assert.That(sandbox.Events.Skip(3), Is.EqualTo(new[]
            {
                "end sleep TimeLimitReached", "plan 12/14", "schedule 04:00-08:00", "start sleep 04:00-08:00"
            }));
        }

        /// <summary>何日も時計が進んだら、今日の計画だけを作る。間の日の計画は作らない。</summary>
        [Test]
        public async Task RunAsync_ClockJumpsDays_CreatesOnlyTodaysPlan()
        {
            await sandbox.SavePlanAsync();
            sandbox.Model.ReplySteps(("09:00", "read", "図鑑を読む"));
            sandbox.Model.Reply(("10:00", "本を読む"));
            sandbox.Model.ReplySteps(("10:00", "read", "図鑑を読む"));
            sandbox.Start();
            await Frames.UntilAsync(() => sandbox.Read.Starts == 1);

            sandbox.Now = At(16, 10);
            await Frames.UntilAsync(() => sandbox.Read.Starts == 2);

            Assert.That(sandbox.Model.Calls.Count, Is.EqualTo(3));
            Assert.That((await sandbox.FindPlanAsync(16)).Date, Is.EqualTo(At(16, 0)));
            Assert.That((await sandbox.FindPlanAsync(15)).Date, Is.EqualTo(At(13, 0)));
        }

        /// <summary>今の時刻が、計画の最初の予定より前なら、その時刻まで、分解も行動の実行もせずに待つ。</summary>
        [Test]
        public async Task RunAsync_BeforeFirstEntry_WaitsUntilItStarts()
        {
            await sandbox.SavePlanAsync(Create(sandbox.Persona.Id, (At(13, 10), "本を読む"), (At(13, 23), "眠る")));
            sandbox.Model.ReplySteps(("10:00", "read", "図鑑を読む"));
            sandbox.Start();

            sandbox.Now = At(13, 9, 59);
            await Frames.WaitAsync(20);
            Assert.That(sandbox.Model.Calls, Is.Empty);
            Assert.That(sandbox.Read.Starts, Is.Zero);

            sandbox.Now = At(13, 10);
            await Frames.UntilAsync(() => sandbox.Read.Starts == 1);

            Assert.That(sandbox.Events, Is.EqualTo(new[] { "plan 12/13", "schedule 10:00-23:00", "start read 10:00-23:00" }));
        }

        /// <summary>計画を作ってもらうとき、登録されている行動の説明を、できることとして渡す。</summary>
        [Test]
        public async Task RunAsync_Planning_SendsActionDescriptionsAsAbilities()
        {
            sandbox.ReplyPlan();
            sandbox.Model.ReplySteps(("09:00", "read", "図鑑を読む"));

            sandbox.Start();
            await Frames.UntilAsync(() => sandbox.Read.Starts == 1);

            var material = sandbox.Model.Calls[0].Material;
            Assert.That(material, Does.Contain("- 椅子に座って、本を読む。\n- 立ち上がって、体を伸ばす。\n- ベッドで眠る。"));
        }

        /// <summary>回している間に登録された行動は、次に予定を分けるときから選べる。</summary>
        [Test]
        public async Task RunAsync_ActionRegisteredLater_IsOfferedAtNextDecomposition()
        {
            await sandbox.SavePlanAsync();
            sandbox.Model.ReplySteps(("09:00", "read", "図鑑を読む"));
            sandbox.Model.ReplySteps(("12:00", "hum", "鼻歌を歌いながら作る"));
            sandbox.Start();
            await Frames.UntilAsync(() => sandbox.Read.Starts == 1);

            var hum = sandbox.Register("hum", "鼻歌を歌う。");
            sandbox.Now = At(13, 12);
            await Frames.UntilAsync(() => hum.Starts == 1);

            Assert.That(sandbox.Model.Calls[0].Material, Does.Not.Contain("hum"));
            Assert.That(sandbox.Model.Calls[1].Material, Does.Contain("hum: 鼻歌を歌う。"));
        }
    }
}
