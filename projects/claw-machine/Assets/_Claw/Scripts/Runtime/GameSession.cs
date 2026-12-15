using UnityEngine;

namespace Claw
{
    public enum SessionMode { Walking, AtMachine }

    /// <summary>
    /// 1인칭 걷기와 기계 앞 플레이를 연결한다. 기계 앞에서도 시점은 고정하지 않고 몸만 멈춘다.
    /// 공개 메서드는 키보드·HUD 버튼·테스트가 같이 쓴다.
    /// </summary>
    public class GameSession : MonoBehaviour
    {
        [Tooltip("지금 하고 있거나 마지막으로 다가간 기계. 걸어 다니면 바라보는 기계로 바뀐다.")]
        public ClawMachine machine;
        [Tooltip("매장의 모든 기계(비우면 시작할 때 씬에서 찾는다)")]
        public ClawMachine[] machines;
        public PlayerController player;
        public CameraRig cameraRig;
        public InputHub input;
        public HudView hud;
        [Tooltip("기계 앞 플레이 위치")]
        public Transform standPoint;
        public float interactRadius = 1.3f;
        [Tooltip("기계 하는 중 이 거리 안에 있어야 레버·버튼이 손에 닿는다")]
        public float reachRadius = 1.5f;
        [Tooltip("기계를 이 각도 안으로 바라봐야 플레이할 수 있다")]
        public float interactViewAngle = 70f;
        [Header("돈·동전")]
        [Tooltip("지갑에 들고 시작하는 돈(원)")] public int startMoney = 10000;
        [Tooltip("지폐 교환기에서 동전 1개로 바꾸는 값(원)")] public int coinPrice = 1000;
        [Tooltip("동전 1개로 할 수 있는 판 수")] [Min(1)] public int playsPerCoin = 2;
        [Tooltip("지폐 교환기(앞면이 로컬 -Z)")] public Transform billChanger;
        [Tooltip("지폐 교환기 동작(지폐 빨아들임·표시창·동전 받이)")] public BillChanger changer;
        public float changerRadius = 1.1f;
        public CoinHand coinHand;

        public SessionMode Mode { get; private set; } = SessionMode.Walking;
        /// <summary>지갑 속 돈(원).</summary>
        public int Money { get; private set; }
        /// <summary>손에 든 동전 수.</summary>
        public int Coins { get; private set; }
        /// <summary>지금 기계에 넣어 둔 남은 판 수(크레딧은 기계마다 따로 쌓인다).</summary>
        public int Credits
        {
            get => machine != null && _credits.TryGetValue(machine, out int c) ? c : 0;
            private set { if (machine != null) _credits[machine] = value; }
        }
        public int CreditsOf(ClawMachine m) => m != null && _credits.TryGetValue(m, out int c) ? c : 0;
        readonly System.Collections.Generic.Dictionary<ClawMachine, int> _credits = new System.Collections.Generic.Dictionary<ClawMachine, int>();
        public int SuccessCount { get; private set; }
        public string Hint { get; private set; } = "";
        public bool Inserting => _inserting;
        /// <summary>지폐 교환기가 지폐를 받아 코인을 내주는 중.</summary>
        public bool Exchanging => changer != null && changer.Busy;

        float _hintUntil;
        bool _inserting;

