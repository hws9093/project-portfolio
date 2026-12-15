using System;
using System.Collections.Generic;
using UnityEngine;

namespace Claw
{
    public enum CustomerState { Enter, ChooseMachine, Exchange, Walk, Play, React, Leave }

    public sealed class CustomerAgent
    {
        const float RetryAfter = 8f;
        const float LookSpotOccupiedSeconds = 0.65f;
        const float LookRouteStallSeconds = 3f;
        const float MaxReservedTravel = 36f;
        readonly CustomerFloor _floor;
        readonly CustomerPartyView _view;
        readonly System.Random _random;
        readonly Dictionary<int, int> _paidPerMachine = new();
        readonly List<Vector3> _path = new(8);
        readonly float _walkingSpeed;
        CustomerClawPilot _pilot;
        int _candidate = -1, _skip = -1, _lastMachine = -1, _pathIndex;
        Vector3? _destination;
        float _until, _started, _reservedAt, _idleAt = -1f;
        float _queuedAt;
        float _nextLook, _motionSpeed, _blockedSeconds;
        bool _waitingAtMachine, _waitingAtDoor;
        bool _inDoorLine, _approachingDoor, _atEntryOutside, _atExitInside, _crossedExit, _leftCounter;
        Vector3? _doorExit;
        int _failures, _roundPrizes;
        bool _looked, _noDisplay, _played;
        CustomerFloor.VisitActivity _activity;
        float _activitySeconds, _routeSeconds, _noProgress, _reservedTravel;
        float _lookSpotOccupied;
        CustomerRouteTarget? _routeTarget;
        float _bestDistance;
        float _entrySide, _exitSide = -1f;
        bool _retried, _routeDone;
        int _routeAbandons;
        public CustomerPlan Plan { get; }
        public CustomerWallet Wallet { get; }
        public CustomerState State { get; private set; } = CustomerState.Enter;
        public int MachineIndex { get; private set; } = -1;
        public int WaitingForMachine => _candidate;
        public int PrizesWon { get; private set; }
        public bool Admitted { get; private set; }
        public bool Finished { get; private set; }
        public bool RoundActive => _pilot != null;
        public bool AtCounter => (_view.Position - _floor.Counter).sqrMagnitude <= 0.0001f;
        public Vector3 Position => _view.Position;
        public int BodyCount => _view.BodyCount;
        public Vector3 BodyPosition(int index) => _view.BodyPosition(index);
        public Vector3 Facing => _view.Facing;

        DayCycle Cycle => _floor.Cycle;
        MachineState Machine => _floor.Machine(MachineIndex);

        public CustomerAgent(CustomerFloor floor, CustomerPlan plan, CustomerPartyView view, float now, bool inDoorLine = false)
        {
            _floor = floor;
            _view = view;
            _inDoorLine = inDoorLine;
            Plan = plan;
            _entrySide = floor.LookingSpot(plan).x < floor.Outside.x ? -1f : 1f;
            Wallet = Cycle.Economy.CreateWallet();
            _random = new System.Random(plan.behaviorSeed);
            float variation = ((uint)plan.behaviorSeed % 201) * 0.001f - 0.10f;
            _walkingSpeed = BalanceConfig.CustomerWalkSpeed * (1f + variation);
            _view.SpectatorSpace = point => _floor.ClearSpectatorSpace(this, point);
            _until = now + plan.waitSeconds;
        }

        public void Tick(float now, float seconds)
        {
            if (Finished) return;
            MeasureActivity(seconds);
            bool waitingToPlay = State == CustomerState.Exchange || State == CustomerState.Walk ||
                State == CustomerState.Play && !RoundActive;
            if (waitingToPlay && !_floor.IsExchanging(this))
            {
                _reservedTravel += seconds;
                if (_reservedTravel >= MaxReservedTravel)
                {
                    AbandonRoute(now, State == CustomerState.Exchange ? CustomerRouteTarget.Counter : CustomerRouteTarget.Cabinet,
                        "reserved-travel");
                    return;
                }
            }
            switch (State)
            {
                case CustomerState.Enter: Enter(now, seconds); break;
                case CustomerState.ChooseMachine: Choose(now, seconds); break;
                case CustomerState.Exchange:
                    if (MoveTo(_floor.QueuePosition(this), seconds))
                    {
                        _view.Face(_floor.ChangerPosition, seconds);
                        if (!_floor.IsExchanging(this))
                            _view.Wait(Mathf.Clamp01((now - _queuedAt) / Plan.waitSeconds));
                    }
                    break;
                case CustomerState.Walk: Walk(now, seconds); break;
                case CustomerState.Play:
                    if (RoundActive) TryFinishRound(now, true);
                    else StartRound(now);
                    break;
                case CustomerState.React: React(now); break;
                case CustomerState.Leave: WalkOut(seconds); break;
            }
        }

