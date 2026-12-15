using System;
using UnityEngine;

namespace Claw
{
    public enum PrizeShape { Bear, Bunny, Penguin, Cushion, Ball }

    [System.Flags]
    public enum ShopFingerGeometry { Original = 0, InwardHook = 1, LongerLinks = 2 }

    /// <summary>인형 1종의 물리값. 외형(Visual)과 물리(Colliders)는 따로 만든다.</summary>
    [Serializable]
    public class PrizeDefinition
    {
        public string displayName = "인형";
        public PrizeShape shape = PrizeShape.Bear;
        [Tooltip("기준 크기(m). 모양별 비율에 곱해진다")]
        [Min(0.03f)] public float size = 0.1f;
        [Min(0.01f)] public float mass = 0.25f;
        [Tooltip("무게중심 오프셋(크기 배수). 예: (0,0.5,0)이면 머리가 무겁다")]
        public Vector3 centerOfMassOffset = Vector3.zero;
        [Range(0f, 1.5f)] public float staticFriction = 0.6f;
        [Range(0f, 1.5f)] public float dynamicFriction = 0.5f;
        [Range(0f, 1f)] public float bounciness = 0f;
        [Min(0f)] public float linearDamping = 0.05f;
        [Min(0f)] public float angularDamping = 0.2f;
        public Color color = Color.white;
        [Tooltip("씬에 놓을 개수")]
        [Min(0)] public int count = 3;
    }

    /// <summary>
    /// 튜닝 값을 한곳에 모은 에셋. Play 중에 인스펙터에서 바꾸면 바로 반영된다.
    /// 위치: Assets/_Claw/Settings/ClawTuning.asset
    /// </summary>
    [CreateAssetMenu(menuName = "Claw/Claw Tuning", fileName = "ClawTuning")]
    public class ClawTuning : ScriptableObject
    {
        [Header("한 판")]
        [Tooltip("1회 조작 제한 시간(초). 끝나면 자동 하강")]
        [Min(0.1f)] public float roundTime = 30f;
        [Tooltip("세션당 플레이 횟수")]
        [Min(1)] public int playsPerSession = 10;

        [Header("갠트리(수평 이동)")]
        [Min(0.01f)] public float gantryMaxSpeed = 0.32f;
        [Tooltip("가속(m/s²). 낮으면 묵직하게 출발")]
        [Min(0.01f)] public float gantryAcceleration = 1.0f;
        [Tooltip("감속(m/s²). 높을수록 급정지 → 흔들림이 커진다")]
        [Min(0.01f)] public float gantryDeceleration = 2.5f;
        [Tooltip("출구·시작 위치로 자동 이동 속도 배수")]
        [Min(0.1f)] public float autoMoveSpeedMultiplier = 1.0f;
        [Tooltip("출구로 갈 때 대각선이 아니라 ㄴ자(옆 → 앞)로 가고, 꺾는 곳과 출구에서 브레이크 없이 '탁' 멈춘다")]
        public bool exitLShape = true;
        [Tooltip("'탁' 멈춘 뒤 다음 축으로 가기 전 멈춰 있는 시간(초)")]
        [Min(0f)] public float cornerPause = 0.18f;

        [Header("줄·하강·상승")]
        [Tooltip("다 감았을 때 줄 길이(m)")]
        [Min(0.02f)] public float restRopeLength = 0.12f;
        [Tooltip("최대로 풀었을 때 줄 길이(m)")]
        [Min(0.05f)] public float maxRopeLength = 0.78f;
        [Min(0.01f)] public float dropSpeed = 0.4f;
        [Min(0.01f)] public float riseSpeed = 0.3f;
        [Tooltip("하강 중 줄이 이만큼(m) 처지면 닿은 것으로 본다")]
        [Min(0.001f)] public float slackThreshold = 0.025f;
        [Tooltip("하강 시작 후 이 시간(초) 동안은 닿음 판정을 하지 않는다")]
        [Min(0f)] public float minDescendTime = 0.15f;

        [Header("집게 몸체·흔들림")]
        [Min(0.05f)] public float clawMass = 0.6f;
        [Tooltip("공기 저항. 낮을수록 오래 흔들린다")]
        [Min(0f)] public float clawLinearDamping = 0.08f;
        [Min(0f)] public float clawAngularDamping = 1.5f;

