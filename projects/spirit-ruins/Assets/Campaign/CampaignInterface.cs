using SpiritRuins.Title;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace SpiritRuins.Campaign
{
    public partial class CampaignStage
    {
        private static readonly Color Ink = new Color32(15, 32, 37, 244);
        private static readonly Color Slate = new Color32(34, 57, 59, 255);
        private static readonly Color Parchment = new Color32(242, 236, 207, 255);
        private static readonly Color Brass = new Color32(238, 197, 109, 255);
        private static readonly Color Sage = new Color32(177, 205, 184, 255);
        private static readonly string[] SkillHelp = {
            "", "단층파  [{0}]   앞쪽 땅을 가른다. [{1} + {0}] 돌기둥",
            "파문탄  [{0}]   맞은 자리에서 물결이 퍼진다. [{1} / {2}] 조준",
            "불꽃탄  [{0}]   발톱 끝에서 세 갈래 불꽃을 쏜다.",
            "돌풍  [{0}] 앞쪽 돌진   [{1} + {0}] 상승   돌진 중 투사체를 쳐낸다.",
            "그림자 회피  [{0}]   주변을 베며 잠시 공격을 흘린다.",
            "관통광  [{0}]   앞을 꿰뚫는다. [{1} + {0}] 위로 발사"
        };
        private float chapterTitleUntil, fieldHintUntil;
        private Font interfaceFont;
        private CanvasGroup hudGroup;
        private Image heart;
        public Sprite silverCoinIcon, goldCoinIcon;
        private Text bronzeAmount, silverAmount, goldAmount;
        private int previousCollectionSize = -1;
        private Text areaTitle, dialogTitle, dialogBody;
        private GameObject dialogRoot;
        private RectTransform dialogCard, commandRow;
        private readonly Button[] commands = new Button[4];
        private readonly Text[] commandLabels = new Text[4];
        private readonly KeyCode[] commandKeys = new KeyCode[4];
        private RectTransform pauseWindow;
        private Image menuOverlay;
        private Text pausedPlace;
        private readonly Button[] pauseButtons = new Button[4];
        private static readonly KeyCode[] PauseKeys = { KeyCode.Escape, KeyCode.R, KeyCode.S, KeyCode.T };
        private RuinsSettingsMenu preferences;
        private int lastElement = -1, lastSpiritMask = -1;
        private bool lastReady;

        private static void Place(RectTransform rect, float left, float bottom, float right, float top,
                                  float insetLeft = 0, float insetBottom = 0, float insetRight = 0, float insetTop = 0)
        {
            rect.anchorMin = new Vector2(left, bottom);
            rect.anchorMax = new Vector2(right, top);
            rect.offsetMin = new Vector2(insetLeft, insetBottom);
            rect.offsetMax = new Vector2(-insetRight, -insetTop);
        }

        private static Image Surface(Transform parent, string objectName, Color color)
        {
            var image = new GameObject(objectName, typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            image.rectTransform.SetParent(parent, false);
            image.color = color;
            image.raycastTarget = false;
            return image;
        }

        private Text Label(Transform parent, string objectName, int size, Color color, TextAnchor align)
        {
            var label = new GameObject(objectName, typeof(RectTransform), typeof(Text)).GetComponent<Text>();
            label.rectTransform.SetParent(parent, false);
            label.font = interfaceFont;
            label.fontSize = size;
            label.color = color;
            label.alignment = align;
            label.raycastTarget = false;
            return label;
        }

        private Text BuildCoinCounter(Transform parent, string label, Sprite sprite, float right, float width)
        {
            var coin = Surface(parent, label + " icon", Color.white);
            coin.sprite = sprite;
            coin.preserveAspect = true;
            Place(coin.rectTransform, 1, .5f, 1, .5f, -right-width-27, -13, right+width+1, -13);

            var amount = Label(parent, label, 19, Parchment, TextAnchor.MiddleLeft);
            Place(amount.rectTransform, 1, .5f, 1, .5f, -right-width, -16, right, -16);
            var shadow = amount.gameObject.AddComponent<Shadow>();
            shadow.effectColor = new Color32(13, 17, 21, 250);
            shadow.effectDistance = new Vector2(1.5f, -2);
            return amount;
        }

        private void RefreshCoinCounters()
        {
            if (previousCollectionSize == Record.collected.Count) return;
            previousCollectionSize = Record.collected.Count;
            string bronzePrefix = chapter + ".0.";
            string silverPrefix = chapter + ".1.";
            int bronze = 0, silver = 0, gold = 0;
            foreach (string id in Record.collected)
            {
                if (id.StartsWith(bronzePrefix, System.StringComparison.Ordinal)) bronze++;
                else if (id.StartsWith(silverPrefix, System.StringComparison.Ordinal)) silver++;
                else if (id.Contains(".2.")) gold++;
            }
            bronzeAmount.text = bronze.ToString();
            silverAmount.text = silver.ToString();
            goldAmount.text = gold + "/18";
        }

        private Button MenuButton(Transform parent, string objectName, int size, out Text label)
        {
            var face = Surface(parent, objectName, Slate);
            face.raycastTarget = true;
            var button = face.gameObject.AddComponent<Button>();
            button.targetGraphic = face;
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            var colors = button.colors;
            colors.highlightedColor = new Color(1.3f, 1.3f, 1.1f);
            colors.selectedColor = Brass;
            colors.pressedColor = Sage;
            colors.disabledColor = new Color(.72f, .72f, .72f, 1);
            button.colors = colors;
            label = Label(face.transform, "Label", size, Parchment, TextAnchor.MiddleCenter);
            Place(label.rectTransform, 0, 0, 1, 1, 8, 2, 8, 2);
            return button;
        }

        private static readonly string[] GuardianTitles = {
            "", "석문 수호상", "수문의 뱀", "화로 거인", "절벽의 가면", "벽 속 파수꾼", "천문 렌즈", "타락한 정령왕"
        };
        private RectTransform guardianMeter, healthFill, damageTrail;
        private Text healthPercent;
        private int shownHealth = -1;
        private float trailUntil;

        private void BuildGuardianMeter(Transform hud)
        {
            guardianMeter = new GameObject("Guardian health", typeof(RectTransform)).GetComponent<RectTransform>();
            guardianMeter.SetParent(hud, false);
            Place(guardianMeter, .12f, 1, .69f, 1, 0, -48, 0, 8);

            var title = Label(guardianMeter, "Guardian name", 20, Parchment, TextAnchor.MiddleLeft);
            title.text = GuardianTitles[chapter];
            healthPercent = Label(guardianMeter, "Remaining health", 19, Color.white, TextAnchor.MiddleRight);
            foreach (var label in new[]{title, healthPercent})
            {
                Place(label.rectTransform, 0, 0, 1, 1, 3, 12, 3, 0);
                label.fontStyle = FontStyle.Bold;
                var shadow = label.gameObject.AddComponent<Outline>();
                shadow.effectColor = new Color32(25, 19, 30, 245);
                shadow.effectDistance = new Vector2(1, -1);
            }
            var rim = Surface(guardianMeter, "Iron rim", new Color32(33, 29, 37, 255));
            Place(rim.rectTransform, 0, 0, 1, 0, 0, 0, 0, -13);
            var bevel = Surface(rim.transform, "Bronze edge", new Color32(174, 143, 108, 255));
            Place(bevel.rectTransform, 0, 0, 1, 1, 1, 1, 1, 1);
            var track = Surface(bevel.transform, "Empty health", new Color32(56, 39, 50, 255));
            Place(track.rectTransform, 0, 0, 1, 1, 2, 2, 2, 2);
            damageTrail = Surface(track.transform, "Recent damage", new Color32(255, 216, 150, 255)).rectTransform;
            healthFill = Surface(track.transform, "Current health", new Color32(165, 56, 71, 255)).rectTransform;
            Place(damageTrail, 0, 0, 1, 1);
            Place(healthFill, 0, 0, 1, 1);
            var light = Surface(healthFill, "Enamel highlight", new Color32(239, 112, 102, 255));
            Place(light.rectTransform, 0, .56f, 1, 1);
            guardianMeter.gameObject.SetActive(false);
        }

        internal void RefreshGuardianMeter()
        {
            if (!guardianMeter) return;
            bool visible = arena.ShowGuardHud && !Record.ending;
            if (guardianMeter.gameObject.activeSelf != visible)
            {
                guardianMeter.gameObject.SetActive(visible);
                shownHealth = -1;
            }
            if (!visible) return;
            int hp = arena.CurrentHealth;
            float fraction = (float)hp / arena.MaxHealth;
            if (hp != shownHealth)
            {
                if (shownHealth < 0 || hp > shownHealth) damageTrail.anchorMax = new Vector2(fraction, 1);
                healthFill.anchorMax = new Vector2(fraction, 1);
                healthPercent.text = (100f * fraction).ToString("0.0") + "%";
                shownHealth = hp;
                trailUntil = Time.time + .32f;
            }
            if (Time.time > trailUntil && damageTrail.anchorMax.x > fraction)
                damageTrail.anchorMax = new Vector2(Mathf.MoveTowards(damageTrail.anchorMax.x, fraction, Time.deltaTime * .55f), 1);
        }

        private void BuildInterface()
        {
            var canvas = status.canvas;
            var scaler = canvas.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1280, 720);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = .5f;
            if (!canvas.GetComponent<GraphicRaycaster>()) canvas.gameObject.AddComponent<GraphicRaycaster>();
            if (!EventSystem.current)
            {
                var events = new GameObject("Campaign menu input", typeof(EventSystem), typeof(StandaloneInputModule));
                events.GetComponent<EventSystem>().sendNavigationEvents = false;
            }
            else EventSystem.current.sendNavigationEvents=false;
            interfaceFont = Font.CreateDynamicFontFromOSFont(new[] { "Malgun Gothic", "Arial" }, 24);
            if (!interfaceFont) interfaceFont = status.font;
            var overlay = new GameObject("Field HUD", typeof(RectTransform), typeof(CanvasGroup)).GetComponent<RectTransform>();
            overlay.SetParent(canvas.transform,false);
            Place(overlay,0,0,1,1);
            var hud = Surface(overlay, "Campaign HUD", Ink);
            hud.enabled = false;
            chapterTitleUntil = Time.time + 3;
            Place(hud.rectTransform, 0, 1, 1, 1, 0, -78);
            hudGroup = overlay.GetComponent<CanvasGroup>();
            hudGroup.blocksRaycasts = false;
            areaTitle = Label(hud.transform, "Chapter or guardian", 20, Brass, TextAnchor.MiddleLeft);
            status.rectTransform.SetParent(hud.transform, false);
            status.font = interfaceFont;
            status.fontSize = 18;
            status.color = Parchment;
            status.alignment = TextAnchor.MiddleLeft;
            status.raycastTarget = false;
            foreach (var text in new[] {areaTitle, status})
            {
                var outline = text.gameObject.AddComponent<Shadow>();
                outline.effectColor = new Color32(13, 17, 21, 245);
                outline.effectDistance = new Vector2(1.5f, -2);
            }
            bronzeAmount = BuildCoinCounter(hud.transform, "Chapter bronze", shopCoin, 228, 34);
            silverAmount = BuildCoinCounter(hud.transform, "Chapter silver", silverCoinIcon, 158, 34);
            goldAmount = BuildCoinCounter(hud.transform, "Collected gold", goldCoinIcon, 88, 54);
            RefreshCoinCounters();
            BuildSpiritDial(hud.transform);
            BuildSkillSlot(overlay);
            BuildPouchHud(overlay);
            if (arena) BuildGuardianMeter(hud.transform);
            Place(areaTitle.rectTransform,0,.47f,.64f,1,24,0,6,3);
            Place(status.rectTransform,0,0,.68f,.51f,24,6,4,0);
            heart = Surface(hud.transform, "Equipped life vessel", Color.white);
            heart.sprite = vesselIcon;
            heart.preserveAspect = true;
            Place(heart.rectTransform, 0, 0, 0, 0, 20, -37, -52, 5);

            var scrim = Surface(canvas.transform, "Menu overlay", new Color(0, .04f, .06f, .38f));
            menuOverlay = scrim;
            Place(scrim.rectTransform, 0, 0, 1, 1);
            scrim.raycastTarget = true;
            dialogRoot = scrim.gameObject;
            dialogCard = Surface(scrim.transform, "Dialog", Ink).rectTransform;
            dialogTitle = Label(dialogCard, "Heading", 24, Parchment, TextAnchor.MiddleLeft);
            Place(dialogTitle.rectTransform, 0, 1, 1, 1, 30, -60, 30, 14);
            dialogBody = Label(dialogCard, "Body", 21, Parchment, TextAnchor.MiddleLeft);

            commandRow = new GameObject("Actions", typeof(RectTransform)).GetComponent<RectTransform>();
            commandRow.SetParent(dialogCard, false);
            Place(commandRow, 0, 0, 1, 0, 30, 18, 30, -62);
            var layout = commandRow.gameObject.AddComponent<HorizontalLayoutGroup>();
            layout.spacing = 10;
            layout.childControlWidth = layout.childControlHeight = true;
            layout.childForceExpandWidth = layout.childForceExpandHeight = true;
            for (int i = 0; i < commands.Length; i++)
            {
                int slot = i;
                commands[i] = MenuButton(commandRow, "Action", 17, out commandLabels[i]);
                commands[i].onClick.AddListener(() => HandleMenuAction(commandKeys[slot]));
            }
            BuildPauseWindows(scrim.transform);
            dialogRoot.SetActive(false);
        }

        private void BuildPauseWindows(Transform parent)
        {
            var layout = new RuinsMenuLayout(interfaceFont);
            pauseWindow = layout.Window(parent, 390, 369);
            pauseWindow.name = "Pause window";
            layout.Heading(pauseWindow, "일시정지", 390);
            pausedPlace = layout.PlaceName(pauseWindow, Places[chapter], 390);
            layout.Divider(pauseWindow, 30, 107, 330);
            string[] captions = { "계속", "체크포인트부터", "설정", "타이틀로" };
            for (int i = 0; i < captions.Length; i++)
            {
                var key = PauseKeys[i];
                pauseButtons[i] = layout.Action(pauseWindow, captions[i], captions[i], 20, 119 + i * 48, 350, out _);
                pauseButtons[i].onClick.AddListener(() => HandleMenuAction(key));
            }
            layout.Divider(pauseWindow, 30, 322, 330);
            layout.Footer(pauseWindow, "↑ / ↓   선택      Enter   확인", 30, 325, 330);
            preferences = new RuinsSettingsMenu(layout, parent, () => HandleMenuAction(KeyCode.Escape));
            preferences.Music.onValueChanged.AddListener(volume => TitleSession.MusicVolume = volume);
            preferences.Effects.onValueChanged.AddListener(volume =>
            {
                TitleSession.EffectsVolume = volume;
                ApplyEffectsVolume();
            });
            preferences.Shake.onClick.AddListener(PlayerPrefs.Save);
            preferences.Root.gameObject.SetActive(false);
            pauseWindow.gameObject.SetActive(false);
        }

        private void UpdateHud()
        {
            RefreshCoinCounters();
            heart.enabled = vessel && !Record.ending;
            if(heart.enabled)heart.rectTransform.localScale=Vector3.one*(1f+.065f*Mathf.Pow(Mathf.Max(0,Mathf.Sin(Time.unscaledTime*5)),3));
            int shown = !Record.ending && Record.HasSpirit(equippedSpirit) ? equippedSpirit : 0;
            bool ready = shown > 0 && SkillReady;
            int collectedMask = Record.ending ? 0 : Record.spiritMask;
            if (shown != lastElement || collectedMask != lastSpiritMask || ready != lastReady)
            {
                lastElement = shown;
                lastSpiritMask = collectedMask;
                lastReady = ready;
                PaintSpiritDial(shown,collectedMask,ready);
            }
            RefreshGuardianMeter();
            bool inBattle = arena && arena.Fighting;
            string area = Record.ending ? "돌아온 다리" : Places[chapter];
            if (areaTitle.text != area) areaTitle.text = area;
            areaTitle.enabled = !inBattle && Time.time < chapterTitleUntil;
            status.enabled = !inBattle && (Record.ending || Time.time < fieldHintUntil);
        }

        internal void ShowFieldHint(string text)
        {
            status.text = text;
            fieldHintUntil = Time.time + .65f;
        }

        private void ActionSlot(int index, string label, KeyCode key)
        {
            commands[index].gameObject.SetActive(true);
            commandKeys[index] = key;
            commandLabels[index].text = label;
        }

        private void RefreshDialog()
        {
            hudGroup.alpha = 0;
            if (endingPicture) endingPicture.gameObject.SetActive(false);
            if(departurePortrait)departurePortrait.gameObject.SetActive(false);
            if(departureDetails)departureDetails.gameObject.SetActive(false);
            dialogCard.GetComponent<Image>().enabled = true;
            dialogTitle.alignment = TextAnchor.MiddleLeft;
            dialogTitle.fontSize = 24;
            Place(dialogTitle.rectTransform, 0, 1, 1, 1, 30, -60, 30, 14);
            Place(commandRow, 0, 0, 1, 0, 30, 18, 30, -62);
            dialogRoot.SetActive(true);
            bool pause = panel == "pause";
            bool settings = panel == "settings";
            menuOverlay.color = pause || settings ? RuinsMenuLayout.Scrim : new Color(0, .04f, .06f, .38f);
            pauseWindow.gameObject.SetActive(pause);
            preferences.Root.gameObject.SetActive(settings);
            bool shop = panel == "shop";
            if (shopRoot) shopRoot.SetActive(shop);
            dialogCard.gameObject.SetActive(!shop && !pause && !settings);
            if (shop) { ShowStall(); return; }
            if (pause)
            {
                pausedPlace.text = Record.ending ? "돌아온 다리" : Places[chapter];
                FocusCommand(KeyCode.Escape);
                return;
            }
            if (settings)
            {
                preferences.Refresh();
                FocusCommand(KeyCode.Alpha1);
                return;
            }
            if (panel == "complete")
            {
                ShowHomewardPicture();
                return;
            }
            bool story = panel == "intro" || panel == "clue";
            float bottom = story ? .06f : .19f;
            Place(dialogCard, .09f, bottom, .91f, bottom, 0, 0, 0, -228);
            Place(dialogBody.rectTransform, 0, 0, 1, 1, 30, 65, 30, 58);
            dialogTitle.text = panel == "result" ? Places[chapter] + "  ·  구역 완료" : Places[chapter];
            dialogBody.text = message;
            foreach (var button in commands) button.gameObject.SetActive(false);
            if (panel == "result")
            {
                ShowDeparture();
                if(chapter>0) ActionSlot(0, "S   상점", KeyCode.S);
                ActionSlot(1, "Enter   " + Places[chapter + 1], KeyCode.Return);
                ActionSlot(2, "T   제목으로", KeyCode.T);
            }
            else if(panel=="skip")
            {
                dialogTitle.text="기억";ActionSlot(0,"취소",KeyCode.Escape);ActionSlot(1,"건너뛰기",KeyCode.Return);
            }
            else if(panel=="saveError" || panel=="loadError")
            {
                dialogTitle.text=panel=="saveError"?"저장 실패":"불러오기 실패";
                ActionSlot(0,"다시 시도",KeyCode.Return);
            }
            else ActionSlot(0, "Enter   계속", KeyCode.Return);
            bool textActions = panel == "result";
            for (int i = 0; i < commands.Length; i++)
            {
                var button = commands[i];
                var face = button.GetComponent<Image>();
                face.color = textActions ? Color.clear : Slate;
                commandLabels[i].color = textActions ? Color.white : Parchment;
                button.targetGraphic = textActions ? (Graphic)commandLabels[i] : face;
                var colors = button.colors;
                colors.normalColor = textActions ? Parchment : Color.white;
                button.colors = colors;
            }
            FocusCommand(panel=="skip" ? KeyCode.Escape : KeyCode.Return);
        }

    }
}
