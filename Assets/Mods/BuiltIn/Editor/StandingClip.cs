using UnityEditor;
using UnityEngine;

namespace Hmcs.Mods.BuiltIn.Editor
{
    /// <summary>立ったまま、体の一部を動かす、くり返す人型のクリップ。仮のしぐさを、筋肉の値で作るのに使う。</summary>
    /// <remarks>
    /// 同じアセットを書き換えるので、行動のアセットからの参照は切れない。
    /// 曲線のない筋肉は 0 になる。脚は、0 のままだと、ひざと股が曲がるので、立った姿勢の値を書く。
    /// </remarks>
    internal sealed class StandingClip
    {
        readonly AnimationClip clip;
        readonly float length;

        StandingClip(AnimationClip clip, float length)
        {
            this.clip = clip;
            this.length = length;
        }

        /// <summary>アセットのクリップを、立っているだけの姿勢に作り直す。アセットがなければ作る。</summary>
        /// <param name="path">クリップのアセットのパス。</param>
        /// <param name="length">クリップの長さ（秒）。</param>
        internal static StandingClip Create(string path, float length)
        {
            var clip = FindOrCreateAsset(path);
            clip.ClearCurves();
            var standing = new StandingClip(clip, length);
            standing.Stand();
            foreach (var side in new[] { "Left", "Right" }) standing.StraightenLeg(side);
            return standing;
        }

        /// <summary>筋肉を、ずっと同じ値にしておく。</summary>
        /// <param name="muscle">筋肉の、クリップの中での名前。</param>
        /// <param name="value">値。</param>
        internal void Hold(string muscle, float value)
        {
            SetCurve(muscle, AnimationCurve.Constant(0f, length, value));
        }

        /// <summary>筋肉を、はじめの値から、もう 1 つの値へ動かし、少し止めて、はじめの値に戻す。</summary>
        /// <param name="muscle">筋肉の、クリップの中での名前。</param>
        /// <param name="from">はじめの値。</param>
        /// <param name="to">もう 1 つの値。</param>
        /// <param name="arriveAt">もう 1 つの値に着く時刻（秒）。</param>
        /// <param name="leaveAt">もう 1 つの値から戻り始める時刻（秒）。</param>
        /// <param name="returnAt">はじめの値に戻る時刻（秒）。</param>
        internal void Swing(string muscle, float from, float to, float arriveAt, float leaveAt, float returnAt)
        {
            SetCurve(muscle, new AnimationCurve(
                new Keyframe(0f, from, 0f, 0f),
                new Keyframe(arriveAt, to, 0f, 0f),
                new Keyframe(leaveAt, to, 0f, 0f),
                new Keyframe(returnAt, from, 0f, 0f),
                new Keyframe(length, from, 0f, 0f)));
        }

        /// <summary>くり返すクリップにして、アセットを保存する。</summary>
        internal void Save()
        {
            var settings = AnimationUtility.GetAnimationClipSettings(clip);
            settings.loopTime = true;
            AnimationUtility.SetAnimationClipSettings(clip, settings);
            EditorUtility.SetDirty(clip);
            AssetDatabase.SaveAssets();
        }

        static AnimationClip FindOrCreateAsset(string path)
        {
            var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
            if (clip != null) return clip;

            clip = new AnimationClip();
            AssetDatabase.CreateAsset(clip, path);
            return clip;
        }

        /// <summary>体を、立った高さで、正面に向けておく。この曲線がないと、体が原点に沈む。</summary>
        void Stand()
        {
            Hold("RootT.x", 0f);
            Hold("RootT.y", 1f);
            Hold("RootT.z", 0f);
            Hold("RootQ.x", 0f);
            Hold("RootQ.y", 0f);
            Hold("RootQ.z", 0f);
            Hold("RootQ.w", 1f);
        }

        void StraightenLeg(string side)
        {
            Hold($"{side} Upper Leg Front-Back", 0.6f);
            Hold($"{side} Lower Leg Stretch", 1f);
        }

        void SetCurve(string muscle, AnimationCurve curve)
        {
            AnimationUtility.SetEditorCurve(clip, EditorCurveBinding.FloatCurve("", typeof(Animator), muscle), curve);
        }
    }
}