        internal void MeasureActivity(float seconds)
        {
            if (!_floor.MeasureRoutes) return;
            var activity = (CustomerFloor.VisitActivity)State;
            if (State == CustomerState.Enter && _waitingAtDoor && !_approachingDoor)
                activity = CustomerFloor.VisitActivity.WaitingDoor;
            if (State == CustomerState.ChooseMachine && _waitingAtMachine)
                activity = CustomerFloor.VisitActivity.WaitingMachine;
            if (activity != _activity)
            {
                _floor.RecordActivity(_activity, _activitySeconds);
                _activity = activity;
                _activitySeconds = 0f;
            }
            _activitySeconds += seconds;
        }

        float _ghostLeaveAt;

        public void FixedTick(float seconds)
        {
            if (_pilot == null) return;
            _pilot.Tick(seconds);
            if (_ghostLeaveAt > 0f || Cycle.State.today.ghostIncident == null || _floor.GhostIncidents != 0) return;
            var machine = _floor.Cabinet(MachineIndex).machine;
            if (machine.State != ClawState.Descending || !_floor.TryGhostIncident(this, _pilot.TargetPrize)) return;
            _ghostLeaveAt = Time.time + BalanceConfig.GhostIncidentReactionSeconds;
            _view.React("방금… 피했어요!", CustomerGesture.Frightened);
        }

        void Enter(float now, float seconds)
        {
            if (!Admitted)
            {
                if (now >= _until)
                {
                    _floor.RecordDoorTimeout();
                    if (_inDoorLine) _doorExit = Position + Vector3.back * 1.15f;
                    Leave(now);
                    return;
                }
                bool canEnter = _floor.CanEnter(this);
                if (!canEnter)
                {
                    if (_inDoorLine)
                    {
                        if (!_waitingAtDoor)
                        {
                            _waitingAtDoor = true;
                            _floor.RecordDoorWait();
                        }
                        if (MoveTo(_floor.DoorSpot(this), seconds, stayInLine: true))
                        {
                            _view.Face(Position + _floor.FacingDoor, seconds);
                            _view.Wait(Mathf.Clamp01(1f - (_until - now) / Plan.waitSeconds), outsideLine: true);
                        }
                    }
                    return;
                }
                _approachingDoor = true;
                if (!_atEntryOutside || _blockedSeconds >= 0.45f)
                {
                    var side = _floor.DoorSide(this, _entrySide);
                    if (side != _entrySide)
                    {
                        _entrySide = side;
                        _atEntryOutside = false;
                    }
                }
                if (!_atEntryOutside)
                {
                    if (!MoveTo(_floor.DoorOutside(_entrySide), seconds, throughDoor: true)) return;
                    _atEntryOutside = true;
                    _view.SetDoorStride(Vector3.forward * 0.7f);
                }
                if (!MoveTo(_floor.DoorInside(_entrySide), seconds, throughDoor: true)) return;
                _view.SetDoorStride(Vector3.zero);
                _floor.RemoveFromDoor(this);
                Admitted = true;
                _inDoorLine = false;
                _waitingAtDoor = false;
                _floor.RecordAdmission(Plan.kind);
            }
            var lookingSpot = _floor.LookingSpot(Plan);
            if (!_looked)
            {
                _lookSpotOccupied = _floor.ClearSpectatorSpace(this, lookingSpot) ? 0f : _lookSpotOccupied + seconds;
                if (_lookSpotOccupied >= LookSpotOccupiedSeconds)
                {
                    _floor.RecordRoute(CustomerRouteTarget.Looking, abandon: true);
                    SkipLooking();
                    return;
                }
            }
            if (!MoveTo(lookingSpot, seconds, targetKind: CustomerRouteTarget.Looking)) return;
            if (!_looked)
            {
                _looked = true;
                _until = now + Plan.lookSeconds;
            }
            if (now >= _until) State = CustomerState.ChooseMachine;
        }

        void SkipLooking()
        {
            _view.StopWalking();
            State = CustomerState.ChooseMachine;
        }

