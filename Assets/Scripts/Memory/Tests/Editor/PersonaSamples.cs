using System;

namespace Hmcs.Memory.Tests.Editor
{
    /// <summary>テストで使うペルソナを作る。</summary>
    internal static class PersonaSamples
    {
        /// <summary>決まりに合う値のペルソナを作る。渡した項目だけを置き換える。</summary>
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
