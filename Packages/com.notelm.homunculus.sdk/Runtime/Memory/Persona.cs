using System;

namespace Hmcs.Memory
{
    /// <summary>キャラクター 1 体の人物像。作ったあとは変わらないので、値を変えるときは新しく作る。</summary>
    public sealed class Persona
    {
        /// <summary>値を確かめて、ペルソナを作る。</summary>
        /// <param name="id">ほかのペルソナと重ならない ID。</param>
        /// <param name="name">名前。空や空白だけにはできない。</param>
        /// <param name="age">年齢。不詳なら null。</param>
        /// <param name="gender">性別。</param>
        /// <param name="firstPerson">一人称。空や空白だけにはできない。</param>
        /// <param name="innateTraits">先天的な特徴。空でもよい。</param>
        /// <param name="currentTraits">現在の特徴。空でもよい。</param>
        /// <param name="lifestyle">ライフスタイル。空でもよい。</param>
        /// <param name="currentGoal">現在の目標。空でもよい。</param>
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
            Name = StorableText.RequireFilled(name, nameof(name));
            Age = RequireAge(age, nameof(age));
            Gender = RequireDefined(gender, nameof(gender));
            FirstPerson = StorableText.RequireFilled(firstPerson, nameof(firstPerson));
            InnateTraits = StorableText.Require(innateTraits, nameof(innateTraits));
            CurrentTraits = StorableText.Require(currentTraits, nameof(currentTraits));
            Lifestyle = StorableText.Require(lifestyle, nameof(lifestyle));
            CurrentGoal = StorableText.Require(currentGoal, nameof(currentGoal));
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
    }
}
