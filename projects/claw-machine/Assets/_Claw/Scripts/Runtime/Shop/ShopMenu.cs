using System;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace Claw
{
    public sealed class ShopMenu : MonoBehaviour
    {
        public Font font;
        ShopCanvas _ui;
        RectTransform _page;
        SaveTree[] _slots;
        int _selected;

        public SaveTree Selected => _slots?[_selected];

        void Start()
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            _ui = new ShopCanvas(transform, font);
            try
            {
                _slots = Enumerable.Range(1, BalanceConfig.SaveSlots).Select(slot => new SaveTree(ShopLaunch.Root, slot)).ToArray();
                var latest = _slots.Select((tree, slot) => (tree, slot)).Where(pair => pair.tree.LastPlayed != null)
                    .OrderByDescending(pair => pair.tree.LastPlayed.createdAt).FirstOrDefault();
                int lastSlot = ShopLaunch.LastSlot;
                _selected = lastSlot >= 1 && lastSlot <= _slots.Length && _slots[lastSlot - 1].LastPlayed != null
                    ? lastSlot - 1 : latest.slot;
                ShowHome();
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException)
            {
                var page = Page("저장을 읽을 수 없어요", 570, 266);
                Line(page, "저장 폴더에 다시 접근할 수 있는지 확인해 주세요.");
                _ui.Button(page, "나가기", Application.Quit);
            }
        }

        public void SelectSlot(int slot)
        {
            if (slot >= 1 && slot <= BalanceConfig.SaveSlots) _selected = slot - 1;
        }

        public void NewGame()
        {
            if (Selected.Nodes.Count == 0)
            {
                ShopLaunch.Begin(Selected, false);
                return;
            }

            var page = Page("새로 시작", 540, 322);
            Line(page, $"슬롯 {_selected + 1}의 기존 날과 갈래를 덮어쓸까요?\n프롤로그를 마치면 첫 아침이 저장돼요.", 68);
            _ui.Button(page, "덮어쓰기", () => ShopLaunch.Begin(Selected, true));
            _ui.Button(page, "뒤로", ShowSlotSelection);
        }

        public bool ContinueGame() => Selected.LastPlayed != null && OpenNode(Selected.LastPlayed.nodeId);

        public bool OpenNode(string nodeId)
        {
            if (ShopLaunch.Continue(Selected, nodeId, out var fallback)) return true;
            var page = Page("이 저장은 열 수 없어요", 570, 336);
            if (fallback != null)
            {
                Line(page, $"같은 갈래의 {fallback.day}일차 아침으로 돌아갈 수 있어요.");
                _ui.Button(page, $"{fallback.day}일차 열기", () => OpenNode(fallback.nodeId));
            }
            else Line(page, "지난 날 고르기에서 다른 저장을 열 수 있어요.");
            _ui.Button(page, "지난 날 고르기", ShowDays);
            return false;
        }

        void ShowHome()
        {
            var page = Page("인형뽑기방", 490, 530);
            _ui.Button(page, Selected.LastPlayed == null ? "이어하기" :
                $"이어하기   {Selected.LastPlayed.day}일차 · {Selected.LastPlayed.money:N0}원",
                Selected.LastPlayed == null ? null : () => ContinueGame());
            _ui.Button(page, "지난 날 고르기", ShowDays);
            _ui.Button(page, "새로 시작", ShowSlotSelection);
            _ui.Button(page, "엔딩 목록", ShowEndings);
            _ui.Button(page, "설정", ShowSettings);
            _ui.Button(page, "나가기", Application.Quit);
        }

        void ShowSlotSelection()
        {
            var page = Page("새로 시작", 540, 338);
            for (int i = 0; i < _slots.Length; i++)
            {
                int slot = i + 1;
                var entry = _slots[i].LastPlayed;
                string detail = entry != null ? $"{entry.day}일차 · {entry.money:N0}원"
                    : _slots[i].Nodes.Count == 0 ? "비어 있음" : $"저장 {_slots[i].Nodes.Count}개";
                _ui.Button(page, $"슬롯 {slot}   {detail}",
                    () => { SelectSlot(slot); NewGame(); });
            }
            _ui.Button(page, "뒤로", ShowHome);
        }

        void ShowDays()
        {
            var page = Page("지난 날 고르기", 1040, 580);
            for (int i = 0; i < _slots.Length; i++)
            {
                int slot = i + 1;
                _ui.Button(page, $"슬롯 {slot}" + (i == _selected ? " · 선택됨" : ""),
                    () => { SelectSlot(slot); ShowDays(); });
            }
            if (Selected.Nodes.Count == 0) Line(page, "이 슬롯에는 저장된 아침이 없어요.");
            else
            {
                var scroll = ShopCanvas.Box(page, "날짜 목록", new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
                ShopCanvas.Height(scroll, 245);
                var viewport = ShopCanvas.Box(scroll, "보기 영역", new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
                ShopCanvas.Fill(viewport);
                viewport.gameObject.AddComponent<RectMask2D>();
                var content = ShopCanvas.Box(viewport, "갈래", Vector2.up, Vector2.zero, Vector2.zero);
                content.anchorMax = Vector2.one;
                ShopCanvas.Column(content);
                var fit = content.gameObject.AddComponent<ContentSizeFitter>();
                fit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
                // Prefer the widest branch so dates can be reached with horizontal scrolling.
                fit.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
                var scroller = scroll.gameObject.AddComponent<ScrollRect>();
                scroller.viewport = viewport;
                scroller.content = content;
                scroller.movementType = ScrollRect.MovementType.Clamped;
                scroller.scrollSensitivity = 46;

                int branchNumber = 0;
                foreach (var branch in Selected.Nodes.OrderBy(entry => entry.createdAt).GroupBy(entry => entry.branchId))
                {
                    var row = ShopCanvas.Box(content, "갈래", Vector2.up, Vector2.zero, Vector2.zero);
                    var layout = row.gameObject.AddComponent<HorizontalLayoutGroup>();
                    layout.spacing = 8;
                    layout.childControlWidth = layout.childControlHeight = true;
                    layout.childForceExpandWidth = layout.childForceExpandHeight = false;
                    ShopCanvas.Height(row, 92);
                    var label = _ui.Label(row, $"갈래 {++branchNumber}", 16, ShopCanvas.Accent);
                    label.gameObject.AddComponent<LayoutElement>().preferredWidth = 74;
                    foreach (var entry in branch.OrderBy(entry => entry.day))
                    {
                        bool readable = Selected.IsReadable(entry);
                        string text = $"{entry.day}일차 · {entry.money:N0}원\n평판 {entry.reputation:0} · 원한 {entry.grudge:0} · 소문 {entry.rumor:0}\n" +
                            (!readable ? "열 수 없음" : entry.endingDay.HasValue ? $"폐업 {entry.endingDay}일차" : $"연체 {entry.overdueCount}회");
                        var button = _ui.Button(row, text, () => OpenNode(entry.nodeId));
                        var element = button.GetComponent<LayoutElement>();
                        element.preferredWidth = 200;
                        element.preferredHeight = 84;
                    }
                }
            }
            _ui.Button(page, "뒤로", ShowHome);
        }

        void ShowEndings()
        {
            var page = Page("엔딩 목록", 544, 282);
            var endings = _slots.SelectMany((tree, index) => tree.Nodes.Where(entry => entry.endingDay.HasValue)
                .Select(entry => $"슬롯 {index + 1} · {entry.endingDay}일차")).Distinct().ToArray();
            Line(page, endings.Length == 0 ? "도달한 엔딩이 없어요." : "폐업\n" + string.Join("   ", endings), 76);
            _ui.Button(page, "뒤로", ShowHome);
        }

        void ShowSettings()
        {
            var page = Page("설정", 530, 277);
            var automatic = ShopLaunch.CollectCashAutomatically;
            _ui.Button(page, $"교환기 지폐 걷기   {(automatic ? "자동" : "직접")}", () =>
            {
                ShopLaunch.SetCashCollectionPreference(!automatic);
                ShowSettings();
            });
            _ui.Button(page, "뒤로", ShowHome);
        }

        RectTransform Page(string title, float width, float height)
        {
            ShopCanvas.Remove(ref _page);
            _page = _ui.Backdrop(title, 0.96f);
            var page = _ui.Card(_page, width, height);
            ShopCanvas.Column(page, 28);
            ShopCanvas.Height(_ui.Label(page, title, 36, ShopCanvas.Accent), 56);
            return page;
        }

        void Line(RectTransform page, string content, float height = 42) =>
            ShopCanvas.Height(_ui.Label(page, content, 18, ShopCanvas.Ink), height);
    }
}
