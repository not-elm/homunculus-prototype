using UnityEditor;
using UnityEngine;

namespace Hmcs.Mods.BuiltIn.Editor
{
    /// <summary>仮の、食べるしぐさのクリップを作る。立ったまま、右手を、胸の前と口の前の間で行き来させる。</summary>
    /// <remarks>
    /// 本物のクリップに差し替えるまでの、仮のものである。値を直したら、メニューから作り直す。
    /// 同じアセットを書き換えるので、行動のアセットからの参照は切れない。
    /// 曲線のない筋肉は 0 になる。脚は、0 のままだと、ひざと股が曲がるので、立った姿勢の値を書く。
    /// </remarks>
    internal static class EatClipGenerator
    {
        const string LogPrefix = "[Mods]";
        const string MenuPath = "Homunculus/仮の食べるクリップを作る";
        const string ClipPath = "Assets/Mods/BuiltIn/eat.anim";

        const float RaisedAt = 0.6f;
        const float LoweringAt = 1.2f;
        const float LoweredAt = 1.8f;
        const float Length = 2.4f;

        [MenuItem(MenuPath)]
        static void Generate()
        {
            var clip = FindOrCreateClip();
            clip.ClearCurves();
            Stand(clip);
            foreach (var side in new[] { "Left", "Right" }) StraightenLeg(clip, side);
            LowerLeftArm(clip);
            MoveRightHandBetweenChestAndMouth(clip);
            LeanHeadTowardHand(clip);
            Loop(clip);
            EditorUtility.SetDirty(clip);
            AssetDatabase.SaveAssets();
            Debug.Log($"{LogPrefix} 仮の食べるクリップを作った: {ClipPath}");
        }

        static AnimationClip FindOrCreateClip()
        {
            var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(ClipPath);
            if (clip != null) return clip;

            clip = new AnimationClip();
            AssetDatabase.CreateAsset(clip, ClipPath);
            return clip;
        }

        /// <summary>体を、立った高さで、正面に向けておく。この曲線がないと、体が原点に沈む。</summary>
        /// <param name="clip">曲線を足すクリップ。</param>
        static void Stand(AnimationClip clip)
        {
            Hold(clip, "RootT.x", 0f);
            Hold(clip, "RootT.y", 1f);
            Hold(clip, "RootT.z", 0f);
            Hold(clip, "RootQ.x", 0f);
            Hold(clip, "RootQ.y", 0f);
            Hold(clip, "RootQ.z", 0f);
            Hold(clip, "RootQ.w", 1f);
        }

        static void StraightenLeg(AnimationClip clip, string side)
        {
            Hold(clip, $"{side} Upper Leg Front-Back", 0.6f);
            Hold(clip, $"{side} Lower Leg Stretch", 1f);
        }

        static void LowerLeftArm(AnimationClip clip)
        {
            Hold(clip, "Left Arm Down-Up", -0.6f);
            Hold(clip, "Left Arm Front-Back", 0.3f);
            Hold(clip, "Left Forearm Stretch", 0.9f);
        }

        static void MoveRightHandBetweenChestAndMouth(AnimationClip clip)
        {
            Move(clip, "Right Arm Down-Up", -0.55f, -0.6f);
            Move(clip, "Right Arm Front-Back", 0f, -0.2f);
            Move(clip, "Right Arm Twist In-Out", 0f, 0.2f);
            Move(clip, "Right Forearm Stretch", -0.2f, -0.6f);
        }

        static void LeanHeadTowardHand(AnimationClip clip)
        {
            Move(clip, "Neck Nod Down-Up", 0f, -0.1f);
            Move(clip, "Head Nod Down-Up", 0f, -0.25f);
        }

        static void Loop(AnimationClip clip)
        {
            var settings = AnimationUtility.GetAnimationClipSettings(clip);
            settings.loopTime = true;
            AnimationUtility.SetAnimationClipSettings(clip, settings);
        }

        static void Hold(AnimationClip clip, string muscle, float value)
        {
            SetCurve(clip, muscle, AnimationCurve.Constant(0f, Length, value));
        }

        /// <summary>筋肉を、下ろした値から上げた値へ動かし、少し止めて、下ろした値に戻す曲線を足す。</summary>
        /// <param name="clip">曲線を足すクリップ。</param>
        /// <param name="muscle">筋肉の名前。</param>
        /// <param name="lowered">手が胸の前にあるときの値。</param>
        /// <param name="raised">手が口の前にあるときの値。</param>
        static void Move(AnimationClip clip, string muscle, float lowered, float raised)
        {
            SetCurve(clip, muscle, new AnimationCurve(
                new Keyframe(0f, lowered, 0f, 0f),
                new Keyframe(RaisedAt, raised, 0f, 0f),
                new Keyframe(LoweringAt, raised, 0f, 0f),
                new Keyframe(LoweredAt, lowered, 0f, 0f),
                new Keyframe(Length, lowered, 0f, 0f)));
        }

        static void SetCurve(AnimationClip clip, string muscle, AnimationCurve curve)
        {
            AnimationUtility.SetEditorCurve(clip, EditorCurveBinding.FloatCurve("", typeof(Animator), muscle), curve);
        }
    }
}