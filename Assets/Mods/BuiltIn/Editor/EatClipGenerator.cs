using UnityEditor;
using UnityEngine;

namespace Hmcs.Mods.BuiltIn.Editor
{
    /// <summary>仮の、食べるしぐさのクリップを作る。立ったまま、右手を、胸の前と口の前の間で行き来させる。</summary>
    /// <remarks>本物のクリップに差し替えるまでの、仮のものである。値を直したら、メニューから作り直す。</remarks>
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
            var clip = StandingClip.Create(ClipPath, Length);
            LowerLeftArm(clip);
            MoveRightHandBetweenChestAndMouth(clip);
            LeanHeadTowardHand(clip);
            clip.Save();
            Debug.Log($"{LogPrefix} 仮の食べるクリップを作った: {ClipPath}");
        }

        static void LowerLeftArm(StandingClip clip)
        {
            clip.Hold("Left Arm Down-Up", -0.6f);
            clip.Hold("Left Arm Front-Back", 0.3f);
            clip.Hold("Left Forearm Stretch", 0.9f);
        }

        static void MoveRightHandBetweenChestAndMouth(StandingClip clip)
        {
            Move(clip, "Right Arm Down-Up", -0.55f, -0.6f);
            Move(clip, "Right Arm Front-Back", 0f, -0.2f);
            Move(clip, "Right Arm Twist In-Out", 0f, 0.2f);
            Move(clip, "Right Forearm Stretch", -0.2f, -0.6f);
        }

        static void LeanHeadTowardHand(StandingClip clip)
        {
            Move(clip, "Neck Nod Down-Up", 0f, -0.1f);
            Move(clip, "Head Nod Down-Up", 0f, -0.25f);
        }

        static void Move(StandingClip clip, string muscle, float lowered, float raised)
        {
            clip.Swing(muscle, lowered, raised, RaisedAt, LoweringAt, LoweredAt);
        }
    }
}
