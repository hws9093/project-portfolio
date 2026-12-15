using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace SpiritRuins.Campaign
{
    public partial class CampaignStage
    {
        [HideInInspector] public Sprite shopSeed, shopCoin;

        private static readonly Color LedgerInk = new Color32(61, 42, 39, 255);
        private static readonly int[] StockPrices = { 8, 6 };
        private static readonly string[] StockNames = { "생명 그릇", "스프링 씨앗" };
        private static readonly string[] StockEffects = { "꺼내 입으면 한 번\n대신 맞아 준다.", "발밑에서 터져\n높이 뛰어오른다." };
        private GameObject shopRoot;
        private Text shopWallet, ledgerName, ledgerEffect, ledgerState;
        private Image ledgerEmblem;
        private Button shopBack, shopNext;
        private int viewedStock;
        private readonly Button[] trays = new Button[2];
        private readonly Text[] priceTags = new Text[2];
        private readonly Image[] stockIcons = new Image[2];
        private readonly GameObject[] trayMarkers = new GameObject[2];

        private void ShowStall()
        {
            if (!shopRoot) BuildStall();
            SetShopNavigation(true);
            shopWallet.text = Record.wallet.ToString();
            for (int i = 0; i < trays.Length; i++)
            {
                bool packed = i == 0 ? packedVessel : packedSeed;
                int price = StockPrices[i];
                trays[i].interactable = !packed && Record.wallet >= price;
                stockIcons[i].color = packed ? new Color(.6f, .6f, .6f, .7f) : Color.white;
                priceTags[i].text = packed ? "소지 중" : price.ToString();
            }
            PreviewStock(viewedStock);
            var focused = trays[viewedStock].interactable ? trays[viewedStock] : shopNext;
            if (EventSystem.current) EventSystem.current.SetSelectedGameObject(focused.gameObject);
            if (focused == shopNext) ClearTrayFocus();
        }

        private Text StallText(Transform parent, string name, string text, int size, Color color,
                               float left, float bottom, float right, float top, TextAnchor align = TextAnchor.MiddleCenter)
        {
            var label = Label(parent, name, size, color, align);
            Place(label.rectTransform, left, bottom, right, top);
            label.resizeTextForBestFit = true;
            label.resizeTextMinSize = 10;
            label.resizeTextMaxSize = size;
            label.text = text;
            return label;
        }

        private Image StallIcon(Transform parent, string name, Sprite sprite, float x0, float y0, float x1, float y1)
        {
            var image = Surface(parent, name, Color.white);
            image.sprite = sprite;
            image.preserveAspect = true;
            Place(image.rectTransform, x0, y0, x1, y1);
            return image;
        }

        private static void OnShopEvent(Button button, EventTriggerType type, UnityEngine.Events.UnityAction<BaseEventData> action)
        {
            var events = button.GetComponent<EventTrigger>();
            if (!events) events = button.gameObject.AddComponent<EventTrigger>();
            var entry = new EventTrigger.Entry { eventID = type };
            entry.callback.AddListener(action);
            events.triggers.Add(entry);
        }

        private void BuildStall()
        {
            var backing = Surface(dialogRoot.transform, "Merchant stall", new Color32(23, 26, 32, 255));
            shopRoot = backing.gameObject;
            Place(backing.rectTransform, 0, 0, 1, 1);
            var frame = new GameObject("Shop frame", typeof(RectTransform), typeof(RectMask2D)).GetComponent<RectTransform>();
            frame.SetParent(shopRoot.transform, false);
            var fit = frame.gameObject.AddComponent<AspectRatioFitter>();
            fit.aspectRatio = 16f / 9f;
            fit.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
            var backdrop = Surface(frame, "Aqueduct workshop", Color.white);
            var board = backdrop.rectTransform;
            Place(board, 0, -.072f, 1, 1);
            backdrop.sprite = Resources.Load<Sprite>("MerchantStall");

            StallText(board, "Painted sign", "유적의 상인", 40, Parchment, .075f,.85f,.293f,.964f);
            shopWallet = StallText(board, "Money in purse", "", 38, Parchment, .893f,.87f,.967f,.964f);
            ledgerName = StallText(board, "Ledger name", "", 30, LedgerInk, .75f,.67f,.955f,.79f);
            ledgerName.fontStyle = FontStyle.Bold;
            var rule = Surface(board, "Ink rule", new Color32(128,91,68,255));
            Place(rule.rectTransform, .757f,.668f,.955f,.673f);
            ledgerEffect = StallText(board, "Ledger description", "", 24, LedgerInk, .749f,.54f,.961f,.658f);
            ledgerEmblem = StallIcon(board, "Ledger illustration", null, .81f,.422f,.91f,.535f);
            ledgerState = StallText(board, "Purchase feedback", "", 17, LedgerInk, .75f,.366f,.958f,.429f);
            for (int i = 0; i < trays.Length; i++) BuildTray(board, i);

            shopBack = ShopAction(board, "Back to results", "‹  결과로", .015f, .18f, KeyCode.Escape, TextAnchor.MiddleLeft);
            shopNext = ShopAction(board, "Travel onward", Places[chapter + 1] + "  ›", .76f, .985f, KeyCode.Return, TextAnchor.MiddleRight);
        }

        private void SetShopNavigation(bool visible)
        {
            ledgerState.enabled = visible;
            if (!visible) ClearTrayFocus();
            shopBack.gameObject.SetActive(visible);
            shopNext.gameObject.SetActive(visible);
        }

        private void ClearTrayFocus()
        {
            foreach (var marker in trayMarkers) marker.SetActive(false);
        }

        private Button ShopAction(Transform board, string name, string caption, float x0, float x1,
                                  KeyCode key, TextAnchor alignment)
        {
            var button = MenuButton(board, name, 19, out var label);
            Place((RectTransform)button.transform, x0,.066f,x1,.12f);
            button.targetGraphic.color = Color.clear;
            button.targetGraphic = label;
            label.text = caption;
            label.alignment = alignment;
            label.color = Color.white;
            var colors = button.colors;
            colors.normalColor = Parchment;
            colors.selectedColor = colors.highlightedColor = Brass;
            button.colors = colors;
            OnShopEvent(button, EventTriggerType.Select, _ => ClearTrayFocus());
            button.onClick.AddListener(() => HandleMenuAction(key));
            return button;
        }

        private void BuildTray(Transform board, int index)
        {
            bool life = index == 0;
            float left = life ? .276f : .529f;
            float right = life ? .499f : .718f;
            var face = Surface(board, life ? "Life vessel" : "Spring seed", Color.clear);
            var rect = face.rectTransform;
            Place(rect, left,.132f,right,.43f);
            face.raycastTarget = true;
            var button = trays[index] = face.gameObject.AddComponent<Button>();
            button.targetGraphic = face;
            button.transition = Selectable.Transition.None;
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            var illustration = Resources.Load<Sprite>(life ? "ShopLifeVessel" : "ShopSpringSeed");
            stockIcons[index] = StallIcon(rect, "Merchandise", illustration, .19f,.36f,.81f,.99f);
            StallIcon(rect, "Coin", shopCoin, .28f,.021f,.47f,.242f);
            priceTags[index] = StallText(rect, "Price", "", 30, Parchment, .5f,.025f,.91f,.237f, TextAnchor.MiddleLeft);
            var marker = Surface(rect, "Selected tray", Color.clear);
            Place(marker.rectTransform,.02f,.35f,.98f,.99f);
            trayMarkers[index] = marker.gameObject;
            for (int corner = 0; corner < 4; corner++)
            {
                float x = corner % 2, y = corner / 2;
                float dx = x == 0 ? 1 : -1, dy = y == 0 ? 1 : -1;
                var horizontal = Surface(marker.transform, "Corner", Brass);
                var vertical = Surface(marker.transform, "Corner", Brass);
                Place(horizontal.rectTransform, Mathf.Min(x,x+dx*.08f),Mathf.Min(y,y+dy*.025f),Mathf.Max(x,x+dx*.08f),Mathf.Max(y,y+dy*.025f));
                Place(vertical.rectTransform, Mathf.Min(x,x+dx*.012f),Mathf.Min(y,y+dy*.14f),Mathf.Max(x,x+dx*.012f),Mathf.Max(y,y+dy*.14f));
            }
            OnShopEvent(button, EventTriggerType.PointerEnter, _ => {
                if (EventSystem.current) EventSystem.current.SetSelectedGameObject(button.gameObject);
                PreviewStock(index);
            });
            OnShopEvent(button, EventTriggerType.Select, _ => {
                PreviewStock(index);
            });
            button.onClick.AddListener(() => Buy(life));
        }

        private void PreviewStock(int index)
        {
            viewedStock = index;
            for (int i = 0; i < trays.Length; i++) trayMarkers[i].SetActive(i == index);
            bool life = index == 0;
            int price = StockPrices[index];
            bool packed = life ? packedVessel : packedSeed;
            ledgerName.text = StockNames[index];
            ledgerEffect.text = StockEffects[index];
            ledgerEmblem.sprite = stockIcons[index].sprite;
            var action = life ? CampaignAction.UseVessel : CampaignAction.UseSeed;
            string binding = CampaignBindings.Label(action);
            ledgerState.text = packed ? $"소지 중 · [{binding}] 사용" : Record.wallet < price ? $"동전 {price - Record.wallet}개 부족" : $"구매 후 [{binding}] 사용";
        }
    }
}
