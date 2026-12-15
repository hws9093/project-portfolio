using System;
using System.Collections.Generic;
using UnityEngine;

namespace Claw
{
    public enum CustomerRouteTarget { Door, Looking, Counter, Cabinet, WaitSpot }

    public sealed class CustomerFloor
    {
        const float DoorSpacing = 0.7f;
        const float DoorLaneOffset = 0.51f;
        const float DoorPassingSpace = 0.50f;
        internal const float WalkingSpace = 0.52f;
        readonly ShopRun _shop;
        public Transform ViewCamera { get; }
        readonly CustomerAgent[] _reservations;
        readonly int[] _admittedByKind = new int[BalanceConfig.Customers.Count];
        readonly int[] _roundsByKind = new int[BalanceConfig.Customers.Count];
        readonly List<CustomerAgent> _visits = new();
        readonly List<CustomerAgent> _changeQueue = new();
        readonly List<CustomerAgent> _doorQueue = new();
        readonly List<(int index, float score)> _scores = new();
        readonly CustomerAgent[,] _cabinetQueue;
        readonly Vector3[,] _cabinetWaitSpots;
        readonly Vector3[,] _occupiedWaitSpots;
        readonly Vector3[] _counterQueue;
        readonly Vector3[] _lookingSpots;
        readonly Vector3 _counter;
        readonly float _frontZ;
        readonly Vector3 _doorLine;
        Vector3 DoorLineHead => Outside + Vector3.forward * 0.20f + _doorLine * 0.88f;
        internal Vector3 FacingDoor => -_doorLine;
        public CustomerNavigation Navigation { get; }
        public int MachineWaits { get; private set; }
        public int MachineSwitches { get; private set; }
        public int DoorWaits { get; private set; }
        public bool MeasureRoutes { get; set; }
        public enum VisitActivity { Enter, ChooseMachine, Exchange, Walk, Play, React, Leave, WaitingDoor, WaitingMachine }
        readonly (int count, double totalSeconds, float maxSeconds)[] _activity = new (int, double, float)[9];
        readonly (int failedPaths, int over20Seconds, int retries, int abandons)[] _routes = new (int, int, int, int)[5];
        public (int Count, double TotalSeconds, float MaxSeconds) Activity(VisitActivity activity) => _activity[(int)activity];
        public (int FailedPaths, int Over20Seconds, int Retries, int Abandons) Routes(CustomerRouteTarget target) => _routes[(int)target];
        internal void RecordActivity(VisitActivity activity, float seconds)
        {
            if (seconds <= 0f) return;
            ref var value = ref _activity[(int)activity];
            value.count++;
            value.totalSeconds += seconds;
            value.maxSeconds = Mathf.Max(value.maxSeconds, seconds);
        }
        internal void RecordRoute(CustomerRouteTarget target, bool failed = false, bool slow = false, bool retry = false, bool abandon = false)
        {
            if (!MeasureRoutes) return;
            ref var value = ref _routes[(int)target];
            if (failed) value.failedPaths++;
            if (slow) value.over20Seconds++;
            if (retry) value.retries++;
            if (abandon) value.abandons++;
        }
        public IReadOnlyList<CustomerAgent> OutsideQueue => _doorQueue;
        CustomerAgent _exchanging;
        float _exchangeUntil;
        int _nextArrival;

