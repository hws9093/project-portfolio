using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace Claw
{
    public enum ProloguePhase
    {
        /// <summary>검은 화면 → "새벽 3시 12분"</summary>
        Intro,
        /// <summary>지폐교환기 정산(평범한 점검, 불안 쌓기)</summary>
        Checkout,
        /// <summary>소리 나는 안쪽 기계로 가 보기</summary>
        Investigate,
        /// <summary>인형이 혼자 움직임 → 보는 눈 처음 켜기</summary>
        Reveal,
        /// <summary>코인을 넣고 귀신 들린 인형 뽑기</summary>
        Exorcism,
        /// <summary>봉인 직후</summary>
        Sealed,
        /// <summary>매장을 나서는 중</summary>
        Leaving,
        /// <summary>마지막 장면(점프 스케어 1회)</summary>
        FinalScare,
        /// <summary>실패: 귀신이 덮침 → 다시 시도</summary>
        Pounce,
        End,
    }

    /// <summary>
    /// 시제품 1 "프롤로그 새벽 한 판"의 흐름. 경영 없이 새벽 한 판만 진행한다.
    /// 점검 → 이상한 소리 → 인형이 움직임 → 보는 눈 → 집게로 퇴마 → 봉인(마지막 장면) 또는 덮침(재시도).
    /// 공포 원칙: 소리·조명·적막으로 쌓고, 점프 스케어는 맨 마지막 한 번만.
    /// </summary>
    [DefaultExecutionOrder(200)] // CameraRig 다음에 카메라 흔들림을 얹는다
    public class PrologueDirector : MonoBehaviour
    {
        public const float FinalFaceDistance = 0.47f;
        public const float FinalFaceFlashlightIntensity = 0.05f;
        public static readonly Vector3 GhostBesideMachine = new Vector3(0.78f, 0f, -0.35f);

        public Vector3 RevealStandPosition => haunted.transform.TransformPoint(new Vector3(-0.20f, 0f, -2.65f));
        public Vector3 RevealFocus => haunted.transform.TransformPoint(new Vector3(0.39f, 1.04f, -0.15f));

        [Header("연결(빌더가 채움)")]
        public GameSession session;
        public PlayerController player;
        public CameraRig rig;
        public InputHub input;
        public SpiritSight sight;
        public PrologueHud hud;
        public ClawMachine haunted;
        [Tooltip("집게 조작 중 고개를 묶어 둘 곳(유리 안)")]
        public Transform hauntedView;
        public PossessedPrize possessed;
        public GhostFigure ghost;
        [Tooltip("마지막 장면에 눈앞에 나타나는 얼굴(평소 꺼짐)")]
        public GameObject finalFace;
        [Tooltip("finalFace 로컬 좌표의 머리 위치")]
        public Vector3 finalFaceHead = new Vector3(0, 1.6f, 0);
        [Tooltip("마지막 얼굴 전체를 추가로 굴리는 각도(180이면 거꾸로)")]
        public float finalFaceRoll;
        public ShopMusic music;
        public Light flashlight;
        public Renderer flashlightBeam;
        public Volume finalScarePulse;
        public Transform changer;
        public TextMesh changerDisplay;
        [Tooltip("다른 기계들(뒤에서 혼자 켜지는 연출)")]
        public ClawMachine[] otherMachines;
        [Tooltip("덮칠 때·마지막 장면에 꺼지는 조명")]
        public Light[] sceneLights;
        [Tooltip("덮칠 때·마지막 장면에 꺼지는 발광 물체(LED 바, 간판)")]
        public Renderer[] glowRenderers;
        public AudioSource sfx2D;
        [Tooltip("플레이어 뒤에서 나는 소리(위치를 옮겨 가며 쓴다)")]
        public AudioSource behind;
        [Tooltip("이 z보다 입구 쪽으로 오면 나가는 중으로 본다")]
        public float exitZ = -4.7f;
        [Tooltip("입구 중심에서 마지막 장면이 발동하는 좌우 거리")]
        public float exitHalfWidth = 0.75f;

        [Header("규칙")]
        [Tooltip("정산함에서 챙기는 코인 수(코인 1개 = 2판)")]
        public int coinsGiven = 2;
        [Tooltip("연출 대기 시간 배속(테스트용)")]
        public float cinematicSpeed = 1f;

        static int s_checkpoint;
        static int s_restarts;
        /// <summary>실패해서 다시 시작한 횟수(장면을 다시 불러와도 유지).</summary>
        public static int Restarts => s_restarts;
        public event Action PrologueCompleted;
        /// <summary>다음에 장면을 불러올 때 퇴마 단계부터 시작하는지.</summary>
        public static bool StartsAtCheckpoint => s_checkpoint > 0;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        public static void ResetProgress()
        {
            s_checkpoint = 0;
            s_restarts = 0;
        }

        public ProloguePhase Phase { get; private set; } = ProloguePhase.Intro;
        public bool IsSealed => possessed != null && possessed.IsSealed;
        public int TotalTries => coinsGiven * (session != null ? session.playsPerCoin : 2);
        public int TriesLeft => session == null ? 0 : session.CreditsOf(haunted) + session.Coins * session.playsPerCoin;
        public float Threat
        {
            get
            {
                float used = TotalTries > 0 ? 1f - TriesLeft / (float)TotalTries : 0f;
                return Mathf.Max(sight != null ? sight.Awareness : 0f, used * 0.85f);
            }
        }
        public event Action<ProloguePhase> PhaseChanged;

        bool _settling, _revealStarted, _firstRevealFramed, _ghostRevealed, _firstDodgeSaid, _firstPullSaid, _musicCut;
        float _sightHeld, _outOfTries, _shakeUntil, _shakeStrength, _flickerUntil;
        float _musicPitchTarget = 1f;
        readonly List<Prize> _prizes = new();
        readonly List<Transform> _machineVisuals = new();
        readonly List<Vector3> _machineVisualBase = new();
        Coroutine _main;
        bool _shookThisRound;
        float _shakeAt = 6f;
        float _flashBase = 3f;
        Quaternion _flashAim;
        bool _flashAimReady;
        float _finalFaceShownAt, _finalScreamAt;

        WaitForSeconds Wait(float s) => new WaitForSeconds(s / Mathf.Max(0.01f, cinematicSpeed));

        void Awake()
        {
            if (session != null) session.enabled = false; // 퇴마 단계 전에는 기계를 못 한다
        }

        void Start()
        {
            if (flashlight != null) _flashBase = flashlight.intensity;
            if (haunted != null)
            {
                _prizes.AddRange(haunted.GetComponentsInChildren<Prize>());
                foreach (var t in haunted.GetComponentsInChildren<Transform>())
                {
                    if (t.name != "Visual" || t.GetComponentInParent<Prize>() != null) continue;
                    if (t.GetComponentInParent<Rigidbody>() != null) continue;
                    _machineVisuals.Add(t);
                    _machineVisualBase.Add(t.localPosition);
                }
                haunted.PrizeWon += OnPrizeWon;
            }
            if (sight != null) sight.Full += OnAwarenessFull;
            if (possessed != null)
            {
                possessed.Dodged += OnDodged;
                possessed.PulledDown += OnPulled;
            }
            if (ghost != null) ghost.gameObject.SetActive(false);
            if (finalFace != null) finalFace.SetActive(false);
            hud.SetGauge(false, 0f, false);
            _main = StartCoroutine(s_checkpoint > 0 ? BeginAtCheckpoint() : Intro());
        }

        void SetPhase(ProloguePhase p)
        {
            if (Phase == p) return;
            Phase = p;
            PhaseChanged?.Invoke(p);
        }

        // ───────── 1. 시작 ─────────

        IEnumerator Intro()
        {
            SetPhase(ProloguePhase.Intro);
            hud.FadeTo(1f, 0f);
            if (sight != null) sight.Usable = false;
            yield return Wait(1f);
            hud.SetTitle("새벽 3시 12분");
            yield return Wait(2.6f);
            hud.SetTitle("");
            hud.FadeTo(0f, 3f);
            yield return Wait(1.5f);
            hud.Say("개업 하루 전. 마지막 점검만 하고 들어가자.", 4f);
            yield return Wait(3.5f);
            SetPhase(ProloguePhase.Checkout);
            hud.SetObjective("입구 왼쪽 지폐교환기 정산하기");
        }

        bool NearChanger()
        {
            if (changer == null || player == null) return false;
            var front = changer.TransformPoint(new Vector3(0, 0, -0.6f));
            var body = player.transform.position;
            if (Flat(body - front).magnitude > 1.2f) return false;
            return Vector3.Angle(Flat(player.transform.forward), Flat(changer.position - body)) < 70f;
        }

        IEnumerator Settle()
        {
            _settling = true;
            hud.SetHint("");
            hud.Say("정산함을 열고 동전을 센다…", 3f);
            if (changer != null) AudioSource.PlayClipAtPoint(HorrorAudio.CoinCount(), changer.position + Vector3.up, 0.7f);
            float t = 0f;
            bool ghostStarted = false;
            while (t < 2.6f)
            {
                t += Time.deltaTime * cinematicSpeed;
                if (changerDisplay != null) changerDisplay.text = (Mathf.RoundToInt(Mathf.Lerp(0, 43, t / 2.6f)) * 1000).ToString("N0");
                if (!ghostStarted && t > 1.2f)
                {
                    ghostStarted = true;
                    StartCoroutine(GhostPlaysMachine());
                }
                yield return null;
            }
            if (changerDisplay != null) changerDisplay.text = "43,000";
            hud.Say("4만 3천 원. 테스트로 넣은 거 맞고.", 3f);
            _musicPitchTarget = 0.86f;
            yield return Wait(3.2f);
            hud.Say("…방금 안쪽에서 집게 소리가 났나?", 3.5f);
            yield return Wait(2f);
            hud.Say("(정산함에 있던 코인 " + coinsGiven + "개를 주머니에 넣었다.)", 3f);
            _musicPitchTarget = 0.72f;
            SetPhase(ProloguePhase.Investigate);
            hud.SetObjective("안쪽 기계 확인하기");
        }

        /// <summary>아무도 없는데 안쪽 기계가 혼자 한 판을 한다(집게 모터가 돈다).</summary>
        IEnumerator GhostPlaysMachine()
        {
            if (haunted == null || !haunted.StartRound()) yield break;
            var targets = new[] { new Vector2(-0.25f, 0.2f), new Vector2(0.22f, -0.2f), new Vector2(-0.2f, -0.15f), new Vector2(0.25f, -0.22f) };
            foreach (var target in targets)
            {
                float end = Time.time + 2.2f;
                while (Time.time < end && haunted.State == ClawState.Moving)
                {
                    var d = target - haunted.GantryLocalXZ;
                    if (d.magnitude < 0.03f) break;
                    haunted.SetMoveInput(Vector2.ClampMagnitude(d * 6f, 0.8f));
                    yield return null;
                }
                haunted.SetMoveInput(Vector2.zero);
                yield return Wait(UnityEngine.Random.Range(0.4f, 1.1f));
            }
            haunted.RequestDrop();
        }

        // ───────── 2. 안쪽 기계 ─────────

        IEnumerator DollMoves()
        {
            _revealStarted = true;
            CutMusic(true); // 매장 음악이 뚝 끊긴다
            // 혼자 움직이던 집게가 들어간 뒤 인형의 움직임을 보여 준다.
            yield return new WaitUntil(() => haunted.State == ClawState.Idle);
            yield return Wait(1.4f);
            if (possessed != null && haunted != null)
            {
                // 유리 쪽(플레이어 쪽)으로 한 번 뛴다
                possessed.Hop(-haunted.transform.forward);
            }
            yield return Wait(1.2f);
            hud.Say("…방금, 인형이 움직였어.", 3f);
            yield return Wait(2.6f);
            if (possessed != null) possessed.Hop(haunted.transform.right * (UnityEngine.Random.value < 0.5f ? 1f : -1f));
            yield return Wait(1f);
            SetPhase(ProloguePhase.Reveal);
            if (sight != null) sight.Usable = true;
            PlaceGhostBesideMachine();
            hud.Say("어릴 때부터 보이던 그것. 눈을 뜨면 보인다.", 5f);
            hud.SetHint("V 꾹 누르기 : 보는 눈");
            hud.SetObjective("보는 눈으로 기계 안 확인하기");
        }

        void PlaceGhostBesideMachine()
        {
            if (ghost == null || haunted == null) return;
            ghost.gameObject.SetActive(true);
            ghost.Place(haunted.transform.TransformPoint(GhostBesideMachine));
        }

        void FrameFirstReveal()
        {
            _firstRevealFramed = true;
            if (ghost == null || haunted == null || player == null || rig == null || rig.eye == null) return;

            var eyePosition = player.transform.position + Vector3.up * CameraRig.EyeHeight;
            var ghostCenter = ghost.transform.position + Vector3.up * 1.15f;
            float distance = Vector3.Distance(eyePosition, ghostCenter);
            var playerLocal = haunted.transform.InverseTransformPoint(player.transform.position);
            bool clearView = distance >= 2f && distance <= 3f &&
                             Mathf.Abs(playerLocal.x) <= 1.1f && playerLocal.z <= -1.85f &&
                             !Physics.Linecast(eyePosition, ghostCenter, ClawPhysicsLayers.WorldQueryMask, QueryTriggerInteraction.Ignore);
            // 너무 가까이 붙었거나 옆 기계가 시야를 가리면 중앙 통로에서 처음 보여 준다.
            if (!clearView) player.Teleport(RevealStandPosition, player.transform.rotation);
            PlaceGhostBesideMachine();
            rig.AimAt(RevealFocus);
        }

        IEnumerator RevealGhost()
        {
            _ghostRevealed = true;
            hud.SetHint("");
            hud.Say("보인다. 저 인형 안에 있어.", 3.5f);
            yield return Wait(3.6f);
            hud.Say("…옆에 서 있는 것도. 저것도 나를 보고 있어. 오래 보면 안 돼.", 4.5f);
            yield return Wait(4.5f);
            BeginExorcism();
            if (Phase == ProloguePhase.Exorcism)
                hud.Say($"코인 {coinsGiven}개, 기회는 {TotalTries}번. 저 인형을 뽑아서 봉인해야 해.", 4.5f);
        }

        void BeginExorcism()
        {
            if (sight != null) sight.Usable = true;
            if (session != null && !session.enabled)
            {
                session.enabled = true;
                session.GiveCoins(coinsGiven);
            }
            CutMusic(true);
            SetPhase(ProloguePhase.Exorcism);
            hud.SetObjective("E 코인 넣기 · 귀신 들린 인형을 출구로 떨어뜨려 봉인");
            if (possessed.Prize.Won)
            {
                OnPrizeWon(possessed.Prize);
                return;
            }
            StartCoroutine(BehindLoop());
        }

        /// <summary>실패 뒤 다시 시작: 기계 앞에서 바로 퇴마부터.</summary>
        IEnumerator BeginAtCheckpoint()
        {
            hud.FadeTo(1f, 0f);
            if (player != null && haunted != null)
            {
                var stand = haunted.standPoint.position - haunted.transform.forward * 1.1f;
                player.Teleport(stand, Quaternion.LookRotation(Flat(haunted.transform.position - stand)));
            }
            PlaceGhostBesideMachine();
            BeginExorcism();
            hud.SetTitle("새벽 3시 47분");
            yield return Wait(2f);
            hud.SetTitle("");
            hud.FadeTo(0f, 2.5f);
            yield return Wait(1f);
            hud.Say("머리가 깨질 것 같아… 그래도 이번엔 끝내야 해.", 4f);
        }

        /// <summary>테스트·디버그: 바로 퇴마 단계로 건너뛴다.</summary>
        public void SkipToExorcism()
        {
            if (_main != null) StopCoroutine(_main);
            StopAllCoroutines();
            hud.SetTitle("");
            hud.FadeTo(0f, 0f);
            _revealStarted = _ghostRevealed = true;
            PlaceGhostBesideMachine();
            BeginExorcism();
        }

        // ───────── 매 프레임 ─────────

        void Update()
        {
            if (session != null && !session.enabled && player != null && input != null)
                player.MoveInput = Phase is ProloguePhase.Pounce or ProloguePhase.FinalScare or ProloguePhase.End ? Vector2.zero : input.Move;

            UpdateMusic();
            if (sight != null)
                hud.SetGauge(sight.Usable && Phase is ProloguePhase.Reveal or ProloguePhase.Exorcism, sight.Awareness, sight.Active);

            switch (Phase)
            {
                case ProloguePhase.Checkout:
                    if (!_settling && NearChanger())
                    {
                        hud.SetHint("E  정산하기");
                        if (input != null && input.InteractPressed) StartCoroutine(Settle());
                    }
                    else if (!_settling) hud.SetHint("");
                    break;
                case ProloguePhase.Investigate:
                    if (!_revealStarted && haunted != null && player != null &&
                        Flat(player.transform.position - haunted.standPoint.position).magnitude < 2.4f)
                        StartCoroutine(DollMoves());
                    break;
                case ProloguePhase.Reveal:
                    if (sight != null && sight.Active) _sightHeld += Time.deltaTime;
                    if (!_ghostRevealed && _sightHeld > 0.5f) StartCoroutine(RevealGhost());
                    break;
                case ProloguePhase.Exorcism:
                    UpdateExorcism();
                    break;
                case ProloguePhase.Leaving:
                    if (player != null)
                    {
                        var pos = player.transform.position;
                        if (pos.z < exitZ + 1.8f && !_musicCut) CutMusic(true); // 나가려는 순간 음악이 뚝
                        if (pos.z < exitZ && Mathf.Abs(pos.x) < exitHalfWidth) StartCoroutine(FinalScare());
                    }
                    break;
                case ProloguePhase.End:
                    if (input != null && input.CursorLocked) input.ReleaseCursor();
                    if (Keyboard.current != null && Keyboard.current.rKey.wasPressedThisFrame)
                    {
                        ResetProgress();
                        SceneManager.LoadScene(gameObject.scene.name);
                    }
                    break;
            }
        }

        void UpdateExorcism()
        {
            bool atMachine = session != null && session.Mode == SessionMode.AtMachine;
            bool roundActive = haunted != null && haunted.State != ClawState.Idle;
            // 집게를 조작하는 동안에는 유리 안만 본다(뒤를 돌아볼 수 없다).
            if (rig != null) rig.LookLock = atMachine && roundActive ? hauntedView : null;

            string info = "";
            if (atMachine && haunted.State == ClawState.Moving) info = $"남은 시간 {Mathf.CeilToInt(haunted.TimeLeft)}   ·   ";
            hud.SetInfo(info + $"남은 기회 {TriesLeft}");
            bool showSessionHint = session != null && (atMachine || session.CanInteract);
            hud.SetHint(showSessionHint ? session.Hint : sight != null && !sight.Active && sight.TotalSeconds < 3f ? "V 꾹 누르기 : 보는 눈" : "");

            UpdateGhostPosition(atMachine);

            // 판마다 한 번, 조작 중에 기계가 흔들린다.
            if (haunted.State == ClawState.Idle && _shookThisRound)
            {
                _shookThisRound = false;
                _shakeAt = UnityEngine.Random.Range(4f, 9f);
            }
            bool shakeDue = haunted.State == ClawState.Descending ||
                            (haunted.State == ClawState.Moving && haunted.TimeLeft < haunted.tuning.roundTime - _shakeAt);
            if (atMachine && !_shookThisRound && shakeDue)
            {
                _shookThisRound = true;
                Shake(1.1f, 1f);
            }

            // 기회를 다 쓰면 잠시 뒤 덮친다(마지막 인형이 늦게 떨어질 수도 있으니 기다린다).
            bool spent = TriesLeft == 0 && !session.Inserting && haunted.State == ClawState.Idle && !IsSealed;
            _outOfTries = spent ? _outOfTries + Time.deltaTime : 0f;
            if (_outOfTries > 2.5f) StartPounce();
        }

        void UpdateGhostPosition(bool atMachine)
        {
            if (ghost == null || player == null || haunted == null) return;
            if (!ghost.gameObject.activeSelf) ghost.gameObject.SetActive(true);
            var p = player.transform.position;
            if (!atMachine)
            {
                ghost.SetTarget(haunted.transform.TransformPoint(GhostBesideMachine));
                return;
            }
            var fwd = Flat(haunted.transform.position - p).normalized;
            var right = Vector3.Cross(Vector3.up, fwd);
            float threat = Threat;
            Vector3 pos;
            if (threat < 0.35f) pos = p - fwd * 2.6f + right * 0.6f;       // 멀리 등 뒤
            else if (threat < 0.7f) pos = p - fwd * 1.3f + right * 1.0f;   // 오른쪽 뒤
            else pos = p + right * 0.75f + fwd * 0.2f;                     // 바로 옆(고개를 끝까지 돌리면 보인다)
            ghost.SetTarget(pos);
        }

        // ───────── 뒤에서 나는 기척(집게 조작 중 무방비) ─────────

        IEnumerator BehindLoop()
        {
            var events = new List<int> { 0, 1, 2, 3, 4, 5 };
            int next = 0;
            while (Phase == ProloguePhase.Exorcism)
            {
                yield return Wait(UnityEngine.Random.Range(5f, 9f));
                if (Phase != ProloguePhase.Exorcism) yield break;
                if (session.Mode != SessionMode.AtMachine || haunted.State == ClawState.Idle) continue;
                if (next % events.Count == 0) Shuffle(events);
                int e = events[next++ % events.Count];
                // 위협이 낮으면 숨소리(가장 가까움)는 미룬다.
                if (e == 3 && Threat < 0.45f) e = 0;
                yield return BehindEvent(e);
            }
        }

        static void Shuffle(List<int> list)
        {
            for (int i = list.Count - 1; i > 0; i--)
            {
                int j = UnityEngine.Random.Range(0, i + 1);
                (list[i], list[j]) = (list[j], list[i]);
            }
        }

        Vector3 BehindPoint(float distance, float height, float side = 0f)
        {
            var t = player.transform;
            return t.position - t.forward * distance + t.right * side + Vector3.up * height;
        }

        IEnumerator BehindEvent(int kind)
        {
            switch (kind)
            {
                case 0: // 다가오는 발소리
                    for (int i = 0; i < 4; i++)
                    {
                        PlayBehind(HorrorAudio.Footstep(i % 3), BehindPoint(3.6f - i * 0.55f, 0.1f, 0.3f), 0.9f);
                        yield return Wait(0.62f);
                    }
                    break;
                case 1: // 동전이 바닥에 떨어져 구른다
                    PlayBehind(HorrorAudio.CoinDrop(), BehindPoint(2.2f, 0.05f, -0.6f), 0.8f);
                    break;
                case 2: // 귀 뒤에서 속삭임
                    PlayBehind(HorrorAudio.Whisper(UnityEngine.Random.Range(1, 5)), BehindPoint(0.9f, 1.55f, 0.25f), 0.8f);
                    break;
                case 3: // 바로 뒤 숨소리
                    PlayBehind(HorrorAudio.Breath(), BehindPoint(0.45f, 1.6f), 0.9f);
                    break;
                case 4: // 등 뒤 기계가 혼자 '성공' 음악을 튼다
                    var m = MachineBehind();
                    if (m != null && m.clawAudio != null) m.clawAudio.PlaySuccess();
                    break;
                case 5: // 손전등이 지직거린다
                    _flickerUntil = Time.time + 1.2f;
                    if (sfx2D != null) sfx2D.PlayOneShot(HorrorAudio.Buzz(), 0.5f);
                    break;
            }
        }

        ClawMachine MachineBehind()
        {
            if (otherMachines == null || player == null) return null;
            ClawMachine best = null;
            float bestScore = float.MinValue;
            var t = player.transform;
            foreach (var m in otherMachines)
            {
                if (m == null) continue;
                var to = Flat(m.transform.position - t.position);
                float dist = to.magnitude;
                float behindness = -Vector3.Dot(to.normalized, Flat(t.forward));
                float score = behindness * 2f - Mathf.Abs(dist - 3f) * 0.3f;
                if (score > bestScore) { bestScore = score; best = m; }
            }
            return best;
        }

        void PlayBehind(AudioClip clip, Vector3 pos, float volume)
        {
            if (behind == null || clip == null) return;
            behind.transform.position = pos;
            behind.PlayOneShot(clip, volume);
        }

        // ───────── 귀신의 저항 반응 ─────────

        void OnDodged()
        {
            if (Phase != ProloguePhase.Exorcism) return;
            if (haunted != null && haunted.clawAudio != null) haunted.clawAudio.PlayTouch();
            if (!_firstDodgeSaid)
            {
                _firstDodgeSaid = true;
                hud.Say("…피했어. 집게를 피하고 있어.", 3f);
            }
        }

        void OnPulled()
        {
            if (Phase != ProloguePhase.Exorcism) return;
            if (haunted != null) AudioSource.PlayClipAtPoint(HorrorAudio.Creak(), haunted.transform.position + Vector3.up * 1.6f, 0.9f);
            Shake(0.5f, 0.7f);
            if (!_firstPullSaid)
            {
                _firstPullSaid = true;
                hud.Say("뭔가가 집게를 붙잡아 끌어내렸어!", 3f);
            }
        }

        /// <summary>기계를 흔든다: 화면·기계 외형 떨림 + 덜그럭 소리 + 안의 인형과 집게에 힘.</summary>
        public void Shake(float seconds, float strength)
        {
            _shakeUntil = Time.time + seconds;
            _shakeStrength = strength;
            if (haunted == null) return;
            AudioSource.PlayClipAtPoint(HorrorAudio.Rattle(), haunted.transform.position + Vector3.up * 1.2f, 0.8f * strength);
            foreach (var p in _prizes)
            {
                if (p == null || p.Won) continue;
                var kick = UnityEngine.Random.insideUnitSphere * 0.22f * strength;
                kick.y = Mathf.Abs(kick.y) + 0.25f * strength;
                p.Body.WakeUp();
                p.Body.AddForce(kick, ForceMode.VelocityChange);
            }
            if (haunted.clawBody != null)
            {
                var swing = UnityEngine.Random.insideUnitSphere * 0.5f * strength;
                swing.y = 0f;
                haunted.clawBody.AddForce(swing, ForceMode.VelocityChange);
            }
        }

        void LateUpdate()
        {
            if (Phase == ProloguePhase.Reveal && !_firstRevealFramed && sight != null && sight.Active)
                FrameFirstReveal();

            bool shaking = Time.time < _shakeUntil;
            for (int i = 0; i < _machineVisuals.Count; i++)
            {
                if (_machineVisuals[i] == null) continue;
                _machineVisuals[i].localPosition = _machineVisualBase[i] +
                    (shaking ? new Vector3(Noise(31f + i), 0f, Noise(47f + i)) * 0.007f * _shakeStrength : Vector3.zero);
            }
            if (shaking && rig != null && rig.eye != null)
                rig.eye.transform.position += new Vector3(Noise(11f), Noise(23f), Noise(5f)) * 0.012f * _shakeStrength;
            if (Phase == ProloguePhase.FinalScare && finalFace != null && finalFace.activeSelf && rig != null && rig.eye != null)
            {
                var eye = rig.eye.transform;
                // 비명 전에는 미동도 없고, 비명과 함께 경련하며 얼굴 앞으로 확 다가온다.
                float elapsed = Time.time >= _finalScreamAt ? (Time.time - _finalScreamAt) * Mathf.Max(0.01f, cinematicSpeed) : -1f;
                if (finalScarePulse != null) finalScarePulse.weight = elapsed < 0f ? 0f : Mathf.Clamp01(1f - elapsed / 0.2f);
                float twitch = elapsed < 0f ? 0f : Mathf.Sin(Mathf.Clamp01(elapsed / 0.13f) * Mathf.PI) * 4f;
                float advance = elapsed < 0f ? 0f : 0.13f * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0f, 0.22f, elapsed));
                PlaceFinalFace(new Pose(eye.position, eye.rotation), twitch, advance);
            }
            UpdateFlashlight();
        }

        static float Noise(float seed) => Mathf.PerlinNoise(Time.time * 28f, seed) * 2f - 1f;

        public static Quaternion FlashlightRotation(Quaternion eyeRotation) =>
            eyeRotation * Quaternion.Euler(9f, -2.5f, 0f);

        public static float FlashlightIntensity(Pose beam, bool atMachine, float fullIntensity, float sightWeight = 0f)
        {
            const float farDistance = 1.2f;
            // 유리 안을 조작할 때는 기존 근거리 조명 범위로 제한한다.
            float workingIntensity = atMachine ? Mathf.Min(fullIntensity, 3.2f) : fullIntensity;
            float scale = atMachine ? 0.45f : 1f;
            if (Physics.Raycast(beam.position, beam.forward, out var hit, farDistance,
                    ClawPhysicsLayers.WorldQueryMask, QueryTriggerInteraction.Ignore))
            {
                // 0.5m에서는 평소의 25%, 1.2m에서 평상시 밝기로 돌아온다.
                float closeScale = 0.25f + (hit.distance - 0.5f) * (0.75f / (farDistance - 0.5f));
                scale = Mathf.Min(scale, Mathf.Max(0.06f, closeScale));
            }
            // 보는 눈에서는 유리의 반사와 귀신 의상의 밝은 부분이 날아가지 않게 한다.
            return workingIntensity * scale * Mathf.Lerp(1f, 0.55f, sightWeight);
        }

        void UpdateFlashlight()
        {
            if (flashlight == null) return;
            var eye = rig != null && rig.eye != null ? rig.eye.transform : flashlight.transform;
            bool cinematic = Phase is ProloguePhase.Pounce or ProloguePhase.FinalScare or ProloguePhase.End;
            bool atMachine = session != null && session.Mode == SessionMode.AtMachine;
            if (flashlightBeam != null) flashlightBeam.enabled = flashlight.enabled && !atMachine && !cinematic;
            if (cinematic) return;

            if (!_flashAimReady)
            {
                _flashAimReady = true;
                _flashAim = eye.rotation;
            }
            _flashAim = Quaternion.Slerp(_flashAim, eye.rotation, 1f - Mathf.Exp(-Time.deltaTime / 0.075f));
            var velocity = player != null && player.Controller != null ? player.Controller.velocity : Vector3.zero;
            float walking = Mathf.Clamp01(new Vector2(velocity.x, velocity.z).magnitude * 0.32f);
            float step = Time.time * 10.5f;
            flashlight.transform.rotation = FlashlightRotation(_flashAim) *
                                            Quaternion.Euler(Mathf.Sin(step) * walking * 0.40f,
                                                Mathf.Sin(step * 0.5f) * walking * 0.32f, 0f);
            var beam = new Pose(flashlight.transform.position, flashlight.transform.rotation);
            float normalIntensity = FlashlightIntensity(beam, atMachine, _flashBase, sight != null ? sight.Weight : 0f);
            bool flicker = Time.time < _flickerUntil ||
                           (Phase == ProloguePhase.Exorcism && sight != null && sight.Awareness > 0.6f && UnityEngine.Random.value < 0.004f);
            if (flicker && Time.time >= _flickerUntil) _flickerUntil = Time.time + UnityEngine.Random.Range(0.1f, 0.35f);
            flashlight.intensity = Time.time < _flickerUntil
                ? normalIntensity * (UnityEngine.Random.value < 0.5f ? 0.08f : 0.7f)
                : normalIntensity;
        }

        // ───────── 매장 음악: 점점 늘어지다 끊긴다 ─────────

        void UpdateMusic()
        {
            if (music == null || _musicCut) return;
            float wobble = _musicPitchTarget < 0.95f ? Mathf.Sin(Time.time * 0.8f) * 0.035f + Mathf.Sin(Time.time * 2.3f) * 0.015f : 0f;
            music.pitch = Mathf.MoveTowards(music.pitch, _musicPitchTarget, Time.deltaTime * 0.08f) + wobble * Time.deltaTime;
            music.pitch = Mathf.Clamp(music.pitch, 0.3f, 1.2f);
        }

        void CutMusic(bool cut)
        {
            _musicCut = cut;
            if (music == null) return;
            foreach (var src in music.GetComponentsInChildren<AudioSource>(true)) src.mute = cut;
            if (music.speakers != null)
                foreach (var s in music.speakers)
                    if (s != null) foreach (var src in s.GetComponents<AudioSource>()) src.mute = cut;
        }

        // ───────── 결과 ─────────

        void OnPrizeWon(Prize p)
        {
            if (Phase != ProloguePhase.Exorcism) return;
            if (possessed != null && p == possessed.Prize)
            {
                if (IsSealed) return;
                possessed.Seal();
                StartCoroutine(SealedSequence());
            }
            else hud.Say("…이건 그냥 인형이야.", 2.5f);
        }

        IEnumerator SealedSequence()
        {
            SetPhase(ProloguePhase.Sealed);
            if (rig != null) rig.LookLock = null;
            session.enabled = false;
            haunted.SetMoveInput(Vector2.zero);
            if (sight != null) { sight.Usable = false; sight.SetAwareness(0f); }
            if (ghost != null) ghost.gameObject.SetActive(false);
            hud.SetInfo("");
            hud.SetHint("");
            yield return Wait(0.7f);
            if (possessed != null) AudioSource.PlayClipAtPoint(HorrorAudio.Seal(), possessed.transform.position, 1f);
            hud.Say("부적을 붙였다. …봉인했어.", 3.5f);
            yield return Wait(3.8f);
            hud.Say("조용해졌다. 이제 집에 가자.", 3.5f);
            // 거짓 안도: 음악이 원래 속도로 작게 돌아온다.
            _musicPitchTarget = 1f;
            if (music != null) music.pitch = 1f;
            CutMusic(false);
            hud.SetObjective("매장 나가기 (입구)");
            if (session.Mode == SessionMode.AtMachine)
            {
                yield return new WaitUntil(() => haunted.State == ClawState.Idle && !session.Inserting);
                session.ExitMachine();
            }
            SetPhase(ProloguePhase.Leaving);
        }

        IEnumerator FinalScare()
        {
            SetPhase(ProloguePhase.FinalScare);
            FreezePlayer();
            hud.SetObjective("");
            // 손전등이 몇 번 지직거리다 꺼진다.
            for (int i = 0; i < 3; i++)
            {
                flashlight.enabled = false;
                yield return Wait(0.07f + i * 0.05f);
                flashlight.enabled = true;
                yield return Wait(0.09f);
            }
            if (sfx2D != null) sfx2D.PlayOneShot(HorrorAudio.Buzz(), 0.6f);
            flashlight.enabled = false;
            SetLights(false);
            yield return Wait(0.25f);
            // 완전한 정적. 음악·웅웅거림까지 끊기고, 어둠 속 바로 앞에서 숨소리만 난다.
            StopAllAudio();
            yield return Wait(0.75f);
            if (sfx2D != null) sfx2D.PlayOneShot(HorrorAudio.Breath(), 0.55f);
            yield return Wait(0.8f);
            // 다시 켜지면 눈앞에 있다. 처음엔 소리 없이 눈알만 이리저리 굴리다가
            var faceEyes = finalFace != null ? finalFace.GetComponentInChildren<GhostEyes>(true) : null;
            if (faceEyes != null) faceEyes.wander = 1f;
            _finalScreamAt = float.MaxValue;
            if (rig != null && rig.eye != null)
            {
                var eye = rig.eye.transform;
                _finalFaceShownAt = Time.time;
                PlaceFinalFace(new Pose(eye.position, eye.rotation));
            }
            flashlight.intensity = FinalFaceFlashlightIntensity;
            flashlight.enabled = true;
            yield return Wait(0.55f);
            // 눈이 나를 찾아 멈춘다. 잠깐의 정적.
            if (faceEyes != null) faceEyes.wander = 0f;
            yield return Wait(0.5f);
            // 그 다음에 비명과 함께 달려든다.
            _finalScreamAt = Time.time;
            if (finalScarePulse != null) finalScarePulse.weight = 1f;
            if (sfx2D != null) sfx2D.PlayOneShot(HorrorAudio.Scream(), 1f);
            Shake(0.6f, 2.2f);
            yield return Wait(0.7f);
            // 손전등만 끊긴다. 얼굴의 전용 조명은 암전까지 켜 둔다.
            for (int i = 0; i < 2; i++)
            {
                flashlight.enabled = false;
                yield return Wait(0.06f);
                flashlight.enabled = true;
                yield return Wait(0.10f);
            }
            hud.FadeTo(1f, 0f);
            if (finalScarePulse != null) finalScarePulse.weight = 0f;
            if (finalFace != null) finalFace.SetActive(false);
            flashlight.enabled = false;
            StopAllAudio();
            yield return Wait(2f);
            hud.SetTitle("프롤로그 끝\n\n<size=30>R : 처음부터 다시</size>");
            ResetProgress();
            SetPhase(ProloguePhase.End);
            PrologueCompleted?.Invoke();
        }

        public void PlaceFinalFace(Pose eye, float rollOffset = 0f, float advance = 0f)
        {
            if (finalFace == null) return;
            var f = finalFace.transform;
            var toFace = (eye.forward + eye.right * 0.08f).normalized * (FinalFaceDistance - advance);
            f.rotation = Quaternion.LookRotation(-toFace, eye.up) * Quaternion.Euler(0f, 0f, -18f + finalFaceRoll + rollOffset);
            f.position += eye.position + toFace - f.TransformPoint(finalFaceHead);
            if (!finalFace.activeSelf) finalFace.SetActive(true);
        }

        void OnAwarenessFull()
        {
            if (Phase == ProloguePhase.Exorcism || Phase == ProloguePhase.Reveal) StartPounce();
        }

        void StartPounce()
        {
            if (Phase == ProloguePhase.Pounce) return;
            StopAllCoroutines();
            StartCoroutine(Pounce());
        }

        /// <summary>실패: 조명이 꺼지고 적막 → 바로 뒤 숨소리 → 덮침 → "다음 날" → 기계 앞에서 다시.</summary>
        IEnumerator Pounce()
        {
            SetPhase(ProloguePhase.Pounce);
            FreezePlayer();
            hud.SetObjective("");
            hud.SetHint("");
            hud.SetInfo("");
            if (sight != null) { sight.Usable = false; sight.Frozen = true; }
            if (ghost != null) ghost.gameObject.SetActive(false);
            StopAllAudio();
            for (int i = 0; i < 4 && flashlight != null; i++)
            {
                flashlight.enabled = i % 2 == 1;
                yield return Wait(0.12f);
            }
            if (flashlight != null) flashlight.enabled = false;
            SetLights(false);
            hud.FadeTo(0.6f, 0.8f);
            yield return Wait(1.4f);
            if (sfx2D != null) sfx2D.PlayOneShot(HorrorAudio.Breath(), 1f);
            yield return Wait(1.8f);
            if (sfx2D != null) sfx2D.PlayOneShot(HorrorAudio.Pounce(), 1f);
            Shake(0.7f, 2f);
            hud.FadeTo(1f, 0.12f);
            yield return Wait(2f);
            hud.SetTitle("다음 날 아침.");
            yield return Wait(2.2f);
            hud.SetTitle("매장 바닥에 쓰러진 채 깨어났다.");
            yield return Wait(2.8f);
            hud.SetTitle("…그리고 다시, 새벽.");
            yield return Wait(2f);
            s_checkpoint = 1;
            s_restarts++;
            SceneManager.LoadScene(gameObject.scene.name);
        }

        void FreezePlayer()
        {
            if (rig != null) { rig.LookLock = null; rig.input = null; }
            if (session != null) session.enabled = false;
            if (player != null) player.MoveInput = Vector2.zero;
            if (haunted != null) haunted.SetMoveInput(Vector2.zero);
        }

        void SetLights(bool on)
        {
            foreach (var flicker in FindObjectsByType<NightFlicker>()) flicker.enabled = on;
            if (sceneLights != null) foreach (var l in sceneLights) if (l != null) l.enabled = on;
            if (glowRenderers != null) foreach (var r in glowRenderers) if (r != null) r.enabled = on;
        }

        void StopAllAudio()
        {
            foreach (var src in FindObjectsByType<AudioSource>())
            {
                src.Stop();
                if (src != sfx2D) src.mute = true;
            }
            _musicCut = true;
        }

        static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);
    }
}