        void WalkOut(float seconds)
        {
            if (Admitted && !_atExitInside)
            {
                _exitSide = _floor.DoorSide(this, _exitSide);
                if (!MoveTo(_floor.DoorInside(_exitSide), seconds, throughDoor: true)) return;
                _atExitInside = true;
                _view.SetDoorStride(Vector3.back * 0.7f);
            }
            if (Admitted && !_crossedExit)
            {
                if (_blockedSeconds >= 0.45f) _exitSide = _floor.DoorSide(this, _exitSide);
                if (!MoveTo(_floor.DoorOutside(_exitSide), seconds, throughDoor: true)) return;
                _view.ReachDoor();
                _crossedExit = true;
            }
            if (!_atExitInside && _doorExit == null) _doorExit = Position + Vector3.back * 1.15f;
            if (!MoveTo(_doorExit ?? (_floor.DoorOutside(_exitSide) + Vector3.back * 1.15f), seconds)) return;
            Finish();
        }

        void Choose(float now, float seconds)
        {
            if (_noDisplay)
            {
                if (now >= _until) Leave(now);
                return;
            }

            if (_candidate < 0)
            {
                _candidate = _floor.Choose(Plan, _random, _skip);
                _skip = -1;
                _until = now + Plan.waitSeconds;
            }
            if (_candidate < 0)
            {
                _view.React("볼 게 없어요");
                _noDisplay = true;
                _until = now + BalanceConfig.NoDisplaySeconds;
                return;
            }

            if (_floor.Score(Plan, _candidate) <= 0f || now >= _until)
            {
                _floor.ReleaseWaitSpot(this, _candidate);
                _waitingAtMachine = false;
                _skip = _candidate;
                _candidate = -1;
                return;
            }
            if (!_floor.TryReserve(_candidate, this))
            {
                if (!_waitingAtMachine)
                {
                    _waitingAtMachine = true;
                    _floor.RecordMachineWait();
                    _nextLook = now + LookInterval();
                }
                if (now >= _nextLook)
                {
                    _nextLook = now + LookInterval();
                    int alternative = _floor.OpenAlternative(Plan, _candidate, Plan.budget - Wallet.PaidIn);
                    if (alternative >= 0 && _floor.TryReserve(alternative, this))
                    {
                        _floor.ReleaseWaitSpot(this, _candidate);
                        _candidate = alternative;
                        _floor.RecordSwitch();
                        TakeReservation(now);
                        return;
                    }
                }
                if (_floor.TryWaitSpot(this, _candidate, out var point) && MoveTo(point, seconds))
                {
                    _view.Face(_floor.Cabinet(_candidate).machine.transform.position, seconds);
                    WaitUntil(now);
                }
                return;
            }
            _floor.ReleaseWaitSpot(this, _candidate);
            TakeReservation(now);
        }

        float LookInterval() => 3f + ((uint)Plan.behaviorSeed % 201) * 0.01f;

        void TakeReservation(float now)
        {
            _waitingAtMachine = false;
            _view.Stand();
            _reservedAt = now;
            _reservedTravel = 0f;
            _leftCounter = true;
            MachineIndex = _candidate;
            _lastMachine = MachineIndex;
            _candidate = -1;
            PrepareNextRound(now, mustWalk: true);
        }

        void PrepareNextRound(float now, bool mustWalk)
        {
            if (Machine.broken) { ChooseAgain(now); return; }
            int missing = MissingCoins();
            if (missing > 0)
            {
                if (Wallet.Exchanged + BalanceConfig.BillWon > Plan.budget) { Leave(now); return; }
                State = CustomerState.Exchange;
                _queuedAt = now;
                _floor.JoinExchange(this);
                _view.React("");
            }
            else State = mustWalk ? CustomerState.Walk : CustomerState.Play;
        }

        int MissingCoins() => Machine.price - Machine.creditWon - Wallet.Coins * BalanceConfig.CoinWon;

        void WaitUntil(float now) => _view.Wait(Mathf.Clamp01(1f - (_until - now) / Plan.waitSeconds));

        internal void BeginExchange() => _view.BeginExchange();

        public void ExchangeFinished(float now, bool exchanged, bool accepting)
        {
            if (!exchanged)
            {
                Cycle.Ledger.noChangeDepartures++;
                Leave(now, "동전이 없어요");
            }
            else if (!accepting) Leave(now);
            else
            {
                _leftCounter = false;
                PrepareNextRound(now, mustWalk: true);
            }
        }