        public CustomerFloor(ShopRun shop)
        {
            _shop = shop;
            ViewCamera = shop.cameraRig.eye.transform;
            _reservations = new CustomerAgent[shop.cabinets.Length];
            var room = shop.doorSwitch.parent;
            Navigation = new CustomerNavigation(room, shop.cabinets);
            _frontZ = Outside.z + 0.65f;
            _lookingSpots = new Vector3[BalanceConfig.ShopCapacity];
            for (int i = 0; i < _lookingSpots.Length; i++)
            {
                // Keep spectators away from the mouth of the doorway while the party looks around.
                float side = i % 2 == 0 ? -1f : 1f;
                int row = i / 2;
                _lookingSpots[i] = Navigation.NearestClear(new Vector3(Outside.x + side * (row % 2 == 0 ? 1.83f : 1.22f),
                    0f, _frontZ + 2.55f + row * 0.95f));
            }
            _cabinetQueue = new CustomerAgent[_reservations.Length, 2];
            _cabinetWaitSpots = new Vector3[_reservations.Length, 2];
            _occupiedWaitSpots = new Vector3[_reservations.Length, 2];
            for (int i = 0; i < _reservations.Length; i++)
            {
                var machine = Cabinet(i).machine;
                for (int side = 0; side < 2; side++)
                {
                    var stand = machine.standPoint.position;
                    _cabinetWaitSpots[i, side] = stand + machine.transform.right * (side == 0 ? 0.9f : -0.9f)
                        - machine.transform.forward * 0.32f;
                }
            }
            _counter = Navigation.NearestClear(shop.changer.transform.TransformPoint(Vector3.back * 0.72f));
            var line = -shop.changer.transform.forward;
            var counterLine = line;
            float best = -1f;
            foreach (var direction in new[] { shop.changer.transform.right, -shop.changer.transform.right, line })
            {
                float length = FreeLine(_counter, direction, 5f);
                if (length <= best) continue;
                best = length;
                counterLine = direction;
                if (length >= 2.1f) break;
            }
            _counterQueue = BuildCounterQueue(counterLine);
            // CustomerEntrance is 0.65 m outside the facade. The line is 0.45 m out.
            var lineStart = Outside + Vector3.forward * 0.20f;
            _doorLine = FreeLine(lineStart + Vector3.right * 0.88f, Vector3.right, 5f) >=
                FreeLine(lineStart - Vector3.right * 0.88f, Vector3.left, 5f) ? Vector3.right : Vector3.left;
        }

        Vector3[] BuildCounterQueue(Vector3 direction)
        {
            var points = new Vector3[_reservations.Length];
            points[0] = _counter;
            for (int i = 1; i < points.Length; i++)
            {
                var previous = points[i - 1];
                var left = Vector3.Cross(Vector3.up, direction);
                points[i] = previous;
                foreach (var turn in new[] { direction, left, -left, -direction })
                {
                    var next = previous + turn * 0.72f;
                    if (!Navigation.CanWalk(previous, next)) continue;
                    bool used = false;
                    for (int j = 0; j < i; j++) used |= (next - points[j]).sqrMagnitude < 0.25f;
                    if (used) continue;
                    points[i] = next;
                    direction = turn;
                    break;
                }
            }
            return points;
        }

        float FreeLine(Vector3 start, Vector3 direction, float max)
        {
            for (float length = 0.7f; length <= max; length += 0.7f)
                if (!Navigation.CanWalk(start, start + direction * length)) return length - 0.7f;
            return max;
        }

        public DayCycle Cycle => _shop.Cycle;
        public IReadOnlyList<CustomerAgent> Visits => _visits;
        public int GhostIncidents { get; private set; }
        public int? GhostIncidentCustomerOrder { get; private set; }
        public int? GhostIncidentMachineId { get; private set; }

        internal bool TryGhostIncident(CustomerAgent visit, Prize prize)
        {
            var plan = Cycle.State.today.ghostIncident;
            if (plan == null || GhostIncidents != 0 || prize == null || prize.Won ||
                visit.MachineIndex < 0 || Cycle.Phase is not (DayPhase.Open or DayPhase.Closing)) return false;
            var machine = Machine(visit.MachineIndex);
            if (!GhostDirector.CanPossess(machine)) return false;
            double hour = Cycle.TradingHour;
            bool preferred = visit.Plan.arrivalOrder == plan.customerOrder && machine.id == plan.machineId;
            bool noMoreArrivals = _nextArrival >= Cycle.State.today.schedule.Length;
            if (Cycle.Phase == DayPhase.Open && !noMoreArrivals &&
                (hour < plan.earliestHour || (!preferred && hour < plan.earliestHour + BalanceConfig.GhostIncidentGraceHours)))
                return false;
            if (Cycle.Phase == DayPhase.Open && noMoreArrivals && hour < plan.earliestHour &&
                !preferred && HasPreferredVisit(plan, visit)) return false;

            var definition = Cycle.Story.FindGhost(plan.ghostId);
            if (definition == null) return false;
            var cabinet = Cabinet(visit.MachineIndex);
            var resistance = prize.gameObject.AddComponent<PossessedPrize>();
            resistance.machine = cabinet.machine;
            var record = Cycle.State.ghosts.Find(ghost => ghost.ghostId == plan.ghostId);
            resistance.Configure(definition, record?.strength ?? 0);
            if (!resistance.canDodge) resistance.Configure(BuiltInGhosts.CoinChild(), record?.strength ?? 0);
            resistance.HopAwayFromClaw();
            resistance.enabled = false;
            UnityEngine.Object.Destroy(resistance);
            GhostIncidents++;
            GhostIncidentCustomerOrder = visit.Plan.arrivalOrder;
            GhostIncidentMachineId = machine.id;
            _shop.PresentGhostIncident();
            return true;
        }

