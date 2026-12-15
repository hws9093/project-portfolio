using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Claw.Tests
{
    public sealed class CustomerFlowPlayTests
    {
        delegate bool WalkRoute(Vector3 destination, float seconds, bool stayInLine, CustomerRouteTarget? target, bool throughDoor);

        [UnityTest, Timeout(120000)]
        public IEnumerator ShopRoutesReachEveryStationForOneVisitor() => WalkActualShop(1);

        [UnityTest, Timeout(120000)]
        public IEnumerator ShopRoutesReachEveryStationWithTwelveVisitors() => WalkActualShop(BalanceConfig.ShopCapacity);

        static IEnumerator WalkActualShop(int concurrency)
        {
            yield return StageTwoPlayTests.LoadMorning();
            var shop = StageTwoPlayTests.Current;
            Assert.That(shop.gameObject.scene.name, Is.EqualTo(ShopLaunch.ShopScene));
            shop.player.Teleport(new Vector3(4.7f, 0f, 4.7f), Quaternion.identity);
            var floor = shop.Customers;
            var routes = new List<(string label, Vector3 goal, CustomerRouteTarget kind)>();
            for (int i = 0; i < shop.cabinets.Length; i++)
            {
                routes.Add(($"기계 {i + 1}", shop.cabinets[i].machine.standPoint.position, CustomerRouteTarget.Cabinet));
                int spots = 0;
                for (int side = 0; side < 2; side++)
                for (int rear = 0; rear < 2; rear++)
                {
                    if (!floor.TryGetWaitSpot(i, side, rear != 0, out var point)) continue;
                    routes.Add(($"기계 {i + 1} 대기 {side}/{rear}", point, CustomerRouteTarget.WaitSpot));
                    spots++;
                }
                Assert.That(spots, Is.Positive, $"기계 {i + 1} 대기 자리");
            }
            for (int i = 0; i < floor.CounterQueueLength; i++)
                routes.Add(($"교환기 줄 {i}", floor.CounterQueueSpot(i), CustomerRouteTarget.Counter));
            routes.Add(("교환기 출구", floor.CounterExit, CustomerRouteTarget.Counter));
            for (int i = 0; i < BalanceConfig.ShopCapacity; i++)
                routes.Add(($"외벽 줄 {i}", floor.DoorSpot(i), CustomerRouteTarget.Door));
            routes.Add(("입구 안", floor.EntryInside, CustomerRouteTarget.Door));
            routes.Add(("출구 안", floor.ExitInside, CustomerRouteTarget.Door));
            routes.Add(("문 밖", floor.DoorDeparture, CustomerRouteTarget.Door));
            var path = new List<Vector3>();
            foreach (var (label, goal, _) in routes)
            {
                Assert.That(floor.Navigation.CanWalk(goal, goal), Is.True, label);
                Assert.That(floor.Navigation.FindPath(floor.Outside, goal, path), Is.True, label);
                CheckSegments(floor.Navigation, floor.Outside, path);
                Assert.That(Vector3.Distance(path[^1], goal), Is.LessThan(0.021f), label);
                Assert.That(floor.Navigation.FindPath(goal, floor.DoorDeparture, path), Is.True, label);
                CheckSegments(floor.Navigation, goal, path);
            }

            // Drive the normal walking method with the scene's live visitors and collision checks.
            const BindingFlags privateInstance = BindingFlags.Instance | BindingFlags.NonPublic;
            var move = typeof(CustomerAgent).GetMethod("MoveTo", privateInstance);
            var visitors = (List<CustomerAgent>)typeof(CustomerFloor).GetField("_visits", privateInstance).GetValue(floor);
            const float stepSeconds = 0.04f;
            const int stepLimit = 900;
            for (int batch = 0; batch < routes.Count; batch += concurrency)
            {
                var walkers = new (CustomerAgent guest, WalkRoute walk, int route, bool arrived)[concurrency];
                for (int i = 0; i < walkers.Length; i++)
                {
                    var plan = Guest(i, 0f);
                    var spawn = concurrency == 1 ? floor.Outside : floor.DoorSpot(i);
                    int route = (batch + i) % routes.Count;
                    // Outside destinations are approached from the side of the exit, clear of the line.
                    if (routes[route].kind == CustomerRouteTarget.Door && routes[route].goal.z < floor.Outside.z + 0.4f)
                        spawn = concurrency == 1 ? floor.EntryInside : spawn + Vector3.back * 1.4f;
                    var view = new CustomerPartyView(shop.transform, shop.CustomerModel(plan.kind), shop.hud.font,
                        spawn, plan, floor.ViewCamera);
                    var agent = new CustomerAgent(floor, plan, view, Time.time);
                    visitors.Add(agent);
                    walkers[i] = (agent, (WalkRoute)move.CreateDelegate(typeof(WalkRoute), agent), route, false);
                }
                int remaining = walkers.Length;
                for (int step = 0; remaining > 0 && step < stepLimit; step++)
                {
                    for (int i = 0; i < walkers.Length; i++)
                    {
                        var walker = walkers[i];
                        if (walker.arrived) continue;
                        var (label, goal, kind) = routes[walker.route];
                        Assert.That(walker.guest.State, Is.EqualTo(CustomerState.Enter), label);
                        if (!walker.walk(goal, stepSeconds, false, kind, false)) continue;
                        Assert.That(Vector3.Distance(walker.guest.Position, goal), Is.LessThan(0.022f), label);
                        walkers[i].arrived = true;
                        walker.guest.Finish();
                        remaining--;
                    }
                    if (step % 16 == 0) yield return null;
                }
                string missing = string.Join(", ", walkers.Where(walker => !walker.arrived)
                    .Select(walker => $"{routes[walker.route].label} at {walker.guest.Position}"));
                Assert.That(remaining, Is.Zero, $"36초 이내 도착 · {missing}");
                visitors.Clear();
            }
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator ThreeVisitorsEnterWithinThirtySecondsWithOwnerAtTheDoor()
        {
            float previousScale = Time.timeScale;
            Time.timeScale = 8f;
            try
            {
                // Test the real morning spawn, the center of the doorway, and a blocked entry lane.
                foreach (float? ownerX in new float?[] { null, 0f, 0.46f })
                {
                    yield return StageTwoPlayTests.LoadMorning();
                    var shop = StageTwoPlayTests.Current;
                    var owner = ownerX.HasValue
                        ? shop.CustomerEntrance + new Vector3(ownerX.Value, 0f, 0.95f)
                        : shop.hud.MorningSpawn;
                    shop.player.Teleport(owner, Quaternion.identity);
                    // CharacterController resolves the storefront overlap on its next Move().
                    for (int frame = 0; frame < 5; frame++) yield return null;
                    var settledOwner = shop.player.transform.position;
                    Assert.That(shop.Customers.Visits, Is.Empty);
                    TestContext.WriteLine($"사장 정착 (손님 없음) · {owner} → {settledOwner}");
                    foreach (var definition in BalanceConfig.Customers)
                        Assert.That(shop.CustomerModel(definition.Kind).GetComponentsInChildren<Collider>(true)
                            .Any(collider => collider.enabled && !collider.isTrigger),
                            Is.False, $"{definition.Kind} 손님이 사장을 밀 수 있는 충돌체");
                    shop.Cycle.State.today.schedule = new[] { Guest(0, 45f), Guest(1, 45f), Guest(2, 45f) };
                    Assert.That(shop.Cycle.Open(), Is.True);
                    float started = Time.time;
                    int lastAdmissions = 0;
                    while (shop.Cycle.Ledger.admittedVisits < 3 && Time.time - started < 30f)
                    {
                        yield return null;
                        int admitted = shop.Cycle.Ledger.admittedVisits;
                        if (admitted == lastAdmissions) continue;
                        Assert.That(shop.Customers.Visits[admitted - 1].Plan.arrivalOrder, Is.EqualTo(admitted - 1));
                        Assert.That(shop.Customers.Visits[admitted - 1].Admitted, Is.True);
                        Assert.That(shop.Customers.Visits[admitted - 1].Position.z, Is.GreaterThan(shop.CustomerEntrance.z + 0.65f));
                        lastAdmissions = admitted;
                    }
                    Assert.That(shop.Cycle.Ledger.admittedVisits, Is.EqualTo(3), $"30초 이내 입장 · 사장 {owner}");
                    Assert.That(Time.time - started, Is.LessThanOrEqualTo(30f), $"사장 {owner}");
                    var ownerDrift = shop.player.transform.position - settledOwner;
                    Assert.That(new Vector2(ownerDrift.x, ownerDrift.z).magnitude, Is.LessThan(0.02f),
                        $"손님 입장 중 사장 이동 · 안정 위치 {settledOwner}");
                }
            }
            finally { Time.timeScale = previousScale; }
        }

        [UnityTest]
        public IEnumerator VisitorSkipsLookingWhenTheOwnerOccupiesTheSpot()
        {
            yield return StageTwoPlayTests.LoadMorning();
            var shop = StageTwoPlayTests.Current;
            var guest = Guest(0, 45f);
            shop.player.Teleport(shop.Customers.LookingSpot(guest), Quaternion.identity);
            shop.Cycle.State.today.schedule = new[] { guest };
            Assert.That(shop.Cycle.Open(), Is.True);
            yield return StageTwoPlayTests.WaitFor(() => shop.Customers.Visits.Any(visit => visit.Admitted), "손님 입장");
            var visitor = shop.Customers.Visits[0];
            float admittedAt = Time.time;
            yield return StageTwoPlayTests.WaitFor(() => visitor.State != CustomerState.Enter, "막힌 둘러보기 건너뜀");
            Assert.That(Time.time - admittedAt, Is.LessThan(2f));
            Assert.That(visitor.State, Is.Not.EqualTo(CustomerState.Leave));
        }

        [UnityTest]
        public IEnumerator NavigationRoundsCabinetsAndUsesTheDoorway()
        {
            yield return StageTwoPlayTests.LoadMorning();
            var shop = StageTwoPlayTests.Current;
            var machine = shop.cabinets[2].machine.transform;
            var nav = shop.Customers.Navigation;
            var from = machine.TransformPoint(new Vector3(-1.28f, 0f, 0f));
            var to = machine.TransformPoint(new Vector3(1.28f, 0f, 0f));
            Assert.That(nav.CanWalk(from, to), Is.False);
            var path = new List<Vector3>();
            Assert.That(nav.FindPath(from, to, path), Is.True);
            Assert.That(path.Count, Is.GreaterThan(1));
            CheckSegments(nav, from, path);
            var door = shop.CustomerEntrance;
            Assert.That(nav.FindPath(door, shop.cabinets[4].machine.standPoint.position, path), Is.True);
            CheckSegments(nav, door, path);
            Assert.That(nav.CanWalk(door + Vector3.right * 2f, door + Vector3.right * 2f + Vector3.forward * 1.3f), Is.False);
        }

        [UnityTest]
        public IEnumerator WalkingCustomersKeepClearOfEachOtherAndTheOwner()
        {
            float scale = Time.timeScale;
            Time.timeScale = 8f;
            try
            {
                yield return StageTwoPlayTests.LoadMorning();
                var shop = StageTwoPlayTests.Current;
                var owner = new Vector3(0.24f, 0f, -5.02f);
                shop.player.Teleport(owner, Quaternion.identity);
                shop.Cycle.State.today.schedule = new[] { Guest(0, 75f), Guest(1, 75f) };
                Assert.That(shop.Cycle.Open(), Is.True);
                yield return StageTwoPlayTests.WaitFor(() => shop.Customers.Visits.Count == 2, "손님 두 명");
                var first = shop.Customers.Visits[0];
                var second = shop.Customers.Visits[1];
                var start1 = first.Position;
                var start2 = second.Position;
                float until = Time.time + 12f;
                while (Time.time < until)
                {
                    Assert.That(Vector3.Distance(first.Position, second.Position), Is.GreaterThanOrEqualTo(0.499f));
                    Assert.That(Vector3.Distance(first.Position, owner), Is.GreaterThanOrEqualTo(0.499f));
                    Assert.That(Vector3.Distance(second.Position, owner), Is.GreaterThanOrEqualTo(0.499f));
                    yield return null;
                }
                Assert.That(Vector3.Distance(start1, first.Position), Is.GreaterThan(0.5f));
                Assert.That(Vector3.Distance(start2, second.Position), Is.GreaterThan(0.5f));
            }
            finally { Time.timeScale = scale; }
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator WaitsBesideTheCabinetAndSwitchesToAnAvailableOne()
        {
            float scale = Time.timeScale;
            Time.timeScale = 8f;
            try
            {
                yield return StageTwoPlayTests.LoadMorning();
                var shop = StageTwoPlayTests.Current;
                const int first = 2, second = 4;
                foreach (var machine in shop.Cycle.State.machines) machine.broken = machine.id != first;
                shop.Cycle.State.today.schedule = new[] { Guest(0, 0.1f), Guest(1, 1.1f) };
                Assert.That(shop.Cycle.Open(), Is.True);
                var floor = shop.Customers;
                yield return StageTwoPlayTests.WaitFor(() => floor.Visits.Count == 2 &&
                    floor.Visits.Any(visit => visit.WaitingForMachine == first), "기계 옆 대기 시작");
                var waiting = floor.Visits.Single(visit => visit.WaitingForMachine == first);
                var owner = floor.Reservation(first);
                Assert.That(owner, Is.Not.Null);
                var cabinet = shop.cabinets[first].machine;
                var stand = cabinet.standPoint.position;
                yield return StageTwoPlayTests.WaitFor(() =>
                {
                    float side = Mathf.Abs(Vector3.Dot(waiting.Position - stand, cabinet.transform.right));
                    float behind = Vector3.Dot(waiting.Position - stand, -cabinet.transform.forward);
                    return side >= 0.8f && side <= 1f && behind >= 0.25f && behind <= 0.40f;
                }, "기계 어깨 뒤 대기 자리");
                Assert.That(floor.Navigation.CanWalk(waiting.Position, waiting.Position), Is.True);
                Assert.That(Vector3.Distance(waiting.Position, owner.Position), Is.GreaterThanOrEqualTo(0.50f));
                shop.Cycle.State.machines[second].broken = false;
                yield return StageTwoPlayTests.WaitFor(() => floor.Reservation(second) == waiting, "빈 기계로 갈아타기");
                Assert.That(floor.MachineSwitches, Is.EqualTo(1));
            }
            finally { Time.timeScale = scale; }
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator OutsideQueueAdmitsHeadFirstAndTimesOutAfterSixtySeconds()
        {
            float scale = Time.timeScale;
            Time.timeScale = 8f;
            try
            {
                yield return StageTwoPlayTests.LoadMorning();
                var shop = StageTwoPlayTests.Current;
                var floor = shop.Customers;
                shop.Cycle.State.today.schedule = Enumerable.Range(0, BalanceConfig.ShopCapacity + 3)
                    .Select(i =>
                    {
                        var guest = Guest(i, i < BalanceConfig.ShopCapacity ? 0.2f : 120f);
                        guest.budget = 100000;
                        guest.arrivalHour += i < BalanceConfig.ShopCapacity ? i * 0.044d : 0.64d;
                        if (i < BalanceConfig.ShopCapacity)
                        {
                            // Prevent an early prize from opening a slot during the queue test.
                            guest.aimX = guest.aimZ = 5f;
                        }
                        if (i == BalanceConfig.ShopCapacity + 1) guest.groupSize = 3;
                        return guest;
                    }).ToArray();
                Assert.That(shop.Cycle.Open(), Is.True);
                yield return StageTwoPlayTests.WaitFor(() => floor.OccupancyCount == BalanceConfig.ShopCapacity &&
                    floor.OutsideQueue.Count == 3, "외벽 줄 3명");
                float queuedAt = Time.time;
                var first = floor.OutsideQueue[0];
                var second = floor.OutsideQueue[1];
                var tail = floor.OutsideQueue[2];
                var line = (floor.DoorSpot(1) - floor.DoorSpot(0)).normalized;
                for (int i = 0; i < 5; i++)
                {
                    var point = floor.DoorSpot(i);
                    Assert.That(point.z, Is.EqualTo(shop.CustomerEntrance.z + 0.20f).Within(0.001f));
                    Assert.That(floor.Navigation.CanWalk(point, point), Is.True);
                    if (i > 0) Assert.That(Vector3.Distance(point, floor.DoorSpot(i - 1)), Is.EqualTo(0.7f).Within(0.001f));
                }
                yield return StageTwoPlayTests.WaitFor(() => CheckOutsideSpacing(floor) &&
                    Vector3.Distance(first.Position, floor.DoorSpot(0)) < 0.025f &&
                    Vector3.Distance(second.Position, floor.DoorSpot(1)) < 0.025f &&
                    Vector3.Distance(tail.Position, floor.DoorSpot(4)) < 0.025f, "외벽 줄 정렬");
                foreach (var waiting in floor.OutsideQueue)
                    Assert.That(Vector3.Dot(waiting.Facing, -line), Is.GreaterThan(0.99f));
                floor.Visits[0].Finish();
                yield return StageTwoPlayTests.WaitFor(() => CheckOutsideSpacing(floor) && first.Admitted &&
                    Vector3.Distance(second.Position, floor.DoorSpot(0)) < 0.025f &&
                    Vector3.Distance(tail.Position, floor.DoorSpot(3)) < 0.025f, "맨 앞이 입장하면 한 칸 이동");
                Assert.That(second.Admitted, Is.False);
                Assert.That(tail.Admitted, Is.False);
                while (Time.time < queuedAt + 57f)
                {
                    Assert.That(floor.TurnedAway, Is.Zero);
                    CheckOutsideSpacing(floor);
                    yield return null;
                }
                yield return StageTwoPlayTests.WaitFor(() => floor.TurnedAway >= 2, "60초 뒤 두 손님 이탈");
                Assert.That(Time.time - queuedAt, Is.GreaterThanOrEqualTo(59.65f));
                Assert.That(floor.OutsideQueue, Is.Empty);
            }
            finally { Time.timeScale = scale; }
        }

        static bool CheckOutsideSpacing(CustomerFloor floor)
        {
            var queue = floor.OutsideQueue;
            for (int i = 0; i < queue.Count; i++)
            for (int body = 0; body < queue[i].BodyCount; body++)
            {
                var position = queue[i].BodyPosition(body);
                for (int j = i; j < queue.Count; j++)
                for (int other = j == i ? body + 1 : 0; other < queue[j].BodyCount; other++)
                    Assert.That(Vector3.Distance(position, queue[j].BodyPosition(other)), Is.GreaterThanOrEqualTo(0.699f),
                        $"외벽 줄 {i + 1}번 일행과 {j + 1}번 일행의 간격");
            }
            return true;
        }

        static void CheckSegments(CustomerNavigation nav, Vector3 start, List<Vector3> path)
        {
            foreach (var point in path)
            {
                Assert.That(nav.CanWalk(start, point), Is.True, $"{start} → {point}");
                start = point;
            }
        }

        internal static CustomerPlan Guest(int order, float look) => new()
        {
            arrivalOrder = order, arrivalHour = BalanceConfig.OpenHour, kind = CustomerKind.Expert, groupSize = 1,
            budget = 12000, lookSeconds = look, waitSeconds = 60f, behaviorSeed = order
        };
    }
}