        void Walk(float now, float seconds)
        {
            if (Machine.broken) { ChooseAgain(now); return; }
            var cabinet = _floor.Cabinet(MachineIndex).machine;
            if (!_leftCounter)
            {
                if (!MoveTo(_floor.CounterExit, seconds, targetKind: CustomerRouteTarget.Counter)) return;
                _leftCounter = true;
            }
            if (!MoveTo(cabinet.standPoint.position, seconds)) return;
            _view.Face(cabinet.transform.position, seconds);
            State = CustomerState.Play;
        }

        void StartRound(float now)
        {
            if (Machine.broken) { ChooseAgain(now); return; }
            if (MissingCoins() > 0) { PrepareNextRound(now, mustWalk: false); return; }
            var cabinet = _floor.Cabinet(MachineIndex);
            if (cabinet.machine.State != ClawState.Idle) return;
            while (Machine.creditWon < Machine.price && Cycle.Economy.TryInsertCoin(Machine, Wallet))
            {
                _paidPerMachine.TryGetValue(Machine.id, out int previous);
                _paidPerMachine[Machine.id] = previous + BalanceConfig.CoinWon;
                cabinet.machine.clawAudio?.PlayCoinInsert();
            }
            if (!cabinet.machine.StartRound()) return;
            Cycle.Economy.TryStartPaidRound(Machine);
            cabinet.machine.PlayButtonPress();
            _floor.RecordRound(Plan.kind);
            if (!_played)
            {
                _played = true;
                Cycle.Ledger.playedVisits++;
            }

            _view.React("");
            _started = now;
            _idleAt = -1f;
            _roundPrizes = 0;
            _pilot = new CustomerClawPilot(cabinet, Plan, _random);
            _reservedTravel = 0f;
            _view.Play(cabinet.machine, _pilot);
        }

#if CLAW_STAGE2_PERF || UNITY_EDITOR
        internal void StartPerformance(int index)
        {
            Admitted = true;
            _reservedAt = Time.time;
            MachineIndex = _lastMachine = index;
            TickPerformance(Time.time);
        }

        internal void TickPerformance(float now)
        {
            TryFinishRound(now, true);
            if (RoundActive) return;
            // Keep the same four stations occupied without relying on random arrivals or an owner refill.
            while (MissingCoins() > 0)
            {
                Cycle.Economy.FillHopper();
                if (!Cycle.Economy.TryExchange(Wallet)) return;
            }
            State = CustomerState.Play;
            StartRound(now);
        }
#endif

        public void Award(PrizeState prize)
        {
            _roundPrizes++;
            PrizesWon++;
            var entry = Cycle.Ledger.ForMachine(Machine.id);
            entry.prizesOut++;
            entry.prizeCost += prize.cost;
        }

        public void TryFinishRound(float now, bool accepting)
        {
            if (!RoundActive) return;
            if (_ghostLeaveAt > 0f)
            {
                if (now >= _ghostLeaveAt) AbortRound(now);
                return;
            }
            var cabinet = _floor.Cabinet(MachineIndex);
            if (cabinet.machine.State != ClawState.Idle) return;
            if (_idleAt < 0f) _idleAt = now;
            if (!cabinet.AllPrizesSleeping && now - _idleAt < BalanceConfig.RoundPrizeWait) return;
            EndRound(now);
            if (!accepting) Leave(now);
        }

        public void AbortRound(float now)
        {
            if (!RoundActive) return;
            _floor.Cabinet(MachineIndex).machine.ReturnHomeImmediately();
            if (_ghostLeaveAt > 0f)
            {
                MeasureRound(now);
                Leave(now, "여기서 나갈래요", frightened: true);
                return;
            }
            EndRound(now);
            Leave(now);
        }

        void EndRound(float now)
        {
            MeasureRound(now);
            if (_roundPrizes > 0)
            {
                _failures = 0;
                CustomerRules.ChangeReputation(Cycle.State, BalanceConfig.SuccessReputation);
                _view.React("뽑았다!", CustomerGesture.Clap);
            }
            else if (++_failures == BalanceConfig.TapAfterFailures)
            {
                Machine.glass = Mathf.Max(BalanceConfig.MinGlass, Machine.glass - BalanceConfig.TapGlassWear);
                _view.React("툭!", CustomerGesture.Hit);
            }
            else _view.React("아깝다…", CustomerGesture.Sigh);
            _until = now + BalanceConfig.Between(_random, BalanceConfig.ReactMin, BalanceConfig.ReactMax);
            State = CustomerState.React;
        }

