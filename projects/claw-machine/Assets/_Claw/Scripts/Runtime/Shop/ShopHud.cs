using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Claw
{
    public sealed class ShopHud : MonoBehaviour
    {
        public Font font;
        public Vector3 MorningSpawn;
        ShopCanvas _ui;
        RectTransform _dialog, _pause;
        Text _day, _wallet, _hint, _dev, _night, _hopper, _nightTools, _subtitle;
        (int attempts, int talismans)? _shownNightTools;
        float _subtitleUntil;
        (int day, int minute, DayPhase phase, ShopWeather weather)? _shownDay;
        (int cash, int revenue, int paymentDay, int paymentAmount)? _shownWallet;
        int _shownHopper = -1, _shownNightMinute = -1;
        static readonly string[] Weekdays = { "월", "화", "수", "목", "금", "토", "일" };

        public Canvas Canvas => _ui.Canvas;

        public void Initialize()
        {
            if (_ui != null) return;
            _ui = new ShopCanvas(transform, font);
            _day = HudCard(new Vector2(0, 1), new Vector2(252, 112), new Vector2(22, -22), 17);
            _wallet = HudCard(new Vector2(1, 1), new Vector2(263, 92), new Vector2(-22, -22), 17);
            _hopper = HudCard(new Vector2(1, 1), new Vector2(263, 38), new Vector2(-22, -121), 16);
            _hint = HudCard(new Vector2(0.5f, 0), new Vector2(702, 42), new Vector2(0, 22), 16, TextAnchor.MiddleCenter);
            _dev = HudCard(new Vector2(0, 0), new Vector2(308, 38), new Vector2(22, 77), 15);
            _night = HudCard(new Vector2(0, 1), new Vector2(226, 48), new Vector2(22, -22), 19);
            _nightTools = HudCard(new Vector2(1, 1), new Vector2(202, 40), new Vector2(-22, -22), 16);
            _subtitle = HudCard(new Vector2(0.5f, 0), new Vector2(445, 42), new Vector2(0, 70), 18, TextAnchor.MiddleCenter);
        }

        Text HudCard(Vector2 anchor, Vector2 size, Vector2 offset, int fontSize, TextAnchor align = TextAnchor.MiddleLeft)
        {
            var box = ShopCanvas.Box(_ui.Root, "정보", anchor, size, offset);
            ShopCanvas.Paint(box, new Color(0.035f, 0.055f, 0.082f, 0.91f));
            var label = _ui.Label(box, "", fontSize, ShopCanvas.Ink, align);
            ShopCanvas.Fill(label.rectTransform, 12);
            box.gameObject.SetActive(false);
            return label;
        }

        static void SetCard(Text label, string message)
        {
            var card = label.transform.parent.gameObject;
            bool visible = !string.IsNullOrEmpty(message);
            if (card.activeSelf != visible) card.SetActive(visible);
            if (label.text != message) label.text = message;
        }

        public void Refresh(DayCycle cycle, string hint, string dev)
        {
            var state = cycle.State;
            int minutes = cycle.ClockMinutes;
            if (cycle.CanPlay)
            {
                var day = (state.day, minutes, cycle.Phase, state.today.weather);
                if (_shownDay != day)
                {
                    _shownDay = day;
                    string weather = state.today.weather == ShopWeather.Rain ? "비" : "맑음";
                    string task = cycle.Phase == DayPhase.Morning ? "□ 매장 개장하기" : "✓ 개장   □ 마감 정산";
                    SetCard(_day, $"{TimeLabel(minutes)}   {state.day}일차 ({Weekdays[cycle.Weekday]})\n{weather}\n{task}");
                }
                int revenue = cycle.Ledger.Revenue;
                var wallet = (state.money, revenue, cycle.NextPaymentDay, cycle.NextPaymentAmount);
                if (_shownWallet != wallet)
                {
                    _shownWallet = wallet;
                    SetCard(_wallet, $"지갑   {state.money:N0}원\n오늘 매출   {revenue:N0}원\n{Payment(cycle)}");
                }
                if (_shownHopper != state.coins.hopper)
                {
                    _shownHopper = state.coins.hopper;
                    SetCard(_hopper, $"교환기 동전   {_shownHopper}개");
                    _hopper.color = _shownHopper < BalanceConfig.HopperWarning ? ShopCanvas.Warning : ShopCanvas.Ink;
                }
            }
            else if (_shownDay.HasValue)
            {
                _shownDay = null;
                _shownWallet = null;
                _shownHopper = -1;
                SetCard(_day, "");
                SetCard(_wallet, "");
                SetCard(_hopper, "");
            }

            int nightMinute = cycle.Phase == DayPhase.Night ? minutes : -1;
            if (_shownNightMinute != nightMinute)
            {
                _shownNightMinute = nightMinute;
                SetCard(_night, nightMinute < 0 ? "" : cycle.Night.IsQuiet
                    ? $"{TimeLabel(minutes)}    조용한 밤" : TimeLabel(minutes));
            }
            SetCard(_hint, hint);
            SetCard(_dev, dev);
        }

        public void RefreshNightTools(DayCycle cycle, int machineIndex)
        {
            (int attempts, int talismans)? tools = cycle.Phase == DayPhase.Night
                ? (machineIndex >= 0 ? cycle.Night.RemainingAttempts(cycle.State.machines[machineIndex].id) : -1,
                    cycle.State.tools.talisman) : null;
            if (_shownNightTools == tools) return;
            _shownNightTools = tools;
            SetCard(_nightTools, tools is not { } counts ? "" : counts.attempts < 0
                ? $"부적 {counts.talismans}장" : $"남은 시도 {counts.attempts}판   부적 {counts.talismans}장");
        }

        public void Say(string text, float seconds)
        {
            _subtitleUntil = Time.unscaledTime + seconds;
            SetCard(_subtitle, text);
        }

        public void TickSubtitle()
        {
            if (_subtitleUntil > 0f && Time.unscaledTime >= _subtitleUntil)
            {
                _subtitleUntil = 0f;
                SetCard(_subtitle, "");
            }
        }

        static string TimeLabel(int minutes) =>
            $"{minutes / BalanceConfig.MinutesPerHour:00}:{minutes % BalanceConfig.MinutesPerHour:00}";

        static string Payment(DayCycle cycle) => cycle.NextPaymentDay == 0
            ? "예정 납부 없음" : $"다음 납부   {cycle.NextPaymentDay}일차 · {cycle.NextPaymentAmount:N0}원";

        public void HideDialog() => ShopCanvas.Remove(ref _dialog);
        public void HidePause() => ShopCanvas.Remove(ref _pause);

        public void ShowLoading() => ShowDialog("아침 준비 중", "매장을 확인하고 있어요.", 210, 42);
        public void ShowClosingWait() => ShowDialog("22:00  영업 마감", "진행 중인 교환과 뽑기를 마무리하고 있어요.", 210, 42);

        public void ShowMorning(DayCycle cycle, Func<bool> confirm)
        {
            var state = cycle.State;
            string weather = state.today.weather == ShopWeather.Rain ? "비" : "맑음";
            string overdue = state.overdue > 0 ? $"\n밀린 납부 {state.overdue:N0}원 · 연체 {state.overdueCount}회" : "";
            string yesterday = state.history.Count > 0 ? $"\n어젯밤  {state.history[^1].nightResult}" : "";
            string body = $"09:00   {weather}\n지갑 {state.money:N0}원{overdue}{yesterday}\n\n오늘 할 일\n" +
                string.Join("\n", state.today.todos) + "\n\n개장하려면 출입문 옆 스위치에서 E를 누르세요.";
            int extra = 0;
            if (state.today.morningReviewOmen != null)
            {
                body += $"\n\n새 리뷰  “{state.today.morningReviewOmen.text}”";
                extra += 47;
            }
            if (state.pendingPenaltyRate > 0f)
            {
                body += $"\n오늘 순매출의 {state.pendingPenaltyRate:P0}를 병원비·수리비로 내야 해요.";
                extra += 25;
            }
            ShowDialog($"{state.day}일차 아침 보고", body, 406 + extra, 235 + extra, ("확인", () => confirm()));
        }

        public void ShowClosing(DayCycle cycle, Func<bool> confirm, Func<bool> collect, Action openTools = null)
        {
            var ledger = cycle.Ledger;
            string body = $"지폐 수입   {ledger.billIncome:N0}원\n유료 매출   {ledger.Revenue:N0}원\n" +
                $"미사용  주머니 {ledger.unusedPocket:N0}원 · 기계 {ledger.unusedMachine:N0}원\n" +
                $"지갑에 걷은 지폐   {ledger.cashCollected:N0}원\n" +
                $"확인 시 전기료   {ledger.electricity:N0}원";
            int bodyHeight = 160;
            if (ledger.nightPenalty > 0 || cycle.State.pendingPenaltyRate > 0f)
            {
                body += $"\n병원비·수리비   {ledger.nightPenalty:N0}원";
                bodyHeight += 24;
            }
            if (ledger.talismanCost > 0)
            {
                body += $"\n부적 지출   {ledger.talismanCost:N0}원";
                bodyHeight += 24;
            }
            if (cycle.State.today.closingOmen != null)
            {
                body += $"\n“{cycle.State.today.closingOmen.text}”";
                bodyHeight += 24;
            }
            if (cycle.State.changerCash > 0)
            {
                body += $"\n교환기에 남은 지폐   {cycle.State.changerCash:N0}원";
                bodyHeight += 24;
            }
            var warning = cycle.ClosingTalismanWarning;
            if (warning != TalismanWarning.None)
            {
                string color = warning == TalismanWarning.Red ? "#FF8585" : "#FFD77D";
                string warningText = warning == TalismanWarning.Red
                    ? "오늘 밤 봉인할 부적이 모자라요" : "오늘 밤 쓸 부적이 딱 맞아요";
                body += $"\n<color={color}>{warningText}</color>";
                bodyHeight += 26;
            }
            var buttons = new System.Collections.Generic.List<(string, Action)>();
            if (cycle.State.changerCash > 0) buttons.Add(("지폐 걷기", () => collect()));
            if (openTools != null && cycle.ToolsUnlocked) buttons.Add(("거래처 · 무속", openTools));
            buttons.Add(("확인", () => confirm()));
            ShowDialog("마감 정산", body, 132 + bodyHeight + 52 * buttons.Count, bodyHeight, buttons.ToArray());
        }

        public void ShowResult(DayCycle cycle, Func<bool> confirm)
        {
            var result = cycle.Result;
            int shortfall = Mathf.Max(0, cycle.NextPaymentAmount - cycle.State.money);
            string nextPayment = cycle.NextPaymentDay == 0 ? "예정 납부 없음" :
                $"다음 납부까지 {cycle.NextPaymentDay - result.day}일 · 부족한 금액 {shortfall:N0}원";
            string body = $"유료 매출   {result.revenue:N0}원\n상품 원가   {result.prizeCost:N0}원 · 환원율 {(result.revenue > 0 ? result.payout.ToString("P0") : "—")}\n" +
                $"고정비   {result.electricity:N0}원\n지갑 변화   {WonChange(result.walletChange)}\n\n" +
                $"평판 {Change(result.repDelta)} · 원한 {Change(result.grudgeDelta)} · 소문 {Change(result.rumorDelta)}\n" +
                $"새벽   {result.nightResult}";
            int extra = 0;
            if (result.failReason != null)
            {
                body += $"\n{result.failReason}";
                extra += 25;
            }
            body += $"\n{nextPayment}";
            if (result.nightPenalty > 0 || result.unpaidNightPenalty > 0)
            {
                body += $"\n병원비·수리비   {result.nightPenalty:N0}원";
                if (result.unpaidNightPenalty > 0) body += $" · 미납 {result.unpaidNightPenalty:N0}원";
                extra += 24;
            }
            if (result.talismanCost > 0)
            {
                body += $"\n부적 지출   {result.talismanCost:N0}원";
                extra += 24;
            }
            if (result.failReason != null)
            {
                body += $"\n내일 순매출의 {BalanceConfig.NightFailurePenaltyRate:P0}를 병원비·수리비로 내야 해요.";
                extra += 25;
            }
            ShowDialog($"{result.day}일차 결과", body, 422 + extra, 247 + extra, ("확인", () => confirm()));
        }

        public void ShowSeal(int talismans, Action seal)
        {
            int shownFrame = Time.frameCount;
            ShowDialog("봉인", $"출구에 나온 인형을 봉인할 수 있어요.\n부적 {talismans}장", 272, 79,
                ("부적 1장 사용", () => { if (Time.frameCount > shownFrame) seal(); }));
            FocusDialogButton(0);
        }

        public void ShowGiveUp(bool final, Action confirm, Action cancel)
        {
            int shownFrame = Time.frameCount;
            ShowDialog(final ? "정말 포기할까요?" : "새벽을 포기하고 나갈까요?",
                final ? "남은 귀신을 놓치고 내일 병원비·수리비를 내요." : "아직 봉인할 귀신이 남아 있어요.",
                304, 60, (final ? "포기하고 나가기" : "포기 확인", () => { if (Time.frameCount > shownFrame) confirm(); }),
                ("돌아가기", () => { if (Time.frameCount > shownFrame) cancel(); }));
            FocusDialogButton(1);
        }

        void FocusDialogButton(int index)
        {
            if (!Application.isPlaying) return;
            var buttons = _dialog.GetComponentsInChildren<Button>();
            if (buttons.Length > index) EventSystem.current?.SetSelectedGameObject(buttons[index].gameObject);
        }

        internal void RefocusNightDialog(bool sealing)
        {
            if (_dialog != null) FocusDialogButton(sealing ? 0 : 1);
        }

        static string WonChange(int value) => $"{value:+#,0;-#,0;0}원";
        static string Change(float value) => value == 0 ? "변화 없음" : value.ToString("+0.0;-0.0");

        public void ShowEnding(GameState state, Action menu) =>
            ShowDialog("폐업", $"{state.day}일차. 납부 연체가 {state.overdueCount}회 쌓여 매장을 닫았어요.\n남은 빚 {state.debtPrincipal:N0}원",
                278, 84, ("메인 메뉴", menu));

        public void ShowPrunePrompt(bool canPrune, Action prune, Action keep) =>
            ShowDialog("저장 갈래가 많아요", canPrune ? "가장 오래된 갈래의 끝부터 정리할까요?" : "정리할 수 있는 갈래가 없어요.",
                308, 48, ("정리하고 저장", canPrune ? prune : null), ("그대로 저장", keep));

        public void ShowError(string title, Action retry, Action menu)
        {
            ShowDialog(title, "", 306, 24, ("다시 시도", retry), ("메인 메뉴", menu));
        }

        public void ShowUnavailableSave(SaveEntry fallback, Action openParent, Action menu)
        {
            if (fallback == null)
                ShowDialog("이 저장은 열 수 없어요", "지난 날 고르기에서 다른 저장을 열 수 있어요.", 262, 60, ("메인 메뉴", menu));
            else ShowDialog("이 저장은 열 수 없어요", "같은 갈래의 이전 아침으로 돌아갈 수 있어요.", 316, 55,
                ($"{fallback.day}일차 열기", openParent), ("메인 메뉴", menu));
        }

        public void ShowPause(Action resume, Action menu)
        {
            HidePause();
            _pause = _ui.Backdrop("일시정지", 0.82f);
            var card = _ui.Card(_pause, 410, 256);
            ShopCanvas.Column(card, 28);
            ShopCanvas.Height(_ui.Label(card, "일시정지", 30, ShopCanvas.Accent), 49);
            _ui.Button(card, "계속", resume);
            _ui.Button(card, "메인 메뉴로", () =>
            {
                ShopCanvas.Remove(ref _pause);
                _pause = _ui.Backdrop("메뉴로", 0.82f);
                var warning = _ui.Card(_pause, 456, 274);
                ShopCanvas.Column(warning, 28);
                ShopCanvas.Height(_ui.Label(warning, "메인 메뉴로 돌아갈까요?", 26, ShopCanvas.Accent), 44);
                ShopCanvas.Height(_ui.Label(warning, "이어하기는 마지막 아침부터 시작해요.", 17, ShopCanvas.Muted), 36);
                _ui.Button(warning, "메인 메뉴", menu);
                _ui.Button(warning, "계속", resume);
            });
        }

        void ShowDialog(string title, string body, float height, float bodyHeight, params (string label, Action action)[] buttons)
        {
            HideDialog();
            _dialog = _ui.Backdrop(title, 0.63f);
            var card = _ui.Card(_dialog, 550, height);
            ShopCanvas.Column(card, 29);
            ShopCanvas.Height(_ui.Label(card, title, 31, ShopCanvas.Accent), 50);
            ShopCanvas.Height(_ui.Label(card, body, 18, ShopCanvas.Ink), bodyHeight);
            foreach (var button in buttons) _ui.Button(card, button.label, button.action);
        }
    }
}