        void Start()
        {
            Money = startMoney;
            if (changer == null && billChanger != null) changer = billChanger.GetComponent<BillChanger>();
            if (coinHand == null) coinHand = gameObject.AddComponent<CoinHand>();
            if (coinHand.eye == null && cameraRig != null) coinHand.eye = cameraRig.eye;
            if (coinHand.rig == null) coinHand.rig = cameraRig;
            if (machines == null || machines.Length == 0)
                machines = FindObjectsByType<ClawMachine>(FindObjectsSortMode.None);
            foreach (var m in machines)
            {
                if (m == null) continue;
                var mm = m;
                // 내가 플레이 중인 기계에서 나온 경품만 센다(다른 기계 인형이 자리 잡다 출구로 굴러떨어진 것은 제외).
                mm.PrizeWon += _ =>
                {
                    if (mm != machine || Mode != SessionMode.AtMachine) return;
                    SuccessCount++;
                    ShowHint("성공!", 2.5f);
                };
                mm.RoundFinished += () =>
                {
                    if (Mode == SessionMode.AtMachine && mm == machine)
                        ShowHint(Credits > 0 ? $"Space: 남은 크레딧으로 한 판 더 · E: 코인 넣기 · Esc 나가기"
                            : Coins > 0 ? "E: 코인 넣기 · Esc 나가기" : "코인이 없어요. 입구 왼쪽 지폐 교환기에서 바꾸세요", 99f);
                };
            }
            if (hud != null)
            {
                if (hud.playButton != null) hud.playButton.onClick.AddListener(() => Interact());
                if (hud.dropButton != null) hud.dropButton.onClick.AddListener(PressDrop);
                if (hud.exitButton != null) hud.exitButton.onClick.AddListener(() => ExitMachine());
                if (input != null && hud.joystick != null) input.virtualJoystick = hud.joystick;
            }
            if (cameraRig != null) cameraRig.AtMachine = false;
        }

        /// <summary>걷는 중: 손이 닿는 거리에서 가장 잘 바라보고 있는 기계를 고른다.</summary>
        void SelectMachine()
        {
            if (Mode != SessionMode.Walking || player == null || machines == null) return;
            var body = Flat(player.transform.position);
            var forward = Flat(player.transform.forward);
            ClawMachine best = null;
            float bestScore = float.MaxValue;
            foreach (var m in machines)
            {
                if (m == null || m.standPoint == null) continue;
                float dist = Vector3.Distance(body, Flat(m.standPoint.position));
                if (dist > interactRadius) continue;
                var to = Flat(m.transform.position) - body;
                float angle = to.sqrMagnitude < 0.0001f ? 0f : Vector3.Angle(forward, to);
                if (angle > interactViewAngle) continue;
                float score = dist + angle / 90f;
                if (score < bestScore) { bestScore = score; best = m; }
            }
            if (best != null && best != machine)
            {
                machine = best;
                standPoint = best.standPoint;
            }
        }

        public bool CanInteract
        {
            get
            {
                if (Mode != SessionMode.Walking || player == null || standPoint == null) return false;
                var body = Flat(player.transform.position);
                if (Vector3.Distance(body, Flat(standPoint.position)) > interactRadius) return false;
                var toMachine = Flat(machine != null ? machine.transform.position : standPoint.position + standPoint.forward) - body;
                return toMachine.sqrMagnitude < 0.0001f || Vector3.Angle(Flat(player.transform.forward), toMachine) <= interactViewAngle;
            }
        }

        static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);

        /// <summary>지폐 교환기 앞에서 교환기를 보고 있는지.</summary>
        public bool NearChanger
        {
            get
            {
                if (Mode != SessionMode.Walking || player == null || billChanger == null) return false;
                var front = Flat(billChanger.TransformPoint(new Vector3(0, 0, -0.6f)));
                var body = Flat(player.transform.position);
                if (Vector3.Distance(body, front) > changerRadius) return false;
                var toChanger = Flat(billChanger.position) - body;
                return Vector3.Angle(Flat(player.transform.forward), toChanger) <= interactViewAngle;
            }
        }

        /// <summary>E·플레이 버튼: 교환기 앞이면 동전 바꾸기, 기계 앞이면 코인 넣기.</summary>
        public bool Interact()
        {
            if (NearChanger) return BuyCoin();
            if (Mode == SessionMode.Walking) return EnterMachine();
            return InsertCoin();
        }

