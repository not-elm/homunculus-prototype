using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using Hmcs.Llm;
using Hmcs.Memory;
using Hmcs.Memory.Tests.Editor;
using NUnit.Framework;
using static Hmcs.Memory.Tests.Editor.DailyPlanSamples;

namespace Hmcs.Remembering.Tests.Editor
{
    /// <summary>返事のために、関係のまとめと直前の発言を問いにして記憶を選ぶことと、失敗しても止まらないことを確かめる。</summary>
    public sealed class ReplyRecallTests
    {
        MemorySandbox sandbox;

        /// <summary>テストごとに、空のデータベースと、記憶を足す部品を用意する。</summary>
        [SetUp]
        public async Task SetUp()
        {
            sandbox = await MemorySandbox.CreateAsync();
        }

        /// <summary>片付ける。</summary>
        [TearDown]
        public async Task TearDown()
        {
            await sandbox.DisposeAsync();
        }

        /// <summary>
        /// 関係のまとめがあるときは、埋め込みの頼みは 1 回で、関係のまとめと、渡した 4 つの発言を 1 行ずつ書いた問いの、2 つが入る。
        /// 話し手は、利用者が「利用者」、キャラクターが名前である。
        /// </summary>
        [Test]
        public async Task RecallAsync_WithSummary_AsksTwoQueriesInOneRequest()
        {
            await sandbox.SaveFilledAsync(MemorySource.Conversation, "利用者と星の話をした。", At(16, 10));
            await sandbox.StartRelationshipAsync();
            var recall = CreateRecall();
            var before = sandbox.Embedder.Requests.Count;

            await recall.RecallAsync(sandbox.Persona, Utterances("星が好き", "どの星？", "オリオン座", "いいね。今夜見える？"), CancellationToken.None);

            var name = sandbox.Persona.Name;
            Assert.That(sandbox.Embedder.Requests.Count - before, Is.EqualTo(1));
            Assert.That(sandbox.Embedder.Requests.Last(), Is.EqualTo(new[]
            {
                FakeMemoryModel.DefaultRelationship,
                $"利用者: 星が好き\n{name}: どの星？\n利用者: オリオン座\n{name}: いいね。今夜見える？"
            }));
        }

        /// <summary>関係のまとめがないときは、埋め込みの頼みに入る問いは、発言の問い 1 つだけである。</summary>
        [Test]
        public async Task RecallAsync_WithoutSummary_AsksUtteranceQueryOnly()
        {
            await sandbox.StartRelationshipAsync();

            await CreateRecall().RecallAsync(sandbox.Persona, Utterances("こんにちは", "こんにちは。", "元気？"), CancellationToken.None);

            Assert.That(sandbox.Embedder.Requests.Single(), Is.EqualTo(new[]
            {
                $"利用者: こんにちは\n{sandbox.Persona.Name}: こんにちは。\n利用者: 元気？"
            }));
        }

        /// <summary>初めての発言なら、発言の問いは、今の利用者の発言の 1 行だけである。</summary>
        [Test]
        public async Task RecallAsync_FirstUtterance_AsksOneLine()
        {
            await sandbox.StartRelationshipAsync();

            await CreateRecall().RecallAsync(sandbox.Persona, Utterances("はじめまして"), CancellationToken.None);

            Assert.That(sandbox.Embedder.Requests.Single(), Is.EqualTo(new[] { "利用者: はじめまして" }));
        }

        /// <summary>2 つの問いで 15 件ずつ選び、そのうち 5 件が同じ記憶なら、25 件が、作った時刻の古い順に返る。</summary>
        [Test]
        public async Task RecallAsync_TwoQueriesOverlap_Returns25InCreatedOrder()
        {
            await sandbox.Store.SaveRelationshipAsync(
                new RelationshipSummary(sandbox.Persona.Id, "利用者は星が好きだ。", At(14, 0), 0), CancellationToken.None);
            await sandbox.StartRelationshipAsync();
            var recall = CreateRecall();
            sandbox.Embedder.Map("利用者は星が好きだ。", Axis(0));
            sandbox.Embedder.Map("利用者: 星の話", Axis(1));
            var expected = new List<string>();
            for (var i = 0; i < 25; i++)
            {
                var vector = i < 10 ? Axis(0) : i < 20 ? Axis(1) : Both();
                var text = $"記憶 {i}";
                await SaveAsync(text, vector, At(15, 0).AddMinutes(25 - i));
                expected.Insert(0, text);
            }

            var memories = await recall.RecallAsync(sandbox.Persona, Utterances("星の話"), CancellationToken.None);

            Assert.That(memories.Select(memory => memory.Text), Is.EqualTo(expected));
        }

        /// <summary>
        /// 埋め込みの頼みが、待てば直る種類の失敗になったら、何も選ばずに返り、頼み直さない。
        /// ログには種類だけが出て、問いの文は出ない。
        /// </summary>
        [Test]
        public async Task RecallAsync_EmbeddingFails_ReturnsEmptyWithoutRetry()
        {
            await sandbox.StartRelationshipAsync();
            sandbox.Embedder.Fail(new LlmException(LlmFailureKind.Temporary, "混んでいます。"));

            var memories = await CreateRecall().RecallAsync(sandbox.Persona, Utterances("ひみつの話"), CancellationToken.None);

            Assert.That(memories, Is.Empty);
            Assert.That(sandbox.Embedder.Requests.Count, Is.EqualTo(1));
            Assert.That(sandbox.Logs, Does.Contain("[Memory] 返事のための記憶を選べなかった（LlmException: Temporary）。"));
            Assert.That(sandbox.Logs, Has.None.Contains("ひみつ"));
        }

