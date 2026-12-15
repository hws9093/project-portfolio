using System;
using System.Collections;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace Claw
{
    [DefaultExecutionOrder(-10)]
    public sealed class ShopRun : MonoBehaviour
    {
#if UNITY_EDITOR
        public bool MeasureEditorAllocations { get; set; }
        public long EditorCustomerUpdateBytes { get; private set; }
        public long EditorHudUpdateBytes { get; private set; }
        public long EditorCustomerFixedBytes { get; private set; }
#endif
        public PlayerController player;
        public CameraRig cameraRig;
        public InputHub input;
        public CoinHand hand;
        public BillChanger changer;
        public Transform doorSwitch, customerDoor;
        public Transform[] customerModels;
        public ShopPrizes[] cabinets;
        public ShopModeLighting lighting;
        public ShopHud hud;
        public ShopPlayHands playHands;
        public ShopNight night;
        public AudioSource incidentVoice;

        public DayCycle Cycle { get; private set; }
        public SaveTree Tree { get; private set; }
        public string NodeId { get; private set; }
        public int RecoveredPrizes { get; private set; }
        public float MaxPrizeDrift { get; private set; }
        public bool IsPaused { get; private set; }
        public int CurrentCabinet => _selected;
        public bool InReach => _selected >= 0 && CanReachControls(cabinets[_selected].machine);
        public bool IsExchanging => changer.Busy;
        public bool Inserting { get; private set; }
        public CustomerFloor Customers { get; private set; }
        public ShopPhone Phone { get; private set; }
#if DEVELOPMENT_BUILD || UNITY_EDITOR
        public bool IsStandInCustomer { get; private set; }
#endif

        int _selected = -1;
        int _roundCabinet = -1;
        float _roundIdleAt;
        bool _roundPaid, _morningReport, _replaceSlot, _closingActive;
        float? _departureStarted;
        float _closingStarted, _pauseScale = 1f, _notificationUntil;
        float _exitPauseScale = 1f;
        string _notification;
        int _hintOwnerPlays = -1;
        string _ownerHint;
        static readonly float InteractionCosine = Mathf.Cos(BalanceConfig.InteractionAngle * Mathf.Deg2Rad);
        const float InteractionDistanceSquared = BalanceConfig.InteractionDistance * BalanceConfig.InteractionDistance;
        const float StanceExitMargin = 0.15f, StanceGraceSeconds = 0.2f;
        bool _stanceInReach;
        float _stanceOutsideTime;
#if DEVELOPMENT_BUILD || UNITY_EDITOR
        int _hintPocket = -1;
        (int price, int credit) _hintPaidGame;
        string _customerHint, _paidGameHint;
#endif

#if UNITY_STANDALONE || UNITY_EDITOR
        // Allow three normal 10 ms steps when following a slow frame. Keep the clock
        // scaled with the simulation so customers still get the same in-game time.
        const float ShopMaximumDeltaTime = 0.03f;
        float _previousMaximumDeltaTime;
        bool _limitsCatchUp;

        void OnEnable()
        {
            if (Time.timeScale > 1f || Time.maximumDeltaTime <= ShopMaximumDeltaTime) return;
            _previousMaximumDeltaTime = Time.maximumDeltaTime;
            Time.maximumDeltaTime = ShopMaximumDeltaTime;
            _limitsCatchUp = true;
        }

        void OnDisable()
        {
            if (_limitsCatchUp && Time.maximumDeltaTime == ShopMaximumDeltaTime)
                Time.maximumDeltaTime = _previousMaximumDeltaTime;
            _limitsCatchUp = false;
        }
#endif

        IEnumerator Start()
        {
            InputSystem.onDeviceChange += DeviceChanged;
            hud.Initialize();
            var arrival = ShopLaunch.TakeArrival();
            Tree = arrival?.tree;
            NodeId = arrival?.nodeId;
            _replaceSlot = arrival?.replaceSlot ?? false;
            var state = arrival?.state ?? GameState.NewGame(0);
            DayScript story = null;
#if DEVELOPMENT_BUILD || UNITY_EDITOR
            story = ShopLaunch.TakeShopScript();
#endif
            Cycle = new DayCycle(state, story ?? night?.MainStory());
            hud.ShowLoading();
            SetPlayerControl(false);
            lighting.SetNight(false);

            bool restoring = NodeId != null;
            bool compatible = state.machines.Length == cabinets.Length &&
                Enumerable.Range(0, cabinets.Length).All(i => state.machines[i].id == i &&
                    (!restoring || cabinets[i].CanRestore(state.machines[i])));
            if (!compatible)
            {
                var fallback = Tree?.FindReadableParent(NodeId);
                hud.ShowUnavailableSave(fallback, () => ShopLaunch.Continue(Tree, fallback.nodeId, out _), ReturnToMenu);
                yield break;
            }

            for (int i = 0; i < cabinets.Length; i++)
            {
                int index = i;
                var cabinet = cabinets[i];
                cabinet.machine.RememberHomePose();
                cabinet.machine.PrizeWon += prize => OnPrizeWon(index, prize);
                cabinet.BeginStabilization();
                cabinet.Bind(state.machines[i], restoring);
            }
            if (restoring)
            {
                Physics.SyncTransforms();
                yield return new WaitForFixedUpdate();
                ReleasePrizeBodies();
                if (cabinets.Any(cabinet => !cabinet.AllPrizesSleeping)) yield return ShopPrizes.WaitForPhysics();
                CheckPrizePositions(true);
                foreach (var cabinet in cabinets) cabinet.EndStabilization();
                FinishRestore();
            }
            else
            {
                ReleasePrizeBodies();
                yield return PrepareMorning();
            }
        }

        void ReleasePrizeBodies()
        {
            foreach (var cabinet in cabinets) cabinet.ReleaseBodies();
            Physics.SyncTransforms();
            foreach (var cabinet in cabinets) cabinet.SleepBakedBodies();
        }

        void FinishRestore()
        {
            try
            {
                Tree.MarkPlayed(NodeId);
                EnterMorning();
            }
            catch (IOException)
            {
                ShowSaveError("이어하기 위치를 갱신할 수 없어요", FinishRestore);
            }
            catch (UnauthorizedAccessException)
            {
                ShowSaveError("이어하기 위치를 갱신할 수 없어요", FinishRestore);
            }
        }

        IEnumerator PrepareMorning()
        {
            SetPlayerControl(false);
            hud.ShowLoading();
            if (!Cycle.PrepareMorning())
            {
                if (Cycle.Phase == DayPhase.Ending) SaveEnding();
                yield break;
            }

            lighting.SetNight(false);
            foreach (var cabinet in cabinets) cabinet.BeginStabilization();
            float deadline = Time.time + BalanceConfig.InitialPrizeSettleLimit;
            if (cabinets.Any(cabinet => !cabinet.AllPrizesSleeping)) yield return ShopPrizes.WaitForPhysics();
            while (Time.time < deadline && cabinets.Any(cabinet => !cabinet.AllPrizesSleeping))
                yield return new WaitForFixedUpdate();
            CheckPrizePositions(false);
            if (RecoveredPrizes != 0) yield return ShopPrizes.WaitForPhysics();
            foreach (var cabinet in cabinets)
            {
                cabinet.Capture();
                cabinet.EndStabilization();
            }
            Cycle.MakeMorningPlan();
            if (Tree != null && !_replaceSlot && Tree.Nodes.Count >= BalanceConfig.NodeWarningLimit)
            {
                hud.ShowPrunePrompt(Tree.CanPrune(NodeId), () => SaveMorning(true), () => SaveMorning(false));
                yield break;
            }
            SaveMorning(false);
        }

        void CheckPrizePositions(bool compare)
        {
            RecoveredPrizes = 0;
            MaxPrizeDrift = 0;
            foreach (var cabinet in cabinets)
            {
                var (recovered, drift) = cabinet.CheckPositions(compare);
                RecoveredPrizes += recovered;
                MaxPrizeDrift = Mathf.Max(MaxPrizeDrift, drift);
            }
        }

        void SaveMorning(bool prune)
        {
            try
            {
                if (prune) Tree.PruneOldestBranch(NodeId);
                if (Tree != null) NodeId = Tree.SaveMorning(Cycle.State, NodeId, _replaceSlot).nodeId;
                _replaceSlot = false;
                EnterMorning();
            }
            catch (IOException)
            {
                ShowSaveError("아침을 저장할 수 없어요", () => SaveMorning(false));
            }
            catch (UnauthorizedAccessException)
            {
                ShowSaveError("아침을 저장할 수 없어요", () => SaveMorning(false));
            }
        }

        void SaveEnding()
        {
            try
            {
                Tree?.MarkEnding(NodeId, Cycle.State.day);
                hud.ShowEnding(Cycle.State, ReturnToMenu);
            }
            catch (IOException)
            {
                ShowSaveError("폐업 기록을 저장할 수 없어요", SaveEnding);
            }
            catch (UnauthorizedAccessException)
            {
                ShowSaveError("폐업 기록을 저장할 수 없어요", SaveEnding);
            }
        }

        void ShowSaveError(string title, Action retry) => hud.ShowError(title, retry, ReturnToMenu);

        void EnterMorning()
        {
            Cycle.EnterMorning();
            Customers = new CustomerFloor(this);
            Phone ??= new ShopPhone(hud.transform, hud.font, Cycle, ClosePhone);
            _closingActive = false;
            _departureStarted = null;
            ShopLaunch.RememberSlot(Tree);
            _morningReport = true;
            player.Teleport(hud.MorningSpawn, Quaternion.identity);
            cameraRig.AimAt(hud.MorningSpawn + Vector3.up * CameraRig.EyeHeight + Vector3.forward);
            hud.Refresh(Cycle, "", "");
            hud.ShowMorning(Cycle, ConfirmMorningReport);
#if CLAW_STAGE2_PERF
            if (ShopPerformance.Requested) StartCoroutine(ShopPerformance.Measure(this));
#endif
        }

        public bool ConfirmMorningReport()
        {
            if (!_morningReport || IsPaused) return false;
            _morningReport = false;
            hud.HideDialog();
            SetPlayerControl(true);
            return true;
        }

        void Update()
        {
            if (Cycle == null) return;
            hud.TickSubtitle();
#if CLAW_STAGE2_PERF || UNITY_EDITOR
            if (Customers?.IsMeasuringFrames == true)
            {
#if UNITY_EDITOR
                long bytes = MeasureEditorAllocations ? GC.GetAllocatedBytesForCurrentThread() : 0;
#endif
                TickOpenDay();
#if UNITY_EDITOR
                if (MeasureEditorAllocations)
                {
                    long next = GC.GetAllocatedBytesForCurrentThread();
                    EditorCustomerUpdateBytes += next - bytes;
                    bytes = next;
                }
#endif
                if (Phone?.IsOpen == true) Phone.Tick(Time.unscaledTime);
                if (!_morningReport) hud.Refresh(Cycle, "", "");
#if UNITY_EDITOR
                if (MeasureEditorAllocations) EditorHudUpdateBytes += GC.GetAllocatedBytesForCurrentThread() - bytes;
#endif
                return;
            }
#endif
            var keyboard = Keyboard.current;
            var gamepad = Gamepad.current;
            if (!IsPaused && Phone?.IsOpen == true &&
                (keyboard?.escapeKey.wasPressedThisFrame == true || gamepad?.buttonEast.wasPressedThisFrame == true))
            {
                ClosePhone();
                return;
            }
            if (keyboard?.escapeKey.wasPressedThisFrame == true || gamepad?.startButton.wasPressedThisFrame == true)
            {
                if (!IsPaused && Cycle.CanPlay && _selected >= 0 && keyboard?.escapeKey.wasPressedThisFrame == true)
                {
                    ExitCabinet();
                    return;
                }
                if (IsPaused) Resume();
                else if (!_morningReport && (Cycle.CanPlay || Cycle.Phase == DayPhase.Night || Phone?.IsOpen == true)) Pause();
                return;
            }
            if (IsPaused) return;

            TickOpenDay();

            UpdateRound();
            if (night != null && night.enabled)
            {
                night.Tick(Phone?.IsOpen == true);
                hud.RefreshNightTools(Cycle, _selected);
                if (night.BlocksInput || Cycle.Phase == DayPhase.Result) return;
            }
            if (Cycle.Phase == DayPhase.Closing && !Cycle.ClosingReady)
            {
                if (!_closingActive) BeginClosing();
                AdvanceClosing();
            }

            if (Cycle.Phase == DayPhase.Closing && Phone?.IsOpen == true)
            {
                if (keyboard?.eKey.wasPressedThisFrame == true || keyboard?.spaceKey.wasPressedThisFrame == true)
                    Phone.Submit();
                Phone.Tick(Time.unscaledTime);
                return;
            }

            if (CanMove && (keyboard?.tabKey.wasPressedThisFrame == true || gamepad?.selectButton.wasPressedThisFrame == true))
            {
                if (Phone.IsOpen) ClosePhone();
                else OpenPhone();
                return;
            }
            if (CanMove && Phone.IsOpen)
            {
                player.MoveInput = input.Move;
                if (_selected >= 0) cabinets[_selected].machine.SetMoveInput(Vector2.zero);
                if (keyboard?.eKey.wasPressedThisFrame == true || keyboard?.spaceKey.wasPressedThisFrame == true)
                    Phone.Submit();
                Phone.Tick(Time.unscaledTime);
                hud.Refresh(Cycle, "", "");
                return;
            }

            if (CanMove)
            {
                var move = input.Move;
                player.MoveInput = move;
                if (_selected < 0)
                {
                    if (input.InteractPressed || gamepad?.buttonSouth.wasPressedThisFrame == true) Interact();
                }
                else
                {
                    var machine = cabinets[_selected].machine;
                    bool reach = InReach;
                    machine.SetMoveInput(reach && machine.State == ClawState.Moving ? input.ClawMove : Vector2.zero);
                    if (reach && input.DropPressed) PressDrop();
                    if (gamepad?.buttonEast.wasPressedThisFrame == true) ExitCabinet();
#if DEVELOPMENT_BUILD || UNITY_EDITOR
                    if (keyboard?.cKey.wasPressedThisFrame == true) InsertCoin();
#endif
                }
#if DEVELOPMENT_BUILD || UNITY_EDITOR
                if (keyboard?.f9Key.wasPressedThisFrame == true) ToggleStandInCustomer();
                if (keyboard?.f10Key.wasPressedThisFrame == true && Cycle.ForceCoinChild())
                    Notify("동전 세는 아이가 오늘 밤 찾아와요");
#endif
                UpdatePlayStance(move);
                if (_selected >= 0 && !_stanceInReach && !InReach && !Inserting && cabinets[_selected].machine.State == ClawState.Idle)
                    LeaveCabinet();
            }

            string dev = "";
#if DEVELOPMENT_BUILD || UNITY_EDITOR
            if (Cycle.DebugCoinChild && Cycle.CanPlay) dev = "F10 · 오늘 밤 동전 세는 아이";
            else if (Cycle.CanPlay) dev = "F10 · 오늘 밤 귀신 불러오기";
            if (IsStandInCustomer)
            {
                int pocket = Cycle.Economy.PocketCoins;
                if (_hintPocket != pocket)
                {
                    _hintPocket = pocket;
                    _customerHint = $"대역 손님 · 외부 지폐 · 동전 {pocket}개";
                }
                dev = _customerHint;
            }
#endif
            string prompt = CanMove ? Time.time < _notificationUntil ? _notification : InteractionHint() : "";
            hud.Refresh(Cycle, prompt, dev);
        }

        void TickOpenDay()
        {
            if (Cycle.Phase != DayPhase.Open) return;
            Cycle.Tick(Time.deltaTime);
            if (Cycle.Phase == DayPhase.Open) Customers.TickOpen(Time.time, Time.deltaTime);
        }

        void FixedUpdate()
        {
#if UNITY_EDITOR
            long bytes = MeasureEditorAllocations ? GC.GetAllocatedBytesForCurrentThread() : 0;
#endif
            Customers?.FixedTick(Time.fixedDeltaTime);
#if UNITY_EDITOR
            if (MeasureEditorAllocations) EditorCustomerFixedBytes += GC.GetAllocatedBytesForCurrentThread() - bytes;
#endif
        }

        public bool OpenPhone(PhoneApp app = PhoneApp.Home)
        {
            if (!CanMove) return false;
            Phone.Open(app);
            input.PhoneOpen = true;
            input.ReleaseCursor();
            if (_selected >= 0) cabinets[_selected].machine.SetMoveInput(Vector2.zero);
            playHands?.SetTarget(null);
            return true;
        }

        public void ClosePhone()
        {
            bool showClosing = Phone?.IsOpen == true && Cycle?.Phase == DayPhase.Closing && Cycle.ClosingReady;
            Phone?.Close();
            input.PhoneOpen = false;
            input.BeginMachineControls();
            if (showClosing) ShowClosing();
        }

        public bool OpenClosingTools()
        {
            if (IsPaused || Cycle.Phase != DayPhase.Closing || !Cycle.ClosingReady || !Cycle.ToolsUnlocked) return false;
            hud.HideDialog();
            Phone.Open(PhoneApp.Tools);
            input.PhoneOpen = true;
            input.ReleaseCursor();
            return true;
        }

        public bool OwnerBlocks(int index) =>
            _selected == index || _roundCabinet == index || CanReachControls(cabinets[index].machine);

        public Transform CustomerModel(CustomerKind kind) =>
            customerModels != null && customerModels.Length > (int)kind && customerModels[(int)kind] != null
                ? customerModels[(int)kind] : player.visual;

        public Vector3 CustomerEntrance => customerDoor != null ? customerDoor.position :
            doorSwitch.parent.Find("Storefront").position - Vector3.forward * 0.65f;

        bool CanMove => !IsPaused && !_morningReport && night?.BlocksInput != true &&
            (Cycle.CanPlay || Cycle.Phase == DayPhase.Night);

        public bool Interact()
        {
            if (!CanMove || Phone.IsOpen || _selected >= 0 || changer.Busy || Inserting) return false;
            if (LooksAt(doorSwitch.position))
            {
                if (Cycle.Phase == DayPhase.Morning)
                {
                    Cycle.Open();
                    return true;
                }
                if (Cycle.Phase == DayPhase.Night)
                {
                    if (night != null) return night.Door();
                    if (!Cycle.FinishQuietNight()) return false;
                    ShowNightResult();
                    return true;
                }
            }
            if (Cycle.CanPlay && LooksAt(changer.transform.position))
            {
#if DEVELOPMENT_BUILD || UNITY_EDITOR
                if (IsStandInCustomer) return ExchangeBill();
#endif
                int filled = Cycle.Economy.FillHopper();
                Notify(filled > 0 ? $"교환기에 동전 {filled}개를 채웠어요" :
                    Cycle.State.coins.sack == 0 ? "동전 자루가 비었어요" : "교환기 동전통이 가득 찼어요");
                return filled > 0;
            }
            int index = FindCabinet();
            if (index < 0) return false;
            if (Cycle.State.machines[index].broken || Cycle.State.machines[index].powerOff || Customers.HasReservation(index))
            {
                Notify(Customers.HasReservation(index) ? "손님이 쓰는 중이에요" :
                    Cycle.State.machines[index].powerOff ? "전원이 꺼져 있어요" : "고장 난 기계예요");
                return false;
            }
            _selected = index;
            cameraRig.AtMachine = true;
            input.BeginMachineControls();
            _notificationUntil = 0;
            return true;
        }

        public bool PressDrop()
        {
            if (!CanMove || Phone.IsOpen || !InReach || Inserting || Cycle.State.machines[_selected].broken ||
                Cycle.State.machines[_selected].powerOff || Customers.HasReservation(_selected)) return false;
            var cabinet = cabinets[_selected].machine;
            if (cabinet.State != ClawState.Idle) return cabinet.RequestDrop();
            if (_roundCabinet >= 0) return false;
            if (Cycle.Phase == DayPhase.Night) return StartNightRound(cabinet);
            bool paid = false;
#if DEVELOPMENT_BUILD || UNITY_EDITOR
            paid = IsStandInCustomer;
            if (paid && !Cycle.Economy.TryStartPaidRound(Cycle.State.machines[_selected]))
            {
                Notify("판값만큼 동전을 넣으세요");
                return false;
            }
#endif
            if (!paid)
            {
                if (Cycle.Ledger.ownerPlays >= BalanceConfig.DailyOwnerPlays)
                {
                    Notify("오늘 사장 플레이를 모두 사용했어요");
                    return false;
                }
                Cycle.Ledger.ownerPlays++;
            }
            _roundCabinet = _selected;
            _roundPaid = paid;
            _roundIdleAt = -1f;
            bool started = cabinet.StartRound();
            if (started) cabinet.PlayButtonPress();
            return started;
        }

        bool StartNightRound(ClawMachine cabinet)
        {
            int id = Cycle.State.machines[_selected].id;
            if (!Cycle.Night.TryStartRound(id))
            {
                Notify("이 기계의 새벽 시도를 모두 사용했어요");
                return false;
            }
            if (!cabinet.StartRound())
            {
                Cycle.Night.CancelRoundStart(id);
                return false;
            }
            _roundCabinet = _selected;
            _roundPaid = false;
            _roundIdleAt = -1f;
            cabinet.PlayButtonPress();
            return true;
        }

        public bool ExitCabinet()
        {
            if (_selected < 0) return false;
            if (Inserting || _roundCabinet >= 0)
            {
                Notify("이번 판이 끝난 뒤 나갈 수 있어요");
                return false;
            }
            LeaveCabinet();
            return true;
        }

        void LeaveCabinet()
        {
            if (_selected >= 0) cabinets[_selected].machine.SetMoveInput(Vector2.zero);
            _selected = -1;
            _stanceInReach = false;
            _stanceOutsideTime = 0f;
            cameraRig.AtMachine = false;
            cameraRig.PlayMachine = null;
            if (playHands != null) playHands.SetTarget(null);
        }

#if DEVELOPMENT_BUILD || UNITY_EDITOR
        public bool ToggleStandInCustomer()
        {
            if (!CanMove || Phone.IsOpen || !Cycle.CanPlay || _roundCabinet >= 0 || Inserting || changer.Busy) return false;
            IsStandInCustomer = !IsStandInCustomer;
            if (!IsStandInCustomer) Cycle.Economy.Leave();
            Notify(IsStandInCustomer ? "대역 손님을 켰어요" : "사장 플레이로 돌아왔어요");
            return true;
        }

        bool ExchangeBill()
        {
            if (hand.Busy || Customers.Exchanging) return false;
            if (Cycle.State.coins.hopper < BalanceConfig.CoinsPerBill)
            {
                Notify("교환기에 동전이 모자라 지폐를 받을 수 없어요");
                return false;
            }
            return changer.Exchange(hand, BalanceConfig.BillWon, () =>
            {
                Cycle.Economy.TryExchange();
                Notify($"동전 {BalanceConfig.CoinsPerBill}개를 받았어요");
            }, BalanceConfig.CoinsPerBill, BalanceConfig.ExchangeSeconds, playHands);
        }

        public bool InsertCoin()
        {
            if (!CanMove || Phone.IsOpen || !Cycle.CanPlay || !IsStandInCustomer || !InReach || Inserting || hand.Busy)
                return false;
            if (Cycle.Economy.PocketCoins == 0)
            {
                Notify("지폐교환기에서 동전을 바꾸세요");
                return false;
            }
            var cabinet = cabinets[_selected].machine;
            var target = Cycle.State.machines[_selected];
            Inserting = true;
            bool started = hand.Insert(cabinet.coinSlot, () =>
            {
                Cycle.Economy.TryInsertCoin(target);
                cabinet.clawAudio.PlayCoinInsert();
                Inserting = false;
            }, playHands);
            if (!started) Inserting = false;
            return started;
        }
#endif

        void BeginClosing()
        {
            _closingActive = true;
            _closingStarted = Time.time;
            ClosePhone();
            SetPlayerControl(false);
            hud.ShowClosingWait();
            if (_selected >= 0) cabinets[_selected].machine.SetMoveInput(Vector2.zero);
        }

        void AdvanceClosing()
        {
            float now = Time.time;
            if (!_departureStarted.HasValue)
            {
                Customers.TickClosingRounds(now, Time.deltaTime);
                if (now - _closingStarted >= BalanceConfig.ClosingRoundLimit)
                {
                    if (_roundCabinet >= 0)
                    {
                        cabinets[_roundCabinet].machine.ReturnHomeImmediately();
                        _roundCabinet = -1;
                    }
                    Customers.ForceRoundEnd(now);
                }
                if (changer.Busy || Inserting || Customers.Exchanging || Customers.HasRounds || _roundCabinet >= 0) return;
                _departureStarted = now;
            }

            Customers.TickDepartures(now, Time.deltaTime);
            if (now - _departureStarted.Value >= BalanceConfig.ClosingExitLimit) Customers.ForceDepartures(now);
            if (Customers.Visits.Count != 0) return;
            LeaveCabinet();
            Cycle.SettleClosing(ShopLaunch.CollectCashAutomatically);
#if DEVELOPMENT_BUILD || UNITY_EDITOR
            IsStandInCustomer = false;
#endif
            ShowClosing();
        }

        public bool CollectClosingCash()
        {
            if (IsPaused || Cycle.Phase != DayPhase.Closing || !Cycle.ClosingReady || Cycle.State.changerCash == 0)
                return false;
            Cycle.Economy.CollectCash();
            ShowClosing();
            return true;
        }

        void ShowClosing() => hud.ShowClosing(Cycle, ConfirmClosing, CollectClosingCash, () => OpenClosingTools());

        public bool ConfirmClosing()
        {
            if (IsPaused || Phone?.IsOpen == true || !Cycle.ConfirmClosing()) return false;
            lighting.SetNight(true);
            hud.HideDialog();
            SetPlayerControl(true);
            night?.Begin(this);
            return true;
        }

        internal void SetNightControl(bool enabled) => SetPlayerControl(enabled);

        internal void ShowNightResult()
        {
            LeaveCabinet();
            SetPlayerControl(false);
            hud.RefreshNightTools(Cycle, -1);
            hud.Refresh(Cycle, "", "");
            hud.ShowResult(Cycle, ConfirmResult);
        }

        internal void StopNightRound()
        {
            if (_roundCabinet < 0) return;
            cabinets[_roundCabinet].machine.ReturnHomeImmediately();
            _roundCabinet = -1;
        }

        internal void PresentGhostIncident()
        {
            if (VoiceLines.TryGetSubtitle(VoiceLines.Incident, out var line)) hud.Say(line, 2.5f);
            var clip = VoiceLines.LoadClip(VoiceLines.Incident);
            if (clip != null && incidentVoice != null) incidentVoice.PlayOneShot(clip);
        }

        public bool ConfirmResult()
        {
            if (IsPaused || night?.BlocksInput == true || !Cycle.NextMorning()) return false;
            StartCoroutine(PrepareMorning());
            return true;
        }

        void UpdateRound()
        {
            if (_roundCabinet < 0 || cabinets[_roundCabinet].machine.State != ClawState.Idle) return;
            if (_roundIdleAt < 0f) _roundIdleAt = Time.time;
            var cabinet = cabinets[_roundCabinet];
            bool sleeping = cabinet.AllPrizesSleeping;
            float idleSeconds = Time.time - _roundIdleAt;
            if (!sleeping && idleSeconds < BalanceConfig.RoundPrizeWait) return;
            if (Cycle.Phase == DayPhase.Night) night?.RoundFinished(Cycle.State.machines[_roundCabinet].id, idleSeconds, sleeping);
            _roundCabinet = -1;
        }

        void OnPrizeWon(int index, Prize prize)
        {
            bool nightPrize = Cycle.Phase == DayPhase.Night && night != null &&
                cabinets[index].Displayed.TryGetValue(prize, out var candidate) && night.QueueExit(index, prize, candidate.possessedBy);
            var saved = cabinets[index].Remove(prize, hide: !nightPrize);
            if (saved == null) return;
            Cycle.State.machines[index].prizes.Remove(saved);
            if (nightPrize) return;
            var customer = Customers?.Reservation(index);
            if (customer?.RoundActive == true)
            {
                customer.Award(saved);
                return;
            }
            if (index == _roundCabinet && _roundPaid)
            {
                var entry = Cycle.Ledger.ForMachine(index);
                entry.prizesOut++;
                entry.prizeCost += saved.cost;
                return;
            }
            if (index == _roundCabinet) Cycle.Ledger.ownerCost += saved.cost;
            var state = Cycle.State;
            (state.stock.Count < BalanceConfig.WarehouseCapacity ? state.stock : state.parcels).Add(saved);
        }

        string InteractionHint()
        {
            if (_selected >= 0)
            {
                if (Cycle.Phase == DayPhase.Night)
                    return !InReach ? "조작대 앞으로 돌아오세요" : "Space 시작 · S 또는 B 나가기";
                if (!InReach) return "조작대 앞으로 돌아오면 집게를 다시 움직일 수 있어요";
                if (_roundCabinet >= 0) return "방향키 집게 · Space 하강 · Q/E 기울이기";
#if DEVELOPMENT_BUILD || UNITY_EDITOR
                if (IsStandInCustomer)
                {
                    var machine = Cycle.State.machines[_selected];
                    var priceAndCredit = (machine.price, machine.creditWon);
                    if (_hintPaidGame != priceAndCredit || _paidGameHint == null)
                    {
                        _hintPaidGame = priceAndCredit;
                        _paidGameHint = $"판값 {machine.price:N0}원 · 크레딧 {machine.creditWon:N0}원   C 동전 넣기 · Space 시작 · Esc 나가기";
                    }
                    return _paidGameHint;
                }
#endif
                int plays = BalanceConfig.DailyOwnerPlays - Cycle.Ledger.ownerPlays;
                if (_hintOwnerPlays != plays)
                {
                    _hintOwnerPlays = plays;
                    _ownerHint = $"사장 무료 플레이 {plays}판 남음   Space 시작 · Esc 나가기";
                }
                return _ownerHint;
            }
            if (LooksAt(doorSwitch.position))
            {
                if (Cycle.Phase == DayPhase.Morning) return "E 개장";
                if (Cycle.Phase == DayPhase.Night)
                    return Cycle.Night.CanLeave ? "E 문을 닫고 나가기" : "E 포기하고 나가기";
            }
            if (Cycle.Phase == DayPhase.Night)
                return FindCabinet() >= 0 ? "E 기계 앞에 서기   ·   V 보는 눈" :
                    Cycle.Night.IsQuiet ? "문 옆 스위치에서 나갈 수 있어요" : "V 보는 눈";
            if (LooksAt(changer.transform.position))
            {
#if DEVELOPMENT_BUILD || UNITY_EDITOR
                if (IsStandInCustomer)
                    return ExchangeHint;
                return "E 교환기 동전 채우기 · F9 대역 손님";
#else
                return "E 교환기 동전 채우기";
#endif
            }
            int target = FindCabinet();
            if (target < 0) return "WASD 걷기 · Tab 휴대폰";
            if (Customers.HasReservation(target)) return "손님이 쓰는 중이에요";
            if (Cycle.State.machines[target].broken) return "고장 난 기계예요";
            return "E 기계 앞에 서기 · Tab 휴대폰";
        }

        int FindCabinet()
        {
            int nearest = -1;
            float best = float.PositiveInfinity;
            var body = Flat(player.transform.position);
            var forward = Flat(player.transform.forward);
            for (int i = 0; i < cabinets.Length; i++)
            {
                var machine = cabinets[i].machine;
                var to = Flat(machine.transform.position) - body;
                float distance = to.sqrMagnitude;
                if (distance >= best || !LooksAt(to, forward, distance) ||
                    !CanReachControls(machine)) continue;
                best = distance;
                nearest = i;
            }
            return nearest;
        }

        bool LooksAt(Vector3 position)
        {
            Vector3 to = Flat(position - player.transform.position);
            return LooksAt(to, Flat(player.transform.forward), to.sqrMagnitude);
        }

        bool CanReachControls(ClawMachine machine, float margin = 0f)
        {
            var local = machine.transform.InverseTransformPoint(player.transform.position);
            float localMargin = margin / machine.transform.lossyScale.x;
            float distance = BalanceConfig.InteractionDistance + margin;
            return local.z < -ClawMachineBuilder.HalfZ - 0.10f + localMargin &&
                Mathf.Abs(local.x) <= ClawMachineBuilder.HalfX + 0.10f + localMargin &&
                (Flat(player.transform.position) - Flat(machine.transform.position)).sqrMagnitude <= distance * distance;
        }

        void UpdatePlayStance(Vector2 move)
        {
            var selected = _selected >= 0 ? cabinets[_selected].machine : null;
            bool reach = selected != null && CanReachControls(selected);
            if (!cameraRig.smoothShopMotion || selected == null || reach)
            {
                _stanceInReach = reach;
                _stanceOutsideTime = 0f;
            }
            else if (_stanceInReach)
            {
                if (CanReachControls(selected, StanceExitMargin)) _stanceOutsideTime = 0f;
                else if ((_stanceOutsideTime += Time.deltaTime) >= StanceGraceSeconds) _stanceInReach = false;
            }

            cameraRig.AtMachine = _stanceInReach;
            cameraRig.PlayMachine = _stanceInReach ? selected : null;
            if (playHands != null) playHands.SetTarget(reach && move.sqrMagnitude < 0.01f ? selected : null);
        }

        static bool LooksAt(Vector3 to, Vector3 forward, float distanceSquared) =>
            distanceSquared <= InteractionDistanceSquared &&
            Vector3.Dot(forward, to) >= InteractionCosine * Mathf.Sqrt(forward.sqrMagnitude * distanceSquared);

#if DEVELOPMENT_BUILD || UNITY_EDITOR
        static readonly string ExchangeHint =
            $"E 외부 지폐 {BalanceConfig.BillWon:N0}원 → {BalanceConfig.CoinWon:N0}원 동전 {BalanceConfig.CoinsPerBill}개";
#endif

        static Vector3 Flat(Vector3 value) => new(value.x, 0, value.z);

        void Notify(string message)
        {
            _notification = message;
            _notificationUntil = Time.time + 2f;
        }

        void SetPlayerControl(bool enabled)
        {
            if (!enabled)
            {
                player.MoveInput = Vector2.zero;
                cameraRig.PlayMachine = null;
                if (playHands != null) playHands.HideImmediately();
                input.ReleaseCursor();
            }
            input.enabled = enabled;
            cameraRig.enabled = enabled;
        }

        void Pause()
        {
            ClosePhone();
            IsPaused = true;
            _pauseScale = Time.timeScale;
            _exitPauseScale = night != null && night.Sealing ? night.SealBaseScale : _pauseScale;
            Time.timeScale = 0f;
            AudioListener.pause = true;
            SetPlayerControl(false);
            hud.ShowPause(Resume, ReturnToMenu);
        }

        void Resume()
        {
            IsPaused = false;
            Time.timeScale = _pauseScale;
            AudioListener.pause = false;
            hud.HidePause();
            SetPlayerControl(CanMove);
            if (Cycle.Phase == DayPhase.Night && night?.BlocksInput == true)
                hud.RefocusNightDialog(night.Sealing);
        }

        public void ReturnToMenu()
        {
            if (IsPaused) Resume();
            SceneManager.LoadScene(ShopLaunch.BootScene);
        }

        void DeviceChanged(InputDevice device, InputDeviceChange change)
        {
#if CLAW_STAGE2_PERF || UNITY_EDITOR
            if (Customers?.IsMeasuringFrames == true) return;
#endif
            if (!IsPaused && device is Gamepad && change == InputDeviceChange.Disconnected) Pause();
        }

        void OnDestroy()
        {
            InputSystem.onDeviceChange -= DeviceChanged;
            // Customer views are children of this scene object. Unloading discards the unclosed day.
            Customers = null;
            if (!IsPaused) return;
            Time.timeScale = _exitPauseScale;
            AudioListener.pause = false;
        }
    }
}