        /// <summary>지폐 교환기: 지갑에서 coinPrice원을 내고 동전 1개를 받는다.</summary>
        public bool BuyCoin()
        {
            if (Money < coinPrice)
            {
                ShowHint("돈이 모자라요", 2f);
                return false;
            }
            if (Exchanging || (coinHand != null && coinHand.Busy)) return false;
            Money -= coinPrice;
            var clip = machine != null && machine.clawAudio != null ? machine.clawAudio.billChange : null;
            void CoinOut()
            {
                Coins++;
                ShowHint($"코인 1개를 받았어요 (코인 {Coins}개 · 지갑 {Money:N0}원)", 2f);
            }
            if (changer != null)
            {
                if (changer.exchangeClip == null) changer.exchangeClip = clip;
                changer.Exchange(coinHand, coinPrice, CoinOut);
                ShowHint("지폐를 넣는 중…", 1.5f);
            }
            else
            {
                if (clip != null && billChanger != null) AudioSource.PlayClipAtPoint(clip, billChanger.position + Vector3.up * 0.6f, 0.9f);
                CoinOut();
            }
            return true;
        }

        /// <summary>테스트·치트: 동전을 바로 준다.</summary>
        public void GiveCoins(int count) => Coins += Mathf.Max(0, count);

        /// <summary>
        /// 기계 앞에서 동전을 투입구에 넣는다(손 애니메이션). 들어가면 동전 소리와 함께 크레딧 playsPerCoin판이 쌓이고,
        /// 기계가 쉬고 있으면 동전 소리에 이어 판이 시작된다.
        /// </summary>
        public bool InsertCoin()
        {
            if (Mode != SessionMode.AtMachine || _inserting || (coinHand != null && coinHand.Busy)) return false;
            if (!InReach)
            {
                ShowHint("기계 가까이 가야 동전을 넣을 수 있어요", 2f);
                return false;
            }
            if (Coins <= 0)
            {
                ShowHint("동전이 없어요. 입구 왼쪽 지폐 교환기에서 바꾸세요", 3f);
                return false;
            }
            Coins--;
            _inserting = true;
            ShowHint("", 0f);
            var target = machine;
            var slot = target != null ? target.coinSlot : null;
            coinHand.Insert(slot, () =>
            {
                if (target != null && target.clawAudio != null) target.clawAudio.PlayCoinInsert();
                StartCoroutine(AfterCoin(target));
            });
            return true;
        }

        System.Collections.IEnumerator AfterCoin(ClawMachine target)
        {
            // 동전이 떨어져 '띠-링' 인식될 때 크레딧이 오르고, 소리가 이어지도록 WhooshAt에 판을 시작한다.
            yield return new WaitForSeconds(ClawAudio.CreditAt);
            if (target != null) _credits[target] = CreditsOf(target) + playsPerCoin;
            yield return new WaitForSeconds(ClawAudio.WhooshAt - ClawAudio.CreditAt);
            _inserting = false;
            if (target == machine && machine != null && machine.State == ClawState.Idle) TryStartRound();
        }

        /// <summary>기계 하는 중 플레이어가 레버에 손이 닿는 거리에 있는지.</summary>
        public bool InReach =>
            player != null && standPoint != null &&
            Vector3.Distance(Flat(player.transform.position), Flat(standPoint.position)) <= reachRadius;