        void MeasureRound(float now)
        {
            _pilot = null;
            float occupied = now - _started;
            Cycle.Ledger.customerRoundSeconds += occupied;
            Cycle.Ledger.ForMachine(Machine.id).roundSeconds += occupied;
        }

        void React(float now)
        {
            if (now < _until) return;
            int patience = BalanceConfig.Customer(Plan.kind).Patience;
            int remaining = Plan.budget - Wallet.PaidIn;
            int better = _floor.BetterMachine(Plan, MachineIndex);
            bool switchMachine = better >= 0 && remaining >= _floor.Machine(better).price;
            int nextPrice = switchMachine ? _floor.Machine(better).price : Machine.price;
            if (!CustomerRules.CanContinue(remaining, nextPrice, _failures, patience, _roundPrizes > 0, _random.NextDouble()))
            {
                Leave(now);
                return;
            }

            if (switchMachine)
            {
                ChooseAgain(now);
                _candidate = better;
                _until = now + Plan.waitSeconds;
            }
            else PrepareNextRound(now, mustWalk: false);
        }

        void ChooseAgain(float now)
        {
            _skip = MachineIndex;
            _floor.CancelExchange(this);
            ReleaseReservation(now);
            _candidate = -1;
            State = CustomerState.ChooseMachine;
            _view.React("");
        }

        public void Leave(float now, string message = "", bool frightened = false)
        {
            if (State == CustomerState.Leave) return;
            _floor.RemoveFromDoor(this);
            _floor.ReleaseWaitSpot(this, _candidate);
            _floor.CancelExchange(this);
            ReleaseReservation(now);
            Cycle.Economy.Leave(Wallet, _lastMachine);
            bool exhausted = !frightened && _failures >= BalanceConfig.Customer(Plan.kind).Patience;
            if (!frightened)
                CustomerRules.RecordDeparture(Cycle.State, Cycle.Ledger, PrizesWon, exhausted, _lastMachine, _paidPerMachine);
            bool angry = exhausted && PrizesWon == 0;
            if (angry) message = "그만할래요";
            _view.React(message, angry ? CustomerGesture.Angry : CustomerGesture.Idle);
            State = CustomerState.Leave;
        }

        void ReleaseReservation(float now)
        {
            if (MachineIndex < 0) return;
            float occupied = now - _reservedAt;
            Cycle.Ledger.customerOccupiedSeconds += occupied;
            Cycle.Ledger.ForMachine(Machine.id).occupiedSeconds += occupied;
            _floor.Release(MachineIndex, this);
            MachineIndex = -1;
        }

        public void Finish()
        {
            if (Finished) return;
            if (_floor.MeasureRoutes) _floor.RecordActivity(_activity, _activitySeconds);
            _floor.RemoveFromDoor(this);
            Finished = true;
            _view.Remove();
        }

