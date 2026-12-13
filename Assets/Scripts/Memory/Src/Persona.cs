using System;

namespace Hmcs.Memory
{
    /// <summary>キャラクター 1 体の人物像。作ったあとは変わらないので、値を変えるときは新しく作る。</summary>
    public sealed class Persona
    {
        /// <summary>値を確かめて、ペルソナを作る。</summary>
        /// <param name="age">年齢。不詳なら null。</param>
        /// <exception cref="ArgumentException">
        ///     値が決まりに合わない。<see cref="ArgumentException.ParamName" /> が、合わない項目を示す。
        /// </exception>
        public Persona(
            Guid id,
            string name,
            int? age,
            PersonaGender gender,
            string firstPerson,
            string innateTraits,
            string currentTraits,
            string lifestyle,
            string currentGoal)
        {
            Id = RequireId(id, nameof(id));
            Name = RequireFilled(name, nameof(name));
            Age = RequireAge(age, nameof(age));
            Gender = RequireDefined(gender, nameof(gender));
            FirstPerson = RequireFilled(firstPerson, nameof(firstPerson));
            InnateTraits = RequireText(innateTraits, nameof(innateTraits));
            CurrentTraits = RequireText(currentTraits, nameof(currentTraits));
            Lifestyle = RequireText(lifestyle, nameof(lifestyle));
            CurrentGoal = RequireText(currentGoal, nameof(currentGoal));
        }

        /// <summary>ほかのペルソナと重ならない ID。</summary>
        public Guid Id { get; }

        /// <summary>名前。</summary>
        public string Name { get; }

        /// <summary>年齢。不詳なら null。</summary>
        public int? Age { get; }

        /// <summary>性別。</summary>
        public PersonaGender Gender { get; }

        /// <summary>一人称。</summary>
        public string FirstPerson { get; }

        /// <summary>先天的な特徴。</summary>
        public string InnateTraits { get; }

        /// <summary>現在の特徴。</summary>
        public string CurrentTraits { get; }

        /// <summary>ライフスタイル。</summary>
        public string Lifestyle { get; }

        /// <summary>現在の目標。</summary>
        public string CurrentGoal { get; }

        static Guid RequireId(Guid value, string paramName)
        {
            return value != Guid.Empty ? value : throw new ArgumentException("ID が空です。", paramName);
        }

        static string RequireFilled(string value, string paramName)
        {
            return !string.IsNullOrWhiteSpace(value)
                ? RequireText(value, paramName)
                : throw new ArgumentException("空にはできません。", paramName);
        }

        static int? RequireAge(int? value, string paramName)
        {
            return !(value < 0)
                ? value
                : throw new ArgumentOutOfRangeException(paramName, value, "0 以上か、不詳（null）にします。");
        }

        static PersonaGender RequireDefined(PersonaGender value, string paramName)
        {
            return Enum.IsDefined(typeof(PersonaGender), value)
                ? value
                : throw new ArgumentOutOfRangeException(paramName, value, "決まっている性別ではありません。");
        }

        static string RequireText(string value, string paramName)
        {
            if (value == null) throw new ArgumentNullException(paramName);
            if (!CanBeStored(value)) throw new ArgumentException("保存できない文字を含んでいます。", paramName);

            return value;
        }

        /// <summary>保存したときに、一部が消えたり、別の文字に変わったりしない文かを調べる。</summary>
        /// <remarks>NUL は、そこから後ろが消えることがある。片方だけのサロゲート（壊れた絵文字など）は、別の文字に変わる。</remarks>
        static bool CanBeStored(string value)
        {
            for (var i = 0; i < value.Length; i++)
            {
                if (value[i] == '\0') return false;
                if (!char.IsSurrogate(value[i])) continue;
                if (!char.IsSurrogatePair(value, i)) return false;

                i++;
            }

            return true;
        }
    }
}
