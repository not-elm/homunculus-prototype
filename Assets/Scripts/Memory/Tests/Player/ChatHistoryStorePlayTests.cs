using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using Hmcs.Memory.Sqlite;
using NUnit.Framework;
using UnityEngine;

namespace Hmcs.Memory.Tests.Player
{
    /// <summary>再生中と、ビルドしたプレイヤーの中で、発言を保存できることを確かめる。</summary>
    public sealed class ChatHistoryStorePlayTests
    {
        string folder;

        /// <summary>テストごとに、空のフォルダを用意する。</summary>
        [SetUp]
        public void SetUp()
        {
            folder = Path.Combine(Application.temporaryCachePath, "Hmcs.Memory.Tests", Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(folder);
        }

        /// <summary>フォルダを、中身ごと消す。</summary>
        [TearDown]
        public void TearDown()
        {
            Directory.Delete(folder, true);
        }

        /// <summary>発言が、開き直しても、足した順に、同じ話し手、文、時刻で戻る。</summary>
        [Test]
        public async Task AppendAsync_Utterances_SurviveReopen()
        {
            var personaId = Guid.NewGuid();
            var utterances = new[]
            {
                new ChatUtterance(personaId, ChatSpeaker.User, "おはよう🌟\nよく眠れた？", new DateTime(2026, 12, 13, 10, 0, 5)),
                new ChatUtterance(personaId, ChatSpeaker.Character, "うん、ぐっすり。", new DateTime(2026, 12, 13, 10, 0, 9))
            };
            await using (var database = await OpenAsync())
            {
                foreach (var utterance in utterances) await database.ChatHistory.AppendAsync(utterance, CancellationToken.None);
            }

            await using var reopened = await OpenAsync();
            var loaded = await reopened.ChatHistory.ReadLatestAsync(personaId, 10, CancellationToken.None);

            Assert.That(loaded.Select(utterance => utterance.Speaker), Is.EqualTo(utterances.Select(utterance => utterance.Speaker)));
            Assert.That(loaded.Select(utterance => utterance.Text), Is.EqualTo(utterances.Select(utterance => utterance.Text)));
            Assert.That(loaded.Select(utterance => utterance.Time), Is.EqualTo(utterances.Select(utterance => utterance.Time)));
        }

        async UniTask<MemoryDatabase> OpenAsync()
        {
            return await MemoryDatabase.OpenAsync(Path.Combine(folder, "memory.db"), CancellationToken.None);
        }
    }
}
