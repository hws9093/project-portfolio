using System;

namespace Claw
{
    /// <summary>집게 한 판의 단계. 순서: 대기→이동→하강→잡기→상승→출구 이동→놓기→복귀→대기.</summary>
    public enum ClawState
    {
        Idle,
        Moving,
        Descending,
        Grabbing,
        Ascending,
        MovingToExit,
        Releasing,
        Returning,
    }

    /// <summary>물리 쪽에서 상태 기계로 넘기는 센서 값.</summary>
    public struct ClawSensors
    {
        /// <summary>하강 중 인형·바닥에 닿았거나 줄 최대 길이에 도달.</summary>
        public bool ReachedBottom;
        /// <summary>상승 중 줄이 다 감겼음.</summary>
        public bool ReachedTop;
        /// <summary>갠트리가 출구 위에 도착.</summary>
        public bool AtExit;
        /// <summary>갠트리가 시작 위치에 도착.</summary>
        public bool AtHome;
        public bool KeepReleaseOpen;
    }

    /// <summary>
    /// 물리와 분리된 순수 상태 기계. MonoBehaviour 없이 EditMode 테스트가 가능하다.
    /// </summary>
    public class ClawStateMachine
    {
        public ClawState State { get; private set; } = ClawState.Idle;
        /// <summary>이동 단계 남은 시간(초). 0이 되면 자동 하강.</summary>
        public float TimeLeft { get; private set; }
        public float TimeInState { get; private set; }
        /// <summary>이번 판이 시간 초과로 자동 하강했는지.</summary>
        public bool AutoDropped { get; private set; }

        public float CloseDuration { get; set; }
        public float ReleaseDuration { get; set; }

        /// <summary>(이전 상태, 새 상태)</summary>
        public event Action<ClawState, ClawState> StateChanged;
        public event Action RoundFinished;

        public ClawStateMachine(float closeDuration, float releaseDuration)
        {
            CloseDuration = closeDuration;
            ReleaseDuration = releaseDuration;
        }

        public bool IsRoundActive => State != ClawState.Idle;

        public bool StartRound(float roundTime)
        {
            if (State != ClawState.Idle) return false;
            TimeLeft = Math.Max(0f, roundTime);
            AutoDropped = false;
            SetState(ClawState.Moving);
            return true;
        }

        /// <summary>하강 버튼. 이동 단계에서만 받는다.</summary>
        public bool RequestDrop()
        {
            if (State != ClawState.Moving) return false;
            SetState(ClawState.Descending);
            return true;
        }

        public void Tick(float dt, ClawSensors sensors)
        {
            TimeInState += dt;
            switch (State)
            {
                case ClawState.Moving:
                    TimeLeft = Math.Max(0f, TimeLeft - dt);
                    if (TimeLeft <= 0f)
                    {
                        AutoDropped = true;
                        SetState(ClawState.Descending);
                    }
                    break;
                case ClawState.Descending:
                    if (sensors.ReachedBottom) SetState(ClawState.Grabbing);
                    break;
                case ClawState.Grabbing:
                    if (TimeInState >= CloseDuration) SetState(ClawState.Ascending);
                    break;
                case ClawState.Ascending:
                    if (sensors.ReachedTop) SetState(ClawState.MovingToExit);
                    break;
                case ClawState.MovingToExit:
                    if (sensors.AtExit) SetState(ClawState.Releasing);
                    break;
                case ClawState.Releasing:
                    if (TimeInState >= ReleaseDuration && !sensors.KeepReleaseOpen) SetState(ClawState.Returning);
                    break;
                case ClawState.Returning:
                    if (sensors.AtHome)
                    {
                        SetState(ClawState.Idle);
                        RoundFinished?.Invoke();
                    }
                    break;
            }
        }

        /// <summary>강제로 대기 상태로 되돌린다(씬 초기화·테스트용).</summary>
        public void ResetToIdle()
        {
            TimeLeft = 0f;
            SetState(ClawState.Idle);
        }

        void SetState(ClawState next)
        {
            var prev = State;
            State = next;
            TimeInState = 0f;
            if (prev != next) StateChanged?.Invoke(prev, next);
        }
    }
}