        /// <summary>記憶の保存先を読めなければ、何も選ばずに返る。</summary>
        [Test]
        public async Task RecallAsync_CannotReadMemories_ReturnsEmpty()
        {
            await SaveAsync("壊れる記憶", Axis(0), At(16, 9));
            await sandbox.StartRelationshipAsync();
            await sandbox.ExecuteAsync("UPDATE memories SET created = '9時ごろ'");

            var memories = await CreateRecall().RecallAsync(sandbox.Persona, Utterances("こんにちは"), CancellationToken.None);

            Assert.That(memories, Is.Empty);
            Assert.That(sandbox.Logs, Does.Contain("[Memory] 返事のための記憶を選べなかった（IOException）。"));
        }

        /// <summary>選べたら、かかった時間と数をログに出す。ログには、問いの文も、記憶の文も出ない。</summary>
        [Test]
        public async Task RecallAsync_Picked_LogsTimeAndCountsWithoutText()
        {
            await SaveAsync("ひみつの記憶", Axis(0), At(16, 9));
            await sandbox.StartRelationshipAsync();

            var memories = await CreateRecall().RecallAsync(sandbox.Persona, Utterances("ひみつの問い"), CancellationToken.None);

            Assert.That(memories.Select(memory => memory.Text), Is.EqualTo(new[] { "ひみつの記憶" }));
            Assert.That(sandbox.Logs, Has.Some.StartsWith("[Memory] 返事のために記憶を選んだ（問い 1 個、候補 1 件、選んだ 1 件、埋め込み "));
            Assert.That(sandbox.Logs, Has.None.Contains("ひみつ"));
        }

        /// <summary>取り消された合図で頼むと、何も頼まずに、取り消しとして終わる。</summary>
        [Test]
        public async Task RecallAsync_Canceled_EndsAsCanceled()
        {
            await sandbox.StartRelationshipAsync();
            using var canceled = new CancellationTokenSource();
            canceled.Cancel();

            await AsyncAssert.ThrowsAsync<OperationCanceledException>(async () =>
                await CreateRecall().RecallAsync(sandbox.Persona, Utterances("こんにちは"), canceled.Token));

            Assert.That(sandbox.Embedder.Requests, Is.Empty);
        }

        /// <summary>ほかのペルソナのためには、何も頼まず、何も選ばない。</summary>
        [Test]
        public async Task RecallAsync_OtherPersona_ReturnsEmpty()
        {
            await SaveAsync("記憶", Axis(0), At(16, 9));
            await sandbox.StartRelationshipAsync();
            var other = PersonaSamples.Create();
            var utterances = new[] { new ChatUtterance(other.Id, ChatSpeaker.User, "こんにちは", At(16, 14)) };

            var memories = await CreateRecall().RecallAsync(other, utterances, CancellationToken.None);

            Assert.That(memories, Is.Empty);
            Assert.That(sandbox.Embedder.Requests, Is.Empty);
        }

        static float[] Axis(int index)
        {
            var vector = new float[FakeEmbeddingModel.Dimensions];
            vector[index] = 1f;
            return vector;
        }

        static float[] Both()
        {
            var vector = Axis(0);
            vector[1] = 1f;
            return vector;
        }

        ReplyRecall CreateRecall()
        {
            var retriever = new MemoryRetriever(sandbox.Store, FakeEmbeddingModel.ModelName, () => sandbox.Now);
            return new ReplyRecall(sandbox.Embedder, retriever, sandbox.Relationship);
        }

        /// <summary>利用者とキャラクターが交互に話した発言を作る。利用者から話し始める。保存はしない。</summary>
        /// <param name="texts">発言の文。話した順に並べる。</param>
        ChatUtterance[] Utterances(params string[] texts)
        {
            return texts
                .Select((text, i) => new ChatUtterance(
                    sandbox.Persona.Id, i % 2 == 0 ? ChatSpeaker.User : ChatSpeaker.Character, text, At(16, 13).AddMinutes(i)))
                .ToArray();
        }

        /// <summary>重要度 5 と、渡した埋め込みが付いた行動の記憶を保存する。最後に使った時刻は、すべて 16 日の 12 時にする。</summary>
        /// <param name="text">記憶の文。</param>
        /// <param name="vector">埋め込み。</param>
        /// <param name="created">作った時刻。</param>
        UniTask<MemoryRecord> SaveAsync(string text, float[] vector, DateTime created)
        {
            return sandbox.Store.AddAsync(
                new MemoryRecord(
                    0, sandbox.Persona.Id, MemoryKind.Observation, MemorySource.Action, text, created, At(16, 12), 5,
                    new MemoryEmbedding(vector, FakeEmbeddingModel.ModelName), null),
                CancellationToken.None);
        }
    }
}
