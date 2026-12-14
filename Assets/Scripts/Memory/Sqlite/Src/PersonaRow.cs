using System;
using System.IO;
using SQLite;

namespace Hmcs.Memory.Sqlite
{
    /// <summary>
    /// personas 表の 1 行。どのプロパティにも <see cref="ColumnAttribute"/> を付ける。
    /// 付けないと、ビルドのときに、使われていないコードとして削られることがある。
    /// </summary>
    internal sealed class PersonaRow
    {
        /// <summary>読み書きする列。<see cref="ToValues"/> の値と同じ順に並べる。</summary>
        internal const string Columns =
            "id, name, age, gender, first_person, innate_traits, current_traits, lifestyle, current_goal";

        /// <summary>ID。小文字のハイフン付きの文字列。</summary>
        [Column("id")]
        public string Id { get; set; }

        /// <summary>名前。</summary>
        [Column("name")]
        public string Name { get; set; }

        /// <summary>年齢。不詳なら null。</summary>
        [Column("age")]
        public int? Age { get; set; }

        /// <summary>性別を表す語。</summary>
        [Column("gender")]
        public string Gender { get; set; }

        /// <summary>一人称。</summary>
        [Column("first_person")]
        public string FirstPerson { get; set; }

        /// <summary>先天的な特徴。</summary>
        [Column("innate_traits")]
        public string InnateTraits { get; set; }

        /// <summary>現在の特徴。</summary>
        [Column("current_traits")]
        public string CurrentTraits { get; set; }

        /// <summary>ライフスタイル。</summary>
        [Column("lifestyle")]
        public string Lifestyle { get; set; }

        /// <summary>現在の目標。</summary>
        [Column("current_goal")]
        public string CurrentGoal { get; set; }

        /// <summary>ペルソナを、<see cref="Columns"/> の順に並べた値にする。</summary>
        /// <param name="persona">値にするペルソナ。</param>
        internal static object[] ToValues(Persona persona)
        {
            return new object[]
            {
                ToText(persona.Id),
                persona.Name,
                persona.Age,
                ToText(persona.Gender),
                persona.FirstPerson,
                persona.InnateTraits,
                persona.CurrentTraits,
                persona.Lifestyle,
                persona.CurrentGoal,
            };
        }

        /// <summary>ID を、表に入れる文字列にする。</summary>
        /// <param name="id">文字列にする ID。</param>
        internal static string ToText(Guid id)
        {
            return id.ToString("D");
        }

        /// <summary>この行をペルソナにする。</summary>
        /// <exception cref="IOException">値がペルソナの決まりに合わない。ほかのツールで書き換えられたときに起きる。</exception>
        internal Persona ToPersona()
        {
            try
            {
                return CreatePersona();
            }
            catch (Exception error) when (error is ArgumentException or FormatException)
            {
                throw new IOException($"保存されているペルソナ {Id} を読めませんでした: {error.Message}", error);
            }
        }

        Persona CreatePersona()
        {
            return new Persona(
                Guid.Parse(Id),
                Name,
                Age,
                ParseGender(Gender),
                FirstPerson,
                InnateTraits,
                CurrentTraits,
                Lifestyle,
                CurrentGoal);
        }

        /// <summary>性別を、表に入れる語にする。</summary>
        /// <remarks>enum の名前は使わない。コードで名前を変えただけで、保存済みのデータが読めなくなるためである。</remarks>
        /// <param name="gender">語にする性別。</param>
        static string ToText(PersonaGender gender)
        {
            return gender switch
            {
                PersonaGender.Male => "male",
                PersonaGender.Female => "female",
                PersonaGender.Neither => "neither",
                PersonaGender.Unknown => "unknown",
                _ => throw new ArgumentOutOfRangeException(nameof(gender), gender, null),
            };
        }

        static PersonaGender ParseGender(string text)
        {
            return text switch
            {
                "male" => PersonaGender.Male,
                "female" => PersonaGender.Female,
                "neither" => PersonaGender.Neither,
                "unknown" => PersonaGender.Unknown,
                _ => throw new ArgumentOutOfRangeException(nameof(text), text, null),
            };
        }
    }
}