        [Header("손가락")]
        [Min(0.005f)] public float fingerMass = 0.2f;
        [Tooltip("벌린 각도(도, 음수)")]
        public float fingerOpenAngle = -32f;
        [Tooltip("Shop 출구에서 놓을 때만 쓰는 벌림 한계(도)")]
        public float shopReleaseOpenAngle = -62f;
        [Tooltip("최대로 오므린 각도(도)")]
        public float fingerClosedAngle = 24f;
        [Tooltip("Shop 일반 크레인 손가락 형태")]
        public ShopFingerGeometry shopFingerGeometry;
        [Tooltip("Shop 미니 크레인 손가락 형태")]
        public ShopFingerGeometry shopMiniFingerGeometry;
        [Tooltip("Shop 전용. 줄 처짐으로 멈추면 짧게 감아 집게의 무게를 받친 뒤 닫는다.")]
        public bool shopTakeUpSlackBeforeGrip;
        [Tooltip("힘 1.0일 때 손가락 모터 토크(N·m)")]
        [Min(0f)] public float maxFingerTorque = 0.3f;
        [Tooltip("닫는/여는 속도(도/초)")]
        [Min(1f)] public float fingerSpeed = 160f;
        [Tooltip("벌릴 때 토크(N·m)")]
        [Min(0f)] public float openTorque = 0.6f;
        [Tooltip("Shop 미니의 놓기 전용 벌림 토크(N·m). 0이면 기본 벌림 토크를 사용한다.")]
        [Min(0f)] public float shopReleaseOpenTorque;
        [Tooltip("닫는 데 쓰는 시간(초) = 잡기 단계 길이")]
        [Min(0.05f)] public float closeDuration = 0.8f;
        [Tooltip("출구 위에서 벌리고 기다리는 시간(초)")]
        [Min(0.05f)] public float releaseDuration = 1.0f;

        [Header("집게 힘 곡선")]
        public GripCurve grip = new GripCurve();

        [Header("물리")]
        [Tooltip("고정 물리 프레임(초)")]
        [Range(0.005f, 0.02f)] public float fixedTimestep = 0.01f;
        [Range(4, 30)] public int solverIterations = 14;
        [Range(1, 20)] public int solverVelocityIterations = 6;

        [Header("인형 5종")]
        public PrizeDefinition[] prizes = DefaultPrizes();

        /// <summary>인스펙터에서 값이 바뀌면 알린다(Play 중 인형 물리 재적용용).</summary>
        public event Action Changed;

        void OnValidate()
        {
            if (maxRopeLength < restRopeLength + 0.05f) maxRopeLength = restRopeLength + 0.05f;
            Changed?.Invoke();
        }

        public static PrizeDefinition[] DefaultPrizes() => new[]
        {
            new PrizeDefinition
            {
                displayName = "머리 큰 곰", shape = PrizeShape.Bear, size = 0.1f, mass = 0.28f,
                centerOfMassOffset = new Vector3(0f, 0.6f, 0f), staticFriction = 0.7f, dynamicFriction = 0.6f,
                color = new Color(0.78f, 0.55f, 0.36f), count = 3,
            },
            new PrizeDefinition
            {
                displayName = "다리 긴 토끼", shape = PrizeShape.Bunny, size = 0.09f, mass = 0.18f,
                centerOfMassOffset = new Vector3(0f, -0.3f, 0f), staticFriction = 0.75f, dynamicFriction = 0.65f,
                color = new Color(0.98f, 0.8f, 0.88f), count = 3,
            },
            new PrizeDefinition
            {
                displayName = "미끌 펭귄(플라스틱)", shape = PrizeShape.Penguin, size = 0.1f, mass = 0.22f,
                centerOfMassOffset = new Vector3(0f, -0.2f, 0f), staticFriction = 0.25f, dynamicFriction = 0.18f,
                color = new Color(0.25f, 0.42f, 0.75f), count = 3,
            },
            new PrizeDefinition
            {
                displayName = "납작 쿠션(천)", shape = PrizeShape.Cushion, size = 0.1f, mass = 0.15f,
                centerOfMassOffset = Vector3.zero, staticFriction = 0.95f, dynamicFriction = 0.85f,
                color = new Color(0.55f, 0.85f, 0.6f), count = 2,
            },
            new PrizeDefinition
            {
                displayName = "고무공 병아리", shape = PrizeShape.Ball, size = 0.085f, mass = 0.3f,
                centerOfMassOffset = Vector3.zero, staticFriction = 0.9f, dynamicFriction = 0.8f, bounciness = 0.45f,
                color = new Color(1f, 0.85f, 0.25f), count = 3,
            },
        };
    }
}
