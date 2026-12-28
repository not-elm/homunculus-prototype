using System.Threading;
using Cysharp.Threading.Tasks;

namespace Hmcs.Actions.Host
{
    /// <summary>行動の間に、キャラクターに考えさせる口。実行の部品が、行動に代わって呼ぶ。</summary>
    public interface IActionMind
    {
        /// <summary>行動が渡したことについて、キャラクターに考えさせる。メインスレッドから呼ばれる。</summary>
        /// <param name="action">考えさせる行動。</param>
        /// <param name="detail">この実行で、具体的にすること。決まっていなければ空の文。</param>
        /// <param name="topic">考えること。空でも空白だけでもない。</param>
        /// <param name="cancellationToken">取り消しの合図。行動が止められたときと、行動が終わったときにも、取り消される。</param>
        /// <returns>考えた文。考えられなければ null。</returns>
        /// <exception cref="System.OperationCanceledException">取り消された。</exception>
        UniTask<string> ThinkAsync(ActionDefinition action, string detail, string topic, CancellationToken cancellationToken);
    }
}
