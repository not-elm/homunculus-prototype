using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using Hmcs.Memory;

namespace Hmcs.App
{
    /// <summary>ペルソナを作る画面ができるまで、アプリを動かすために使う、仮のペルソナ。</summary>
    /// <remarks>最初から入れておくキャラクターの名前と性格は、まだ決めていない。これは、その答えではない。</remarks>
    internal static class ProvisionalPersona
    {
        /// <summary>保存されている最初のペルソナを返す。1 人もいなければ、仮のペルソナを保存して返す。</summary>
        /// <param name="personas">ペルソナの保存先。</param>
        /// <param name="cancellationToken">取り消しの合図。</param>
        internal static async UniTask<Persona> FindOrSaveAsync(IPersonaStore personas, CancellationToken cancellationToken)
        {
            var saved = await personas.ListAsync(cancellationToken);
            if (saved.Count > 0) return saved[0];

            var persona = Create();
            await personas.SaveAsync(persona, cancellationToken);
            return persona;
        }

        static Persona Create()
        {
            return new Persona(
                Guid.NewGuid(),
                "ミナ",
                20,
                PersonaGender.Female,
                "わたし",
                "物静かで、こつこつ続ける",
                "星に興味がある",
                "8時に起きて23時に寝る",
                "冬の星座を10個覚える");
        }
    }
}
