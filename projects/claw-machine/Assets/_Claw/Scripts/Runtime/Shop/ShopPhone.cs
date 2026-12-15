using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Claw
{
    public enum PhoneApp { Home, Ledger, Bank, Supplier, Tools }

    public sealed class ShopPhone
    {
        static readonly (string name, int day, bool night, PhoneApp page)[] Apps =
        {
            ("장부", 1, false, PhoneApp.Ledger), ("은행", 1, false, PhoneApp.Bank), ("문자", 2, true, PhoneApp.Home),
            ("거래처", 2, false, PhoneApp.Supplier), ("사장님", 1, false, PhoneApp.Home), ("지도", 2, false, PhoneApp.Home),
            ("CCTV", 1, false, PhoneApp.Home), ("기계 상점", 4, false, PhoneApp.Home), ("밴드", 4, false, PhoneApp.Home),
            ("SNS", 4, false, PhoneApp.Home), ("메모", 1, true, PhoneApp.Home)
        };
        static readonly Color TableStripe = new(0.11f, 0.15f, 0.20f);
        readonly ShopCanvas _ui;
        readonly DayCycle _cycle;
        readonly Action _closePhone;
        RectTransform _backdrop;
        Text _summary, _visits, _money, _details;
        Text _toolStock, _toolStatus;
        Button _buyTalisman;
        Text[][] _rows;
        (int plays, int revenue, int prizes, int cost, int angry, int pocket, int machine, int brokenMinutes)?[] _shownRows;
        int _period;
        int _lastPurchaseFrame = -1;
        float _refreshAt;

        public Canvas Canvas => _ui.Canvas;
        public bool IsOpen => _backdrop != null;
        public PhoneApp App { get; private set; }

        public ShopPhone(Transform parent, Font font, DayCycle cycle, Action closePhone)
        {
            _ui = new ShopCanvas(parent, font);
            _ui.Canvas.sortingOrder = 10;
            _cycle = cycle;
            _closePhone = closePhone;
        }

        public void Open(PhoneApp app = PhoneApp.Home)
        {
            Close();
            App = _cycle.Phase == DayPhase.Night ? PhoneApp.Home : app;
            _backdrop = _ui.Backdrop("휴대폰", 0.28f);
            var card = _ui.Card(_backdrop, 800f, 606f);
            ShopCanvas.Column(card, 24, 7f);
            string title = App switch
            {
                PhoneApp.Ledger => "장부", PhoneApp.Bank => "은행", PhoneApp.Supplier or PhoneApp.Tools => "거래처", _ => "휴대폰"
            };
            var header = Row(card, 46, fixedHeight: App is PhoneApp.Supplier or PhoneApp.Tools);
            var back = _ui.Button(header, App == PhoneApp.Home ? "닫기" : "앱 목록",
                App == PhoneApp.Home ? _closePhone : () => Open());
            back.GetComponent<LayoutElement>().preferredWidth = 98;
            var heading = _ui.Label(header, title, 31, ShopCanvas.Accent);
            heading.gameObject.AddComponent<LayoutElement>().preferredWidth = 460;
            var day = _ui.Label(header, $"{_cycle.State.day}일차", 17, ShopCanvas.Muted, TextAnchor.MiddleRight);
            day.gameObject.AddComponent<LayoutElement>().preferredWidth = 160;

            if (App == PhoneApp.Ledger) BuildLedger(card);
            else if (App == PhoneApp.Bank) BuildBank(card);
            else if (App is PhoneApp.Supplier or PhoneApp.Tools) BuildSupplier(card);
            else BuildHome(card);
            if (Application.isPlaying) EventSystem.current?.SetSelectedGameObject(back.gameObject);
            Refresh();
        }

        public void Close()
        {
            ShopCanvas.Remove(ref _backdrop);
            _summary = _visits = _money = _details = null;
            _toolStock = _toolStatus = null;
            _buyTalisman = null;
            _rows = null;
            _shownRows = null;
        }

        public void Submit()
        {
            var button = EventSystem.current?.currentSelectedGameObject?.GetComponent<Button>();
            if (button != null && button.interactable && button.transform.IsChildOf(_backdrop))
                button.onClick.Invoke();
        }

        public void Tick(float now)
        {
            if (!IsOpen || now < _refreshAt) return;
            _refreshAt = now + 0.25f;
            Refresh();
        }

        void BuildHome(RectTransform card)
        {
            var grid = ShopCanvas.Box(card, "앱 격자", new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            ShopCanvas.Height(grid, 463f);
            var layout = grid.gameObject.AddComponent<GridLayoutGroup>();
            layout.cellSize = new Vector2(238, 104);
            layout.spacing = new Vector2(12, 12);
            layout.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            layout.constraintCount = 3;
            bool night = _cycle.Phase == DayPhase.Night;
            foreach (var app in Apps)
            {
                bool locked = _cycle.State.day < app.day && !(app.page == PhoneApp.Supplier && _cycle.ToolsUnlocked);
                bool online = !night || app.night;
                bool available = app.page != PhoneApp.Home && online && !locked;
                string status = !online ? "연결 없음" : locked ? $"{app.day}일차에 열려요" :
                    available ? "" : "나중에 열려요";
                var button = _ui.Button(grid, app.name + (status.Length == 0 ? "" : "\n" + status),
                    available ? () => Open(app.page) : null);
                if (locked || !online || !available) DrawLock((RectTransform)button.transform);
            }
        }

        void BuildSupplier(RectTransform card)
        {
            var tabs = Row(card, 44, fixedHeight: true);
            if (App != PhoneApp.Tools)
            {
                var tools = _ui.Button(tabs, "무속", _cycle.ToolsUnlocked ? () => Open(PhoneApp.Tools) : null);
                tools.GetComponent<LayoutElement>().preferredWidth = 120;
            }
            else
            {
                var selected = ShopCanvas.Box(tabs, "선택된 탭", Vector2.one * 0.5f, Vector2.zero, Vector2.zero);
                selected.gameObject.AddComponent<LayoutElement>().preferredWidth = 120;
                ShopCanvas.Paint(selected, TableStripe);
                var label = _ui.Label(selected, "무속", 17, ShopCanvas.Accent, TextAnchor.MiddleCenter);
                ShopCanvas.Fill(label.rectTransform, 6);
            }
            if (!_cycle.ToolsUnlocked)
            {
                ShopCanvas.Height(_ui.Label(card, $"{BalanceConfig.TalismanUnlockDay}일차에 무속 탭이 열려요.", 19, ShopCanvas.Muted), 52);
                return;
            }
            if (App != PhoneApp.Tools) return;
            _toolStock = _ui.Label(card, "", 21, ShopCanvas.Ink);
            ShopCanvas.Height(_toolStock, 58);
            _buyTalisman = _ui.Button(card, $"부적 1장 구매 · {BalanceConfig.TalismanPrice:N0}원", () =>
            {
                if (_lastPurchaseFrame == Time.frameCount) return;
                _lastPurchaseFrame = Time.frameCount;
                _cycle.TryBuyTalisman();
                RefreshTools();
            });
            _toolStatus = _ui.Label(card, "", 17, ShopCanvas.Muted);
            ShopCanvas.Height(_toolStatus, 38);
        }

        void RefreshTools()
        {
            if (_toolStock == null) return;
            string stock = $"보유 부적 {_cycle.State.tools.talisman}장   ·   지갑 {_cycle.State.money:N0}원";
            string problem = _cycle.TalismanPurchaseProblem;
            if (_toolStock.text != stock) _toolStock.text = stock;
            if (_toolStatus.text != (problem ?? "")) _toolStatus.text = problem ?? "";
            _buyTalisman.interactable = problem == null;
        }

        static void DrawLock(RectTransform parent)
        {
            var shackle = ShopCanvas.Box(parent, "자물쇠 고리", new Vector2(1f, 1f), new Vector2(12f, 13f), new Vector2(-13f, -13f));
            var outline = shackle.gameObject.AddComponent<Image>();
            outline.color = ShopCanvas.Muted;
            outline.raycastTarget = false;
            var fill = ShopCanvas.Box(shackle, "자물쇠 안쪽", new Vector2(0.5f, 1f), new Vector2(8f, 11f), new Vector2(0f, -2f));
            ShopCanvas.Paint(fill, new Color(0.28f, 0.34f, 0.36f));
            var body = ShopCanvas.Box(parent, "자물쇠 몸체", new Vector2(1f, 1f), new Vector2(16f, 11f), new Vector2(-11f, -19f));
            ShopCanvas.Paint(body, ShopCanvas.Muted);
        }

        void BuildLedger(RectTransform card)
        {
            var tabs = Row(card, 36);
            var labels = new[] { "오늘", "어제", "최근 7일" };
            for (int i = 0; i < labels.Length; i++)
            {
                int period = i;
                var tab = _ui.Button(tabs, labels[i], () => { _period = period; Refresh(); });
                tab.GetComponent<LayoutElement>().preferredWidth = 110f;
            }
            _summary = _ui.Label(card, "", 21, ShopCanvas.Ink);
            ShopCanvas.Height(_summary, 48);
            _visits = _ui.Label(card, "", 16, ShopCanvas.Muted);
            ShopCanvas.Height(_visits, 74);
            string[] headings = { "기계", "판", "매출", "획득", "원가", "환원율", "화냄", "미사용 동전", "고장 시간" };
            var header = TableRow(card, 32, true);
            for (int i = 0; i < headings.Length; i++) Cell(header, i, headings[i], ShopCanvas.Accent);
            _rows = new Text[_cycle.State.machines.Length][];
            _shownRows = new (int, int, int, int, int, int, int, int)?[_rows.Length];
            for (int i = 0; i < _rows.Length; i++)
            {
                var row = TableRow(card, 35, i % 2 == 0);
                _rows[i] = new Text[headings.Length];
                for (int j = 0; j < headings.Length; j++) _rows[i][j] = Cell(row, j, "", ShopCanvas.Ink);
            }
            ShopCanvas.Height(_ui.Label(card, "미사용 동전은 주머니 / 기계 순서예요.", 15, ShopCanvas.Muted), 27);
        }

        void BuildBank(RectTransform card)
        {
            _money = _ui.Label(card, "", 32, ShopCanvas.Ink);
            ShopCanvas.Height(_money, 74);
            _details = _ui.Label(card, "", 22, ShopCanvas.Muted);
            ShopCanvas.Height(_details, 172);
            foreach (string label in new[] { "미리 내기", "환불", "동전 교환", "가게 내놓기" })
                _ui.Button(card, $"{label} · 나중에 열려요", null);
        }

        void Refresh()
        {
            if (App == PhoneApp.Tools) RefreshTools();
            else if (App == PhoneApp.Bank)
            {
                var state = _cycle.State;
                _money.text = $"지갑  {state.money:N0}원";
                string due = _cycle.NextPaymentDay == 0 ? "예정된 납부가 없어요." :
                    $"다음 납부  {_cycle.NextPaymentDay}일차 · {_cycle.NextPaymentAmount:N0}원";
                _details.text = $"{due}\n밀린 돈  {state.overdue:N0}원\n미납 비용  {state.unpaid:N0}원";
            }
            else if (App == PhoneApp.Ledger)
            {
                var ledger = _period == 0 ? _cycle.Ledger : Claw.Ledger.Read(_cycle, _period == 1 ? 1 : 0, _period == 2 ? 7 : 1);
                MachineLedger angry = null;
                foreach (var machine in ledger.perMachine)
                    if (machine.angry > (angry?.angry ?? 0)) angry = machine;
                string period = _period == 0 ? "오늘" : _period == 1 ? "어제" : "최근 7일";
                _summary.text = angry != null && angry.angry > 0
                    ? $"{period} {angry.machineId + 1}번 기계에서 손님 {angry.angry}명이 화내고 나갔어요."
                    : $"{period} 화내고 나간 손님이 없어요.";
                _visits.text = $"예정 방문 {ledger.scheduledVisits}건   입장 {ledger.admittedVisits}건   한 판 이상 {ledger.playedVisits}건   동전 없어 나감 {ledger.noChangeDepartures}건\n"
                    + $"손님 {ledger.customerPlays}판   평균 판 {ledger.AverageRoundSeconds:F1}초   평균 점유 {ledger.AverageOccupiedSeconds:F1}초   입장당 {ledger.PlaysPerAdmission:F1}판\n"
                    + $"지폐함 {ledger.billIncome:N0}원   매출 {ledger.Revenue:N0}원   미사용 주머니 {ledger.unusedPocket:N0}원 / 기계 {ledger.unusedMachine:N0}원";
                for (int i = 0; i < _rows.Length; i++)
                {
                    int id = _cycle.State.machines[i].id;
                    MachineLedger machine = null;
                    foreach (var entry in ledger.perMachine)
                    {
                        if (entry.machineId != id) continue;
                        machine = entry;
                        break;
                    }

                    var values = (plays: machine?.plays ?? 0, revenue: machine?.revenue ?? 0,
                        prizes: machine?.prizesOut ?? 0, cost: machine?.prizeCost ?? 0, angry: machine?.angry ?? 0,
                        pocket: machine?.unusedPocket ?? 0, machine: machine?.unusedMachine ?? 0,
                        brokenMinutes: BrokenMinutes(machine?.brokenSeconds ?? 0f));
                    if (_shownRows[i].HasValue && _shownRows[i].Value == values) continue;
                    _shownRows[i] = values;
                    var row = _rows[i];
                    row[0].text = $"{id + 1}번";
                    row[1].text = $"{values.plays:N0}";
                    row[2].text = $"{values.revenue:N0}원";
                    row[3].text = $"{values.prizes:N0}";
                    row[4].text = $"{values.cost:N0}원";
                    row[5].text = machine?.Payout?.ToString("P0") ?? "—";
                    row[6].text = $"{values.angry:N0}명";
                    row[7].text = $"{values.pocket / BalanceConfig.CoinWon} / {values.machine / BalanceConfig.CoinWon}개";
                    row[8].text = BrokenTime(values.brokenMinutes);
                }
            }
        }

        static int BrokenMinutes(float seconds) => (int)(seconds / BalanceConfig.OpenSeconds *
            (BalanceConfig.CloseHour - BalanceConfig.OpenHour) * BalanceConfig.MinutesPerHour);

        static string BrokenTime(int time)
        {
            int hours = time / BalanceConfig.MinutesPerHour;
            int minutes = time % BalanceConfig.MinutesPerHour;
            return hours > 0 ? $"{hours}시간 {minutes}분" : $"{minutes}분";
        }

        static RectTransform Row(Transform parent, int height, bool fixedHeight = false)
        {
            var row = ShopCanvas.Box(parent, "한 줄", new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            ShopCanvas.Height(row, height);
            if (fixedHeight)
            {
                var size = row.GetComponent<LayoutElement>();
                size.minHeight = height;
                size.flexibleHeight = 0f;
            }
            var layout = row.gameObject.AddComponent<HorizontalLayoutGroup>();
            layout.childControlWidth = layout.childControlHeight = true;
            layout.childForceExpandWidth = false;
            layout.childForceExpandHeight = true;
            layout.spacing = 6f;
            return row;
        }

        static RectTransform TableRow(Transform parent, int height, bool stripe)
        {
            var row = Row(parent, height);
            if (stripe) ShopCanvas.Paint(row, TableStripe);
            return row;
        }

        Text Cell(RectTransform row, int index, string value, Color color)
        {
            var text = _ui.Label(row, value, 15, color, TextAnchor.MiddleCenter);
            text.gameObject.AddComponent<LayoutElement>().preferredWidth = index switch
            {
                0 => 51, 2 or 4 => 105, 7 => 110, 8 => 85, _ => 60
            };
            return text;
        }
    }
}