        bool HasPreferredVisit(DayGhostIncident plan, CustomerAgent current)
        {
            foreach (var visit in _visits)
                if (visit != current && visit.Plan.arrivalOrder == plan.customerOrder && visit.State != CustomerState.Leave &&
                    (visit.MachineIndex < 0 || Machine(visit.MachineIndex).id == plan.machineId)) return true;
            return false;
        }
        public Vector3 Outside => _shop.CustomerEntrance;
        public Vector3 LookingSpot(CustomerPlan plan)
            => _lookingSpots[plan.arrivalOrder % _lookingSpots.Length];
        public Vector3 EntryInside => DoorInside(1f);
        public Vector3 ExitInside => DoorInside(-1f);
        internal Vector3 DoorInside(float side) => Outside + new Vector3(side * DoorLaneOffset, 0f, 1.35f);
        internal Vector3 DoorOutside(float side) => Outside + Vector3.right * (side * DoorLaneOffset);
        internal float DoorSide(CustomerAgent visit, float preferred)
        {
            bool LaneClear(float side) =>
                ClearSpace(visit, DoorInside(side), false, DoorPassingSpace, DoorOutside(side));
            return !LaneClear(preferred) && LaneClear(-preferred) ? -preferred : preferred;
        }
        internal float DoorWalkSpace(Vector3 position)
        {
            // Keep the normal safety margin away from the doorway.
            return Mathf.Abs(position.x - Outside.x) <= 1.2f && Mathf.Abs(position.z - _frontZ) <= 1.05f
                ? DoorPassingSpace : WalkingSpace;
        }
        public Vector3 Counter => _counter;
        public Vector3 CounterExit => _counter + _shop.changer.transform.forward * -0.76f;
        public Vector3 ChangerPosition => _shop.changer.transform.position;
        public Vector3 DoorSpot(int bodyIndex) => DoorLineHead + _doorLine * (bodyIndex * DoorSpacing);
        public Vector3 DoorDeparture => DoorOutside(-1f) + Vector3.back * 1.15f;
        internal bool CanEnter(CustomerAgent visit) => _doorQueue.Count > 0 && _doorQueue[0] == visit &&
            CustomerRules.CanAdmitParty(OccupancyCount);
        internal Vector3 DoorSpot(CustomerAgent visit)
        {
            int bodiesAhead = 0;
            float progress = 0f;
            foreach (var ahead in _doorQueue)
            {
                if (ahead == visit) break;
                bodiesAhead += ahead.BodyCount;
                progress = Mathf.Max(progress, DoorProgress(ahead.BodyPosition(ahead.BodyCount - 1)) + DoorSpacing);
            }
            return DoorLineHead + _doorLine * Mathf.Max(bodiesAhead * DoorSpacing, progress);
        }

        float DoorProgress(Vector3 position) => Vector3.Dot(position - DoorLineHead, _doorLine);

        Vector3 DoorSpawn()
        {
            float progress = 0f;
            foreach (var visit in _visits)
            {
                if (visit.Finished) continue;
                for (int i = 0; i < visit.BodyCount; i++)
                {
                    var body = visit.BodyPosition(i);
                    if (Mathf.Abs(body.z - DoorLineHead.z) < DoorSpacing)
                        progress = Mathf.Max(progress, DoorProgress(body) + DoorSpacing);
                }
            }
            int reservedBodies = 0;
            foreach (var visit in _doorQueue) reservedBodies += visit.BodyCount;
            return DoorLineHead + _doorLine * Mathf.Max(progress, reservedBodies * DoorSpacing);
        }
        internal void RemoveFromDoor(CustomerAgent visit) => _doorQueue.Remove(visit);
        internal void RecordDoorWait() => DoorWaits++;
        internal void RecordSwitch() => MachineSwitches++;
        public bool Exchanging => _exchanging != null;
        internal bool IsExchanging(CustomerAgent visit) => _exchanging == visit;
        public bool HasRounds => _visits.Exists(visit => visit.RoundActive);
        public int TurnedAway { get; private set; }