        void Update()
        {
            if (input == null) return;
            if (Mode == SessionMode.Walking)
            {
                if (player != null) player.MoveInput = input.Move;
                SelectMachine();
                if (NearChanger)
                {
                    if (Time.time > _hintUntil) Hint = $"E: 지폐 {coinPrice:N0}원 → 동전 1개 (지갑 {Money:N0}원)";
                    if (input.InteractPressed) BuyCoin();
                }
                else if (CanInteract)
                {
                    if (Time.time > _hintUntil)
                        Hint = Coins > 0 || Credits > 0 ? "E: 동전 넣기 (동전 1개 = " + playsPerCoin + "판)" : "동전이 없어요. 입구 왼쪽 지폐 교환기에서 바꾸세요";
                    if (input.InteractPressed) EnterMachine();
                }
                else if (Time.time > _hintUntil)
                    Hint = input.HasTouch || input.CursorLocked
                        ? "WASD 걷기 · 마우스 둘러보기 · 우클릭/F 가까이 보기"
                        : "화면을 클릭하면 마우스로 둘러볼 수 있어요";
                if (input.ExitPressed) input.ReleaseCursor();
            }
            else
            {
                // PC는 WASD로 계속 걷고 방향키로 집게를 움직인다. 터치 화면은 조이스틱 하나라 집게에 쓴다.
                bool touch = input.HasTouch;
                if (player != null) player.MoveInput = touch ? Vector2.zero : input.Move;
                var lever = touch ? Vector2.ClampMagnitude(input.Move + input.ClawMove, 1f) : input.ClawMove;
                bool reach = InReach;
                if (machine != null)
                    machine.SetMoveInput(machine.State == ClawState.Moving && reach ? lever : Vector2.zero);
                if (!reach && !_inserting && machine != null && machine.State == ClawState.Idle)
                {
                    ExitMachine();
                    if (hud != null) hud.Refresh(this);
                    return;
                }
                if (input.DropPressed && reach) PressDrop();
                if (input.InteractPressed) InsertCoin();
                if (input.ExitPressed) ExitMachine();
                if (machine != null && machine.State == ClawState.Idle && !_inserting && Time.time > _hintUntil)
                    Hint = Credits > 0 ? "Space: 시작 (크레딧 " + Credits + ") · E 동전 더 넣기 · Esc 나가기"
                        : Coins > 0 ? "E: 동전 넣기 · Esc 나가기" : "동전이 없어요. 입구 왼쪽 지폐 교환기에서 바꾸세요";
                if (machine != null && machine.State == ClawState.Moving && Time.time > _hintUntil)
                    Hint = input.HasTouch ? "오른쪽 드래그로 보기 · ◀ ▶ 몸 기울이기" : "방향키 집게 · Space 하강 · WASD 걷기 · 우클릭/F 가까이 · Q/E 기울이기";
            }
            if (hud != null) hud.Refresh(this);
        }

        public bool EnterMachine()
        {
            SelectMachine();
            if (!CanInteract) return false;
            Mode = SessionMode.AtMachine;
            if (input != null) input.BeginMachineControls();
            if (cameraRig != null) cameraRig.AtMachine = true;
            // 크레딧이 남아 있으면 바로 시작, 없으면 동전부터 넣는다.
            if (Credits > 0) TryStartRound();
            else InsertCoin();
            return true;
        }

        public bool TryStartRound()
        {
            if (Mode != SessionMode.AtMachine || machine == null || machine.State != ClawState.Idle) return false;
            if (_inserting) return false;
            if (Credits <= 0)
            {
                ShowHint(Coins > 0 ? "E: 동전을 넣어야 시작해요" : "동전이 없어요. 입구 왼쪽 지폐 교환기에서 바꾸세요", 2.5f);
                return false;
            }
            if (!machine.StartRound()) return false;
            Credits--;
            ShowHint("", 0f);
            return true;
        }

        public void PressDrop()
        {
            if (Mode != SessionMode.AtMachine || machine == null) return;
            if (machine.State == ClawState.Idle) TryStartRound();
            else machine.RequestDrop();
        }

        public bool ExitMachine()
        {
            if (Mode != SessionMode.AtMachine) return false;
            if (_inserting || (machine != null && machine.State != ClawState.Idle))
            {
                ShowHint("이번 판이 끝난 뒤 나갈 수 있어요", 2f);
                return false;
            }
            Mode = SessionMode.Walking;
            if (cameraRig != null) cameraRig.AtMachine = false;
            ShowHint("", 0f);
            return true;
        }

        void ShowHint(string text, float seconds)
        {
            Hint = text;
            _hintUntil = Time.time + seconds;
        }
    }
}
