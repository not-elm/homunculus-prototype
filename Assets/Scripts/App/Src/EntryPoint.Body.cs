using System.Threading;
using Cysharp.Threading.Tasks;
using Hmcs.Actions;
using Hmcs.Characters;
using UnityEngine;
using UniVRM10;

namespace Hmcs.App
{
    public partial class EntryPoint
    {
        readonly UniTaskCompletionSource<ICharacterBody> loadedBody = new UniTaskCompletionSource<ICharacterBody>();

        /// <summary>読み込んだキャラクターを、行動が動かす体にして、待っている側に渡す。</summary>
        /// <param name="character">読み込んだ直後のキャラクター。</param>
        void GiveBody(Vrm10Instance character)
        {
            loadedBody.TrySetResult(new CharacterBody(character.GetComponent<Animator>()));
        }

        /// <summary>キャラクターの体を待つ。キャラクターを読み込むまで、終わらない。</summary>
        /// <remarks>読み込みに失敗したら、体は来ない。そのときは、取り消されるまで待つ。</remarks>
        /// <param name="cancellationToken">取り消しの合図。</param>
        UniTask<ICharacterBody> WaitForBodyAsync(CancellationToken cancellationToken)
        {
            return loadedBody.Task.AttachExternalCancellation(cancellationToken);
        }
    }
}