        bool MoveTo(Vector3 destination, float seconds, bool stayInLine = false, CustomerRouteTarget? targetKind = null,
            bool throughDoor = false)
        {
            destination.y = 0f;
            var kind = targetKind ?? (State switch
            {
                CustomerState.Exchange => CustomerRouteTarget.Counter,
                CustomerState.Walk => CustomerRouteTarget.Cabinet,
                CustomerState.ChooseMachine => CustomerRouteTarget.WaitSpot,
                _ => CustomerRouteTarget.Door
            });
            if (_routeTarget != kind || _routeDone && _destination != destination)
            {
                _routeTarget = kind;
                _routeSeconds = 0f;
                _routeDone = _retried = false;
                _noProgress = 0f;
                _bestDistance = Vector3.Distance(Position, destination);
            }
            if (!_routeDone && _routeSeconds <= 20f && _routeSeconds + seconds > 20f)
                _floor.RecordRoute(kind, slow: true);
            if (!_routeDone) _routeSeconds += seconds;
            float distanceToGoal = Vector3.Distance(Position, destination);
            if (distanceToGoal <= _bestDistance - 0.14f)
            {
                _bestDistance = distanceToGoal;
                _noProgress = 0f;
            }
            if (!_routeDone) _noProgress += seconds;
            var retryDelay = _path.Count == 0 && _destination == destination ? 0.8f :
                kind == CustomerRouteTarget.Looking ? LookRouteStallSeconds : RetryAfter;
            bool retry = _noProgress >= retryDelay;
            if (retry && !stayInLine && (_retried || kind == CustomerRouteTarget.Looking))
            {
                AbandonRoute(Time.time, kind, _path.Count == 0 ? "no-path" : "no-progress");
                return false;
            }
            if (_destination != destination || retry)
            {
                _destination = destination;
                _pathIndex = 0;
                _blockedSeconds = 0f;
                if (retry)
                {
                    _retried = true;
                    _noProgress = 0f;
                    _floor.RecordRoute(kind, retry: true);
                }
                if (!_floor.Navigation.FindPath(Position, destination, _path))
                    _floor.RecordRoute(kind, failed: true);
            }
            if (_path.Count == 0)
            {
                _blockedSeconds += seconds;
                _view.StopWalking();
                return false;
            }
            if (_pathIndex >= _path.Count) return true;
            var from = Position;
            var target = _path[_pathIndex];
            float remaining = Vector3.Distance(from, target);
            bool final = _pathIndex + 1 == _path.Count;
            bool passThrough = final && throughDoor;
            float space = throughDoor ? _floor.DoorWalkSpace(from) : CustomerFloor.WalkingSpace;
            bool reached = passThrough
                ? remaining <= 0.12f && (Mathf.Abs(target.x - from.x) <= 0.016f || target.z > _floor.Outside.z + 0.10f)
                : remaining <= 0.021f;
            if (reached)
            {
                if (final && !passThrough && !_floor.ClearOfPeople(this, target)) return false;
                _pathIndex++;
                if (final)
                {
                    _routeDone = true;
                    if (!passThrough)
                    {
                        _motionSpeed = 0f;
                        _view.MoveStep(target, target, 0f, seconds);
                    }
                }
                return final;
            }
            float targetSpeed = final && !passThrough
                ? _walkingSpeed * Mathf.Clamp(remaining / 0.48f, 0.18f, 1f) : _walkingSpeed;
            _motionSpeed = Mathf.MoveTowards(_motionSpeed, targetSpeed, 5f * seconds);
            var next = Vector3.MoveTowards(from, target, _motionSpeed * seconds);
            if (!_floor.Navigation.CanWalk(from, next) || !_floor.ClearOfPeople(this, next, space))
            {
                _blockedSeconds += seconds;
                if (!stayInLine && _blockedSeconds >= 0.75f) TryDetour(from, target, space);
                _motionSpeed = 0f;
                _view.StopWalking();
                return false;
            }
            else _blockedSeconds = Mathf.Max(0f, _blockedSeconds - seconds * 2f);
            float distance = Vector3.Distance(next, from);
            _view.MoveStep(next, target, distance / Mathf.Max(0.0001f, seconds), seconds);
            return false;
        }

        void TryDetour(Vector3 from, Vector3 target, float space)
        {
            var forward = (target - from).normalized;
            var side = Vector3.Cross(Vector3.up, forward);
            for (int i = 0; i < 6; i++)
            {
                float along = i < 2 ? 0.3f : i < 4 ? 0f : -0.45f;
                var via = from + side * (i % 2 == 0 ? 0.72f : -0.72f) + forward * along;
                if (!_floor.Navigation.CanWalk(from, via) || !_floor.ClearOfPeople(this, via, space)) continue;
                var goal = _destination.Value;
                bool found = _floor.Navigation.FindPath(via, goal, _path);
                if (found) _path.Insert(0, via);
                else _floor.Navigation.FindPath(from, goal, _path);
                _pathIndex = 0;
                _blockedSeconds = 0f;
                return;
            }
        }

        void AbandonRoute(float now, CustomerRouteTarget target, string reason)
        {
            _floor.RecordRoute(target, abandon: true);
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            Debug.Log($"[CustomerRoute] visit={Plan.arrivalOrder} state={State} target={target} machine={MachineIndex} result={reason} elapsed={_routeSeconds:F2} at={Position} goal={_destination}");
#endif
            _destination = null;
            _routeDone = true;
            if (State == CustomerState.Leave) { Finish(); return; }
            if (State == CustomerState.Enter && Admitted && target == CustomerRouteTarget.Looking)
            {
                SkipLooking();
                return;
            }
            if (++_routeAbandons < 3 && MachineIndex >= 0) { ChooseAgain(now); return; }
            if (_inDoorLine) _doorExit = Position + Vector3.back * 1.15f;
            Leave(now);
        }
    }
}
