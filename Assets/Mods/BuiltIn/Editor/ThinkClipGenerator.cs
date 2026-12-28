using UnityEditor;
using UnityEngine;

namespace Hmcs.Mods.BuiltIn.Editor
{
    /// <summary>仮の、考えごとをするしぐさのクリップを作る。立ったまま、右手をあごに添えて、頭をゆっくり動かす。</summary>
    /// <remarks>本物のクリップに差し替えるまでの、仮のものである。値を直したら、メニューから作り直す。</remarks>
    internal static class ThinkClipGenerator
    {
        const string LogPrefix = "[Mods]";
        const string MenuPath = "Homunculus/仮の考えごとのクリップを作る";
        const string ClipPath = "Assets/Mods/BuiltIn/think.anim";

        const float LookedUpAt = 3f;
        const float LoweringAt = 4f;
        const float LoweredAt = 7f;
        const float Length = 8f;
        const int JointsPerFinger = 3;

        static readonly string[] Fingers = { "Index", "Middle", "Ring", "Little" };

        [MenuItem(MenuPath)]
        static void Generate()
        {
            var clip = StandingClip.Create(ClipPath, Length);
            PutRightHandToChin(clip);
            CrossLeftArmOverBody(clip);
            SwayHead(clip);
            clip.Save();
            Debug.Log($"{LogPrefix} 仮の考えごとのクリップを作った: {ClipPath}");
        }

        static void PutRightHandToChin(StandingClip clip)
        {
            clip.Hold("Right Arm Down-Up", -0.6f);
            clip.Hold("Right Arm Front-Back", 0.05f);
            clip.Hold("Right Arm Twist In-Out", 0.05f);
            clip.Hold("Right Forearm Stretch", -0.7f);
            BendFingers(clip, "RightHand", -0.8f);
        }

        static void CrossLeftArmOverBody(StandingClip clip)
        {
            clip.Hold("Left Arm Down-Up", -0.6f);
            clip.Hold("Left Arm Front-Back", 0f);
            clip.Hold("Left Arm Twist In-Out", -0.4f);
            clip.Hold("Left Forearm Stretch", -0.15f);
            BendFingers(clip, "LeftHand", -0.2f);
        }

        static void SwayHead(StandingClip clip)
        {
            Move(clip, "Head Tilt Left-Right", 0.25f, 0.1f);
            Move(clip, "Head Nod Down-Up", -0.1f, 0.15f);
            Move(clip, "Head Turn Left-Right", 0f, 0.2f);
        }

        /// <summary>親指のほかの 4 本の指を曲げる。</summary>
        /// <remarks>指の曲線だけは、筋肉の名前（<c>Right Index 1 Stretched</c>）ではなく、クリップの中での名前で書く。違う名前の曲線は、知らせなしに無視される。</remarks>
        /// <param name="clip">曲線を足すクリップ。</param>
        /// <param name="hand">クリップの中での、手の名前。</param>
        /// <param name="stretch">指の伸び。小さいほど曲がる。</param>
        static void BendFingers(StandingClip clip, string hand, float stretch)
        {
            foreach (var finger in Fingers)
            {
                for (var joint = 1; joint <= JointsPerFinger; joint++) clip.Hold($"{hand}.{finger}.{joint} Stretched", stretch);
            }
        }

        static void Move(StandingClip clip, string muscle, float lowered, float raised)
        {
            clip.Swing(muscle, lowered, raised, LookedUpAt, LoweringAt, LoweredAt);
        }
    }
}