        public int AdmittedVisits(CustomerKind kind) => _admittedByKind[(int)kind];
        public int RoundsPlayed(CustomerKind kind) => _roundsByKind[(int)kind];

        internal void RecordAdmission(CustomerKind kind)
        {
            _admittedByKind[(int)kind]++;
            Cycle.Ledger.admittedVisits++;
        }

        internal void RecordRound(CustomerKind kind)
        {
            _roundsByKind[(int)kind]++;
            Cycle.Ledger.customerPlays++;
        }

        internal void RecordDoorTimeout() => TurnedAway++;

        public int OccupancyCount
        {
            get
            {
                int count = 0;
                foreach (var visit in _visits)
                    if (visit.Admitted && !visit.Finished) count++;
                return count;
            }
        }

        // Includes spectators for visual and performance measurements.
        public int PeopleInside
        {
            get
            {
                int count = 0;
                foreach (var visit in _visits)
                    if (visit.Admitted && !visit.Finished) count += visit.Plan.groupSize;
                return count;
            }
        }

        public bool HasReservation(int index) => _reservations[index] != null;
        public CustomerAgent Reservation(int index) => _reservations[index];
        public ShopPrizes Cabinet(int index) => _shop.cabinets[index];
        public MachineState Machine(int index) => Cycle.State.machines[index];

        public void TickOpen(float now, float seconds)
        {
#if CLAW_STAGE2_PERF || UNITY_EDITOR
            if (_performance)
            {
                foreach (var visit in _visits) visit.TickPerformance(now);
                return;
            }
#endif
            var plans = Cycle.State.today.schedule;
            while (_nextArrival < plans.Length && plans[_nextArrival].arrivalHour <= Cycle.TradingHour)
            {
                var plan = plans[_nextArrival++];
                if (plan.arrivalHour > BalanceConfig.LastArrivalHour) continue;
                bool queue = _doorQueue.Count != 0 || !CustomerRules.CanAdmitParty(OccupancyCount) ||
                    !ClearSpace(null, Outside, false);
                var spawn = queue ? DoorSpawn() : Outside;
                var view = new CustomerPartyView(_shop.transform, _shop.CustomerModel(plan.kind), _shop.hud.font,
                    spawn, plan, ViewCamera, queue ? FacingDoor * DoorSpacing : Vector3.zero);
                var visit = new CustomerAgent(this, plan, view, now, queue);
                _visits.Add(visit);
                _doorQueue.Add(visit);
            }

            foreach (var machine in Cycle.State.machines)
                if (machine.broken) Cycle.Ledger.ForMachine(machine.id).brokenSeconds += seconds;
            TickExchange(now, true);
            foreach (var visit in _visits) visit.Tick(now, seconds);
            RemoveFinished();
        }

#if CLAW_STAGE2_PERF || UNITY_EDITOR
        bool _performance;
        public bool IsMeasuringFrames => _performance;

        public void StartPerformanceFixture()
        {
            _performance = true;
            for (int i = 0; i < 4; i++)
            {
                var plan = CustomerSpawner.Sample(BalanceConfig.Customer(CustomerKind.Student),
                    DaySeed.Random(0, 1, "perf", i), i, BalanceConfig.OpenHour);
                plan.groupSize = 2;
                var cabinet = Cabinet(i).machine;
                var view = new CustomerPartyView(_shop.transform, _shop.CustomerModel(plan.kind), _shop.hud.font,
                    cabinet.standPoint.position, plan, ViewCamera);
                view.Face(cabinet.transform.position);
                var visit = new CustomerAgent(this, plan, view, Time.time);
                _reservations[i] = visit;
                _visits.Add(visit);
                RecordAdmission(plan.kind);
                visit.StartPerformance(i);
            }
        }
#endif

        public void TickClosingRounds(float now, float seconds)
        {
            TickExchange(now, false);
            foreach (var visit in _visits)
            {
                visit.TryFinishRound(now, false);
                if (visit.State == CustomerState.Leave) visit.Tick(now, seconds);
                else visit.MeasureActivity(seconds);
            }
            RemoveFinished();
        }

        public void TickDepartures(float now, float seconds)
        {
            foreach (var visit in _visits)
            {
                visit.Leave(now);
                visit.Tick(now, seconds);
            }
            RemoveFinished();
        }

