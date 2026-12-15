using System.Collections.Generic;
using System.Linq;

namespace Claw.EditorTools
{
    /// <summary>
    /// 귀신 연출 시안. 보는 눈(V)으로 보이는 모습(ghost)과 마지막 얼굴(face)을 한 쌍으로 둔다.
    /// 씬 빌더는 Selected 시안을 쓴다.
    /// </summary>
    public static class GhostWomanVariants
    {
        public const string Selected = "F";

        public class Variant
        {
            public string id, title, idea;
            /// <summary>마지막 얼굴 전체를 추가로 굴리는 각도(180이면 거꾸로 매달려 내려온다).</summary>
            public float faceRoll;
            public GhostWomanBuilder.Pose ghost, face;
        }

        static Dictionary<string, float> E(params (string k, float v)[] kv) => kv.ToDictionary(x => x.k, x => x.v);

        public static readonly Variant[] All =
        {
            new Variant
            {
                id = "A", title = "지켜보는 여자", idea = "아무것도 안 하고 서서 본다. 얼굴은 머리카락에 가려지고 마지막엔 무표정으로 바로 앞에서 응시",
                ghost = new GhostWomanBuilder.Pose { armDown = 84f, armForward = 2f, headBow = 8f, headRoll = 2f, eyes = 3 },
                face = new GhostWomanBuilder.Pose { armDown = 84f, armForward = 4f, headBow = -3f, headRoll = 0f, eyes = 3,
                    expression = E(("Eyelash_Upper_Up_L", 1f), ("Eyelash_Upper_Up_R", 1f)) },
            },
            new Variant
            {
                id = "B", title = "웃는 여자", idea = "입은 활짝 웃는데 눈은 겁에 질린 채 운다(표정 불일치)",
                ghost = new GhostWomanBuilder.Pose { armDown = 78f, armForward = 6f, headBow = 6f, headRoll = 24f, eyes = 3,
                    expression = E(("Mouth_Smile_L", 1.3f), ("Mouth_Smile_R", 1.3f), ("Brow_Raise_Inner_L", 0.9f), ("Brow_Raise_Inner_R", 0.9f)) },
                face = new GhostWomanBuilder.Pose { armDown = 78f, armForward = 12f, headBow = -2f, headRoll = 16f, eyes = 3, tears = true,
                    expression = E(("Mouth_Smile_L", 1.8f), ("Mouth_Smile_R", 1.8f), ("Mouth_Stretch_L", 0.5f), ("Mouth_Stretch_R", 0.5f),
                        ("Brow_Raise_Inner_L", 1f), ("Brow_Raise_Inner_R", 1f), ("Cheek_Raise_L", 0.6f), ("Cheek_Raise_R", 0.6f)) },
            },
            new Variant
            {
                id = "C", title = "목이 긴 여자", idea = "거의 사람인데 키와 목이 미묘하게 길다(어긋난 비율). 눈은 새까맣다",
                ghost = new GhostWomanBuilder.Pose { armDown = 82f, armForward = 4f, headBow = 34f, headRoll = 8f, eyes = 3, height = 1.96f, neckStretch = 0.16f },
                face = new GhostWomanBuilder.Pose { armDown = 82f, armForward = 10f, headBow = 6f, headRoll = 30f, eyes = 3, neckStretch = 0.16f, jawDrop = 10f },
            },
            new Variant
            {
                id = "D", title = "목 꺾인 여자", idea = "고개가 옆으로 완전히 꺾여 있고, 마지막엔 천장에서 거꾸로 매달려 얼굴이 내려온다", faceRoll = 180f,
                ghost = new GhostWomanBuilder.Pose { armDown = 80f, armForward = 6f, headBow = 18f, headRoll = 78f, eyes = 3, neckStretch = 0.04f },
                face = new GhostWomanBuilder.Pose { armDown = 80f, armForward = 4f, headBow = -6f, headRoll = 0f, eyes = 3, neckStretch = 0.03f, jawDrop = 18f, tears = true },
            },
            new Variant
            {
                id = "E", title = "비명 지르는 여자(현재)", idea = "고개 숙인 소복 여자, 마지막엔 턱이 빠지게 벌린 입과 피눈물",
                ghost = new GhostWomanBuilder.Pose { armDown = 76f, armForward = 8f, headBow = 26f, headRoll = 11f, headYaw = -6f, eyes = 3,
                    expression = E(("Mouth_Frown_L", 0.4f), ("Mouth_Frown_R", 0.4f)) },
                face = new GhostWomanBuilder.Pose { armDown = 76f, armForward = 14f, headBow = 2f, headRoll = 9f, eyes = 3, jawDrop = 24f, tears = true,
                    expression = E(("Mouth_Drop_Lower", 0.5f), ("Brow_Raise_Outer_L", 0.5f), ("Brow_Raise_Outer_R", 0.5f),
                        ("Mouth_Stretch_L", 0.45f), ("Mouth_Stretch_R", 0.45f), ("Brow_Raise_Inner_L", 0.6f), ("Brow_Raise_Inner_R", 0.6f)) },
            },
            new Variant
            {
                id = "F", title = "거꾸로 비명 지르는 여자(D+E)", idea = "보는 눈으론 목 꺾인 채 서 있고, 마지막엔 천장에서 거꾸로 매달려 내려와 턱 빠진 입으로 비명", faceRoll = 180f,
                ghost = new GhostWomanBuilder.Pose { armDown = 80f, armForward = 6f, headBow = 18f, headRoll = 78f, eyes = 3, neckStretch = 0.04f },
                face = new GhostWomanBuilder.Pose { armDown = 76f, armForward = 14f, headBow = 2f, headRoll = 9f, eyes = 3, jawDrop = 24f, tears = true, neckStretch = 0.03f,
                    expression = E(("Mouth_Drop_Lower", 0.5f), ("Brow_Raise_Outer_L", 0.5f), ("Brow_Raise_Outer_R", 0.5f),
                        ("Mouth_Stretch_L", 0.45f), ("Mouth_Stretch_R", 0.45f), ("Brow_Raise_Inner_L", 0.6f), ("Brow_Raise_Inner_R", 0.6f)) },
            },
        };

        public static Variant Get(string id) => All.First(v => v.id == id);
    }
}
