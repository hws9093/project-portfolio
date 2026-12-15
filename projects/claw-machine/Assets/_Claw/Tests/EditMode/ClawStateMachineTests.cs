using System.Collections.Generic;
using NUnit.Framework;

namespace Claw.Tests
{
    public class ClawStateMachineTests
    {
        const float Dt = 0.02f;

        static ClawSensors None => new ClawSensors();

        [Test]
        public void FullCycle_VisitsStatesInOrder_AndFinishesOnce()
        {
            var sm = new ClawStateMachine(closeDuration: 0.5f, releaseDuration: 0.4f);
            var visited = new List<ClawState> { sm.State };
            int finished = 0;
            sm.StateChanged += (_, next) => visited.Add(next);
            sm.RoundFinished += () => finished++;

            Assert.IsTrue(sm.StartRound(30f));
            sm.Tick(Dt, None);
            Assert.IsTrue(sm.RequestDrop());
            sm.Tick(Dt, None); // 아직 바닥 아님
            Assert.AreEqual(ClawState.Descending, sm.State);
            sm.Tick(Dt, new ClawSensors { ReachedBottom = true });
            Assert.AreEqual(ClawState.Grabbing, sm.State);
            for (int i = 0; i < 30; i++) sm.Tick(Dt, None); // 0.6초 > 닫는 시간
            Assert.AreEqual(ClawState.Ascending, sm.State);
            sm.Tick(Dt, new ClawSensors { ReachedTop = true });
            Assert.AreEqual(ClawState.MovingToExit, sm.State);
            sm.Tick(Dt, None);
            Assert.AreEqual(ClawState.MovingToExit, sm.State);
            sm.Tick(Dt, new ClawSensors { AtExit = true });
            Assert.AreEqual(ClawState.Releasing, sm.State);
            for (int i = 0; i < 25; i++) sm.Tick(Dt, None);
            Assert.AreEqual(ClawState.Returning, sm.State);
            sm.Tick(Dt, new ClawSensors { AtHome = true });

            CollectionAssert.AreEqual(new[]
            {
                ClawState.Idle, ClawState.Moving, ClawState.Descending, ClawState.Grabbing, ClawState.Ascending,
                ClawState.MovingToExit, ClawState.Releasing, ClawState.Returning, ClawState.Idle,
            }, visited);
            Assert.AreEqual(1, finished);
            Assert.IsFalse(sm.AutoDropped);
        }

        [Test]
        public void Timer_Expires_AutoDrops()
        {
            var sm = new ClawStateMachine(0.5f, 0.5f);
            sm.StartRound(1f);
            for (int i = 0; i < 49; i++) sm.Tick(Dt, None); // 0.98초
            Assert.AreEqual(ClawState.Moving, sm.State);
            Assert.That(sm.TimeLeft, Is.GreaterThan(0f));
            sm.Tick(Dt, None); sm.Tick(Dt, None);
            Assert.AreEqual(ClawState.Descending, sm.State);
            Assert.IsTrue(sm.AutoDropped);
            Assert.AreEqual(0f, sm.TimeLeft);
        }

        [Test]
        public void Timer_DoesNotRun_OutsideMoving()
        {
            var sm = new ClawStateMachine(0.5f, 0.5f);
            sm.StartRound(5f);
            sm.RequestDrop();
            float left = sm.TimeLeft;
            for (int i = 0; i < 100; i++) sm.Tick(Dt, None);
            Assert.AreEqual(left, sm.TimeLeft);
            Assert.AreEqual(ClawState.Descending, sm.State);
        }

        [Test]
        public void Drop_IsIgnored_WhenNotMoving()
        {
            var sm = new ClawStateMachine(0.5f, 0.5f);
            Assert.IsFalse(sm.RequestDrop());
            Assert.AreEqual(ClawState.Idle, sm.State);
            sm.StartRound(10f);
            sm.RequestDrop();
            Assert.IsFalse(sm.RequestDrop());
            Assert.AreEqual(ClawState.Descending, sm.State);
        }

        [Test]
        public void StartRound_IsIgnored_WhileRoundActive()
        {
            var sm = new ClawStateMachine(0.5f, 0.5f);
            Assert.IsTrue(sm.StartRound(10f));
            Assert.IsFalse(sm.StartRound(10f));
            Assert.AreEqual(ClawState.Moving, sm.State);
        }

        [Test]
        public void Sensors_AreIgnored_InWrongState()
        {
            var sm = new ClawStateMachine(0.5f, 0.5f);
            sm.StartRound(10f);
            sm.Tick(Dt, new ClawSensors { ReachedBottom = true, ReachedTop = true, AtExit = true, AtHome = true });
            Assert.AreEqual(ClawState.Moving, sm.State);
        }
    }

    public class GripCurveTests
    {
        static GripCurve Make() => new GripCurve
        {
            grabStrength = 1f, holdStrength = 0.3f, weakenDuration = 0.5f, exitStrength = 0.9f, exitBoostDistance = 0.1f,
        };

        [Test]
        public void Strong_WhenGrabbing()
        {
            Assert.AreEqual(1f, Make().Evaluate(ClawState.Grabbing, 0.1f, 1f), 1e-4f);
        }

        [Test]
        public void Weakens_WhileAscending()
        {
            var g = Make();
            float start = g.Evaluate(ClawState.Ascending, 0f, 1f);
            float mid = g.Evaluate(ClawState.Ascending, 0.25f, 1f);
            float end = g.Evaluate(ClawState.Ascending, 2f, 1f);
            Assert.AreEqual(1f, start, 1e-4f);
            Assert.That(mid, Is.LessThan(start).And.GreaterThan(end));
            Assert.AreEqual(0.3f, end, 1e-4f);
        }

        [Test]
        public void Strengthens_AgainOverExit()
        {
            var g = Make();
            float far = g.Evaluate(ClawState.MovingToExit, 0f, 0.5f);
            float near = g.Evaluate(ClawState.MovingToExit, 0f, 0.05f);
            float over = g.Evaluate(ClawState.MovingToExit, 0f, 0f);
            Assert.AreEqual(0.3f, far, 1e-4f);
            Assert.That(near, Is.GreaterThan(far));
            Assert.AreEqual(0.9f, over, 1e-4f);
        }

        [Test]
        public void Zero_WhenNotClosing()
        {
            var g = Make();
            foreach (var s in new[] { ClawState.Idle, ClawState.Moving, ClawState.Descending, ClawState.Releasing, ClawState.Returning })
                Assert.AreEqual(0f, g.Evaluate(s, 0.3f, 0f), s.ToString());
        }
    }
}