        public void ForceRoundEnd(float now)
        {
            foreach (var visit in _visits) visit.AbortRound(now);
        }

        public void ForceDepartures(float now)
        {
            foreach (var visit in _visits)
            {
                visit.Leave(now);
                visit.Finish();
            }
            RemoveFinished();
        }

        public void FixedTick(float seconds)
        {
            foreach (var visit in _visits) visit.FixedTick(seconds);
        }

        void RemoveFinished() => _visits.RemoveAll(visit => visit.Finished);

        public bool TryReserve(int index, CustomerAgent visit)
        {
            if (_reservations[index] != null || _shop.OwnerBlocks(index)) return false;
            _reservations[index] = visit;
            return true;
        }

        public void Release(int index, CustomerAgent visit)
        {
            if (index >= 0 && _reservations[index] == visit) _reservations[index] = null;
        }

        public float Score(CustomerPlan plan, int index)
        {
            if (_shop.OwnerBlocks(index)) return 0f;
            var machine = Machine(index);
            var kind = ShopSlotKind.Inner;
            foreach (var slot in Cycle.State.slots)
                if (slot.slotId == machine.slotId) { kind = slot.kind; break; }
            int angry = 0;
            foreach (var entry in Cycle.Ledger.perMachine)
                if (entry.machineId == machine.id) { angry = entry.angry; break; }
            return CustomerRules.MachineScore(plan, machine, kind, angry);
        }

        public int Choose(CustomerPlan plan, System.Random random, int skip)
        {
            var scored = _scores;
            scored.Clear();
            for (int i = 0; i < _reservations.Length; i++)
            {
                float score = CustomerRules.SelectionScore(Score(plan, i), HasReservation(i));
                if (i != skip && score > 0f) scored.Add((i, score));
            }
            scored.Sort((a, b) =>
            {
                int score = b.score.CompareTo(a.score);
                return score == 0 ? a.index.CompareTo(b.index) : score;
            });
            int count = Math.Min(scored.Count, BalanceConfig.CustomerChoices);
            if (count == 0) return -1;
            float total = 0f;
            for (int i = 0; i < count; i++) total += scored[i].score;
            double ticket = random.NextDouble() * total;
            for (int i = 0; i < count - 1; i++)
            {
                ticket -= scored[i].score;
                if (ticket < 0d) return scored[i].index;
            }
            return scored[count - 1].index;
        }

        public int BetterMachine(CustomerPlan plan, int current)
        {
            float minimum = Score(plan, current) * BalanceConfig.SwitchAppeal;
            float best = 0f;
            int result = -1;
            for (int i = 0; i < _reservations.Length; i++)
            {
                if (i == current || Machine(i).price > plan.budget) continue;
                float score = Score(plan, i);
                if (score < minimum || score <= best) continue;
                best = score;
                result = i;
            }
            return result;
        }

        public void JoinExchange(CustomerAgent visit) => _changeQueue.Add(visit);
        public void CancelExchange(CustomerAgent visit)
        {
            _changeQueue.Remove(visit);
            if (_exchanging == visit) _exchanging = null;
        }

        public Vector3 QueuePosition(CustomerAgent visit)
        {
            int index = Math.Max(0, _changeQueue.IndexOf(visit));
            return CounterQueueSpot(index);
        }

        public int CounterQueueLength => _counterQueue.Length;
        public Vector3 CounterQueueSpot(int index) => _counterQueue[Math.Min(index, _counterQueue.Length - 1)];

        public bool TryGetWaitSpot(int cabinet, int side, bool rear, out Vector3 point)
        {
            point = _cabinetWaitSpots[cabinet, side];
            if (rear) point -= Cabinet(cabinet).machine.transform.forward * 0.56f;
            return point.z >= _frontZ + 0.26f && Navigation.CanWalk(point, point);
        }

        internal bool TryWaitSpot(CustomerAgent visit, int cabinet, out Vector3 point)
        {
            for (int i = 0; i < 2; i++)
            {
                if (_cabinetQueue[cabinet, i] == visit)
                {
                    point = _occupiedWaitSpots[cabinet, i];
                    return true;
                }
                if (_cabinetQueue[cabinet, i] != null) continue;
                if ((!TryGetWaitSpot(cabinet, i, false, out point) || !CanWaitAt(visit, cabinet, point)) &&
                    (!TryGetWaitSpot(cabinet, i, true, out point) || !CanWaitAt(visit, cabinet, point))) continue;
                _cabinetQueue[cabinet, i] = visit;
                _occupiedWaitSpots[cabinet, i] = point;
                return true;
            }
            point = default;
            return false;
        }

