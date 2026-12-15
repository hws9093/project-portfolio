using UnityEngine;
using UnityEngine.UI;

namespace Claw
{
    /// <summary>
    /// 화면 HUD. 왼쪽 위 지갑 카드(코인·크레딧·지갑·성공), 플레이 중 가운데 위 타이머 카드,
    /// 오른쪽 아래 둥근 하강 버튼, 아래 가운데 상호작용 버튼과 안내 문구.
    /// </summary>
    public class HudView : MonoBehaviour
    {
        public Text timeText;
        public Text playsText;
        public Text successText;
        public Text stateText;
        public Text hintText;
        public Button playButton;
        public Text playButtonLabel;
        public Button dropButton;
        public Text dropButtonLabel;
        public Button exitButton;
        public VirtualJoystick joystick;
        public GameObject machinePanel;
        public GameObject touchStrafePanel;
        [Tooltip("플레이 중에만 보이는 타이머 카드")] public GameObject timerPanel;
        [Tooltip("안내 문구 배경(문구가 없으면 숨김)")] public GameObject hintPanel;
        [Tooltip("하강 버튼 아래 키 안내(키보드일 때만)")] public Text dropKeyText;
        public Text exitButtonLabel;
        [Tooltip("남은 시간이 이 값 이하면 빨갛게")] public float warnSeconds = 5f;

        static readonly Color TimeNormal = Color.white;
        static readonly Color TimeWarn = new Color(1f, 0.35f, 0.35f);

        public static string StateLabel(ClawState s) => s switch
        {
            ClawState.Idle => "대기",
            ClawState.Moving => "이동",
            ClawState.Descending => "하강",
            ClawState.Grabbing => "잡기",
            ClawState.Ascending => "상승",
            ClawState.MovingToExit => "출구로 이동",
            ClawState.Releasing => "놓기",
            ClawState.Returning => "복귀",
            _ => s.ToString(),
        };

        public void Refresh(GameSession session)
        {
            var m = session.machine;
            bool atMachine = session.Mode == SessionMode.AtMachine;
            var st = m != null ? m.State : ClawState.Idle;
            bool keyboard = session.input == null || !session.input.HasTouch;

            if (playsText != null) playsText.text = $"코인 {session.Coins}개   크레딧 {session.Credits}";
            if (successText != null) successText.text = $"지갑 {session.Money:N0}원   성공 {session.SuccessCount}";

            if (timerPanel != null) timerPanel.SetActive(atMachine);
            if (timeText != null)
            {
                bool counting = st == ClawState.Moving && m != null;
                int left = counting ? Mathf.CeilToInt(m.TimeLeft) : 0;
                timeText.text = counting ? left.ToString() : "--";
                timeText.color = counting && left <= warnSeconds ? TimeWarn : TimeNormal;
            }
            if (stateText != null) stateText.text = atMachine ? (st == ClawState.Moving ? "남은 시간" : StateLabel(st)) : "";

            string hint = session.Hint ?? "";
            if (hintText != null) hintText.text = hint;
            if (hintPanel != null) hintPanel.SetActive(hint.Length > 0);

            bool changer = session.NearChanger;
            bool coinHere = atMachine && !session.Inserting;
            if (playButton != null) playButton.gameObject.SetActive(changer || session.CanInteract || coinHere);
            if (playButtonLabel != null)
            {
                string action = changer ? "동전 바꾸기" : "동전 넣기";
                playButtonLabel.text = keyboard ? $"E   {action}" : action;
            }
            if (machinePanel != null) machinePanel.SetActive(atMachine);
            if (dropButton != null)
            {
                dropButton.interactable = st == ClawState.Moving || (st == ClawState.Idle && session.Credits > 0 && !session.Inserting);
                if (dropButtonLabel != null) dropButtonLabel.text = st == ClawState.Idle ? "시작" : "하강";
                if (dropKeyText != null) dropKeyText.text = keyboard ? "Space" : "";
            }
            if (exitButton != null) exitButton.interactable = st == ClawState.Idle;
            if (exitButtonLabel != null) exitButtonLabel.text = keyboard ? "나가기  Esc" : "나가기";
            if (touchStrafePanel != null) touchStrafePanel.SetActive(!keyboard);
            if (joystick != null) joystick.gameObject.SetActive(!keyboard);
        }
    }
}
