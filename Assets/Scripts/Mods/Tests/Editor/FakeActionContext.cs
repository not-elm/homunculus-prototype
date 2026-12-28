using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using Hmcs.Actions;

namespace Hmcs.Mods.Tests.Editor
{
    /// <summary>テスト用の、行動に渡すもの。考えることとログの文を覚え、決めておいた考えを順に返す。体は使えない。</summary>
    internal sealed class FakeActionContext : IActionContext
    {
        readonly Queue<string> thoughts;

        /// <summary>することと、返す考えを決めて作る。</summary>
        /// <param name="detail">この実行ですること。</param>
        /// <param name="thoughts">頼まれた順に返す考え。考えられなかったことにする回は null にする。</param>
        internal FakeActionContext(string detail, params string[] thoughts)
        {
            Detail = detail;
            this.thoughts = new Queue<string>(thoughts);
        }

        /// <inheritdoc />
        public DateTime EndsAt => DateTime.MaxValue;

        /// <inheritdoc />
        public ICharacterBody Body => throw new NotSupportedException("体は使いません。");

        /// <inheritdoc />
        public string Detail { get; }

        /// <summary>考えさせられたこと。頼まれた順に並ぶ。</summary>
        internal List<string> Topics { get; } = new List<string>();

        /// <summary>ログに書かれた文。書かれた順に並ぶ。</summary>
        internal List<string> Notes { get; } = new List<string>();

        /// <inheritdoc />
        public UniTask<string> ThinkAsync(string topic, CancellationToken cancellationToken)
        {
            Topics.Add(topic);
            return UniTask.FromResult(thoughts.Dequeue());
        }

        /// <inheritdoc />
        public void LogActivity(string text)
        {
            Notes.Add(text);
        }
    }
}