        bool CanWaitAt(CustomerAgent visit, int cabinet, Vector3 point)
        {
            if (!ClearOfPeople(visit, point)) return false;
            for (int slot = 0; slot < _reservations.Length; slot++)
            {
                if (slot != cabinet && (Cabinet(slot).machine.standPoint.position - point).sqrMagnitude < 0.25f) return false;
                for (int i = 0; i < 2; i++)
                    if (_cabinetQueue[slot, i] != null &&
                        (_occupiedWaitSpots[slot, i] - point).sqrMagnitude < 0.25f) return false;
            }
            return true;
        }

        internal void RecordMachineWait() => MachineWaits++;

        internal void ReleaseWaitSpot(CustomerAgent visit, int cabinet)
        {
            if (cabinet < 0) return;
            for (int i = 0; i < 2; i++)
                if (_cabinetQueue[cabinet, i] == visit) _cabinetQueue[cabinet, i] = null;
        }

        internal int OpenAlternative(CustomerPlan plan, int chosen, int wallet)
        {
            float minimum = Score(plan, chosen) * CustomerRules.AlternativeRatio;
            float best = 0f;
            int result = -1;
            for (int i = 0; i < _reservations.Length; i++)
            {
                if (i == chosen || HasReservation(i) || Machine(i).price > wallet) continue;
                float score = Score(plan, i);
                if (score < minimum || score <= best) continue;
                best = score;
                result = i;
            }
            return result;
        }

        internal bool ClearOfPeople(CustomerAgent visit, Vector3 candidate, float space = WalkingSpace) =>
            ClearSpace(visit, candidate, true, space);
        internal bool ClearSpectatorSpace(CustomerAgent visit, Vector3 candidate) => ClearSpace(visit, candidate, false);

        bool ClearSpace(CustomerAgent visit, Vector3 candidate, bool allowRetreat, float space = WalkingSpace, Vector3? origin = null)
        {
            static float Distance(Vector3 a, Vector3 b)
            {
                var delta = a - b;
                return delta.x * delta.x + delta.z * delta.z;
            }
            // A step can always increase an already-small gap but cannot make it smaller.
            var start = origin ?? (allowRetreat ? visit.Position : candidate);
            bool Blocks(Vector3 other, float spaceSquared)
            {
                var movement = candidate - start;
                float along = (other.x - start.x) * movement.x + (other.z - start.z) * movement.z;
                if (allowRetreat && along <= 0f && Distance(start, other) < spaceSquared && Distance(start, other) < Distance(candidate, other))
                    return false;
                float progress = movement.sqrMagnitude > 0f ? Mathf.Clamp01(along / movement.sqrMagnitude) : 0f;
                return Distance(start + movement * progress, other) < spaceSquared;
            }
            if (Blocks(_shop.player.transform.position, space * space)) return false;
            foreach (var other in _visits)
            {
                if (other == visit || other.Finished) continue;
                for (int i = 0; i < other.BodyCount; i++)
                    if (Blocks(other.BodyPosition(i), WalkingSpace * WalkingSpace)) return false;
            }
            return true;
        }

        void TickExchange(float now, bool accepting)
        {
            if (_exchanging != null)
            {
                if (now < _exchangeUntil) return;
                var finished = _exchanging;
                _exchanging = null;
                _changeQueue.Remove(finished);
                bool exchanged = Cycle.Economy.TryExchange(finished.Wallet);
                finished.ExchangeFinished(now, exchanged, accepting);
            }
            if (!accepting || _shop.IsExchanging || _changeQueue.Count == 0) return;
            var next = _changeQueue[0];
            if (!next.AtCounter) return;
            if (Cycle.State.coins.hopper < BalanceConfig.CoinsPerBill)
            {
                _changeQueue.RemoveAt(0);
                next.ExchangeFinished(now, false, true);
                return;
            }
            _exchanging = next;
            _exchangeUntil = now + BalanceConfig.ExchangeSeconds;
            next.BeginExchange();
        }
    }
}
