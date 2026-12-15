// 면접 공부 · 게임 내 행동과 키 바인딩을 연결한다. Update에서 Down, Hold, Up의 차이를 먼저 확인한다.
// UnityEngine의 타입을 전체 이름 없이 사용한다.
using UnityEngine;
// 프로젝트 타입을 같은 이름의 다른 라이브러리 코드와 구분한다.
namespace SpiritRuins.Campaign
{
    // 객체를 생성하지 않고 클래스 이름으로 공통 기능을 사용한다.
    public static class CampaignInput
    {
#if UNITY_EDITOR || CAMPAIGN_PLAYER_QA
        public static bool Replay;
        public static int AxisValue;
        public static System.Collections.Generic.HashSet<KeyCode> Held=new System.Collections.Generic.HashSet<KeyCode>();
        public static System.Collections.Generic.HashSet<KeyCode> Previous=new System.Collections.Generic.HashSet<KeyCode>();
#endif
        // 왼쪽·오른쪽 입력을 −1·0·1로 합친다. 양쪽을 동시에 누르면 상쇄된다.
        public static float Axis()
        {
#if UNITY_EDITOR || CAMPAIGN_PLAYER_QA
            // 'Replay && AxisValue != 0'이 성립할 때 이 분기의 처리를 실행한다.
            if (Replay && AxisValue != 0) return AxisValue;
#endif
            bool left = Hold(CampaignAction.Left);
            bool right = Hold(CampaignAction.Right);
            return (right?1:0)-(left?1:0);
        }
        // 누르기 시작한 프레임을 처리한다. 행동을 받는 오버로드는 두 슬롯을 확인하고, 키를 받는 오버로드는 실제 키 상태를 읽는다.
        internal static bool Down(CampaignAction action) =>
            Down(CampaignBindings.Get(action)) || Down(CampaignBindings.Get(action, 1));

        // 키를 누르고 있는 동안의 상태다. 이동 방향이나 점프 유지처럼 연속 상태에 사용한다.
        internal static bool Hold(CampaignAction action) =>
            Hold(CampaignBindings.Get(action)) || Hold(CampaignBindings.Get(action, 1));

        // 키가 해제된 프레임을 읽는다. 행동에 키가 두 개 연결된 경우 다른 슬롯을 아직 누르는 중이면 행동 해제로 보지 않는다.
        internal static bool Up(CampaignAction action) => !Hold(action) &&
            (Up(CampaignBindings.Get(action)) || Up(CampaignBindings.Get(action, 1)));

        // 누르기 시작한 프레임을 처리한다. 행동을 받는 오버로드는 두 슬롯을 확인하고, 키를 받는 오버로드는 실제 키 상태를 읽는다.
        public static bool Down(KeyCode key)
        {
            // 'key == KeyCode.None'에 해당하면 기능이 성립할 조건이 아니므로 곧바로 실패로 끝낸다.
            if (key == KeyCode.None) return false;
#if UNITY_EDITOR || CAMPAIGN_PLAYER_QA
            // 재생 입력에서 현재만 눌려 있으면 이번 프레임에 처음 눌렀다고 본다.
            if(Replay)return Held.Contains(key)&&!Previous.Contains(key);
#endif
            return Input.GetKeyDown(key);
        }
        // 키가 해제된 프레임을 읽는다. 행동에 키가 두 개 연결된 경우 다른 슬롯을 아직 누르는 중이면 행동 해제로 보지 않는다.
        public static bool Up(KeyCode key)
        {
            // 'key == KeyCode.None'에 해당하면 기능이 성립할 조건이 아니므로 곧바로 실패로 끝낸다.
            if (key == KeyCode.None) return false;
#if UNITY_EDITOR || CAMPAIGN_PLAYER_QA
            // 재생 입력에서 직전에는 눌렸고 지금은 풀렸다면 해제 순간이다.
            if(Replay)return !Held.Contains(key)&&Previous.Contains(key);
#endif
            return Input.GetKeyUp(key);
        }
        // 키를 누르고 있는 동안의 상태다. 이동 방향이나 점프 유지처럼 연속 상태에 사용한다.
        public static bool Hold(KeyCode key)
        {
            // 'key == KeyCode.None'에 해당하면 기능이 성립할 조건이 아니므로 곧바로 실패로 끝낸다.
            if (key == KeyCode.None) return false;
#if UNITY_EDITOR || CAMPAIGN_PLAYER_QA
            // 'Replay'이 성립할 때 이 분기의 처리를 실행한다.
            if(Replay)return Held.Contains(key);
#endif
            return Input.GetKey(key);
        }
    }
}
