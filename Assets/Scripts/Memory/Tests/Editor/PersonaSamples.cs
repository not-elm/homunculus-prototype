using System;

namespace Hmcs.Memory.Tests.Editor
{
    /// <summary>テストで使うペルソナを作る。</summary>
    internal static class PersonaSamples
    {
        /// <summary>決まりに合う値のペルソナを作る。渡した項目だけを置き換える。</summary>
        /// <param name="id">ID。渡さなければ、新しく作る。</param>
        /// <param name="name">名前。</param>
        /// <param name="age">年齢。不詳なら null。</param>
        /// <param name="gender">性別。</param>
        /// <param name="firstPerson">一人称。</param>
        /// <param name="innateTraits">先天的な特徴。</param>
        /// <param name="currentTraits">現在の特徴。</param>
        /// <param name="lifestyle">ライフスタイル。</param>
        /// <param name="currentGoal">現在の目標。</param>
        internal static Persona Create(
            Guid? id = null,
            string name = "ミナ",
            int? age = 20,
            PersonaGender gender = PersonaGender.Female,
            string firstPerson = "わたし",
            string innateTraits = "物静か",
            string currentTraits = "星に興味がある",
            string lifestyle = "8時に起きて23時に寝る",
            string currentGoal = "星座を覚える")
        {
            return new Persona(
                id ?? Guid.NewGuid(),
                name,
                age,
                gender,
                firstPerson,
                innateTraits,
                currentTraits,
                lifestyle,
                currentGoal);
        }
    }
}
