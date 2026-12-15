using UnityEngine;
using UnityEngine.UI;

namespace SpiritRuins.Campaign
{
    public partial class CampaignStage
    {
        private Image endingPicture;
        private Button endingExit;
        private Image departurePortrait;
        private RectTransform departureDetails;
        private Text departureSkill, departureLoot;

        private Image departureDial, arrivingMark;
        private readonly Image[] departureSeats = new Image[6];
        private Text departureSpeaker;
        private float arrivalTime;
        private int arrivalElement;

        private void BuildDeparture()
        {
            departureDetails = new GameObject("At the threshold", typeof(RectTransform)).GetComponent<RectTransform>();
            departureDetails.SetParent(dialogCard, false);
            Place(departureDetails, 0, 0, 1, 1);
            departureDetails.SetAsFirstSibling();

            departureDial = Surface(departureDetails, "Keeper's spirit dial", Color.white);
            departureDial.sprite = spiritDial.GetComponent<Image>().sprite;
            Place(departureDial.rectTransform, .5f, .62f, .5f, .62f, -108, -108, -108, -108);
            for (int i = 0; i < departureSeats.Length; i++)
            {
                var seat = Surface(departureDial.transform, Names[i + 1], SpiritInk[i]);
                seat.sprite = spiritSeats[i].sprite;
                seat.preserveAspect = true;
                Vector2 at = SpiritSeats[i] * 3;
                Place(seat.rectTransform, .5f, .5f, .5f, .5f, at.x-19, at.y-19, -at.x-19, -at.y-19);
                departureSeats[i] = seat;
            }
            arrivingMark = Surface(departureDial.transform, "Arriving sigil", Color.white);
            arrivingMark.preserveAspect = true;
            Place(arrivingMark.rectTransform, .5f, .5f, .5f, .5f, -19,-19,-19,-19);
            departureSkill = Label(departureDetails, "Spirit technique", 19, Parchment, TextAnchor.MiddleCenter);
            Place(departureSkill.rectTransform, .03f,.62f,.97f,.62f, 0,-192,0,151);
            departureSkill.gameObject.AddComponent<Shadow>().effectDistance = new Vector2(2,-2);
            departureLoot = Label(departureDetails, "Gold collected", 16, Parchment, TextAnchor.UpperRight);
            Place(departureLoot.rectTransform, .4f,.88f,1,1, 0,0,28,20);

            var band = Surface(departureDetails, "Dialogue ink", new Color32(16, 20, 29, 247));
            Place(band.rectTransform, 0,0,1,0, 0,0,0,-152);
            departurePortrait = Surface(band.transform, "Companion at the exit", Color.white);
            departurePortrait.preserveAspect = true;
            Place(departurePortrait.rectTransform, .055f,0,.055f,0, 0,19,-134,-153);
            departureSpeaker = Label(band.transform, "Speaker", 19, Sage, TextAnchor.MiddleLeft);
            Place(departureSpeaker.rectTransform,.055f,1,.92f,1,156,-46,0,12);
        }

        private void ShowDeparture()
        {
            if (!departureDetails) BuildDeparture();
            departureDetails.gameObject.SetActive(true);
            departurePortrait.gameObject.SetActive(true);
            Place(dialogCard,0,0,1,1);
            dialogCard.GetComponent<Image>().enabled = false;
            menuOverlay.color = new Color32(10,13,22,166);

            bool joined = chapter < 6;
            arrivalElement = joined ? CampaignEnemy.WeaknessOf(chapter+1) : 0;
            Voice speaker = joined ? (Voice)(arrivalElement-1) : Voice.Skull;
            departurePortrait.sprite = PortraitOf(speaker);
            departureSpeaker.text = SpeakerNames[(int)speaker];
            departureSpeaker.color = joined ? SpiritInk[arrivalElement-1] : Parchment;
            Place(dialogTitle.rectTransform,.04f,.62f,.96f,.62f,0,-156,0,108);
            dialogTitle.alignment = TextAnchor.MiddleCenter;
            dialogTitle.fontSize = 30;
            dialogTitle.text = joined ? Names[arrivalElement]+" 정령이 함께한다" : "중앙 제단이 열렸다";
            Place(dialogBody.rectTransform,.055f,0,.97f,0,156,58,0,-112);
            dialogBody.text = DepartureLines[chapter];
            Place(commandRow,.055f,0,.97f,0,148,4,0,-50);
            departureSkill.text = joined ? string.Format(SkillHelp[arrivalElement],
                CampaignBindings.Label(CampaignAction.Skill), CampaignBindings.Label(CampaignAction.AimUp),
                CampaignBindings.Label(CampaignAction.AimDown)) : "";
            int localGold = Record.collected.FindAll(k => k.StartsWith(chapter + ".2.")).Count;
            int totalGold = Record.collected.FindAll(k => k.Contains(".2.")).Count;
            departureLoot.text = $"금화 {localGold}/3    누적 {totalGold}/18    동전 {Record.wallet}";
            departureLoot.enabled = chapter > 0;
            for (int i = 0; i < departureSeats.Length; i++)
                departureSeats[i].enabled = Record.HasSpirit(i + 1) && i + 1 != arrivalElement;
            if (joined)
            {
                arrivingMark.sprite = departureSeats[arrivalElement-1].sprite;
                arrivingMark.color = SpiritInk[arrivalElement-1];
            }
            arrivalTime = Time.unscaledTime;
            AnimateDeparture();
        }

        private void AnimateDeparture()
        {
            arrivingMark.enabled = arrivalElement > 0;
            if (arrivalElement == 0) return;
            float t = Mathf.SmoothStep(0, 1, (Time.unscaledTime-arrivalTime-.25f)/.65f);
            var socket = SpiritSeats[arrivalElement-1]*3;
            var position = Vector2.Lerp(Vector2.zero, socket, t) + Vector2.up*(18*t*(1-t)*4);
            arrivingMark.rectTransform.anchoredPosition = new Vector2(Mathf.Round(position.x), Mathf.Round(position.y));
            arrivingMark.rectTransform.localScale = Vector3.one * Mathf.Lerp(1.65f,1f,t);
        }
        private static readonly string[] DepartureLines = {
            "앞에 돌껍질 보이지? 뛰어올라. 내가 밀어 줄게.", "물소리 들리지? 내 뒤로 와. 여기 돌은 단단해.",
            "계단에 재가 쌓였어. 발 조심해. 불은 내가 끌게.",
            "다리가 저만큼이나 흔들리네. 바람이 이쪽으로 불면 날 불러.",
            "저 도르래 밑이야. 안 보이지? 조금만 비춰 줄게.",
            "눈부시지? 내 뒤로 와. 여기선 그림자가 길을 더 잘 찾아.",
            "돌문 너머에서 심장 소리가 난다. 내 가슴은 비어 있는데."
        };

        private static AssetBundle homewardPack;
        private static bool checkedHomewardPack;

        // Incremental Windows builds can ship the illustrations alongside the original scene data.
        private static Sprite HomewardArt(string key)
        {
            if (!checkedHomewardPack)
            {
                checkedHomewardPack = true;
                string path = System.IO.Path.Combine(Application.streamingAssetsPath, "homeward.art");
                if (System.IO.File.Exists(path)) homewardPack = AssetBundle.LoadFromFile(path);
            }
            return homewardPack
                ? homewardPack.LoadAsset<Sprite>("Assets/Campaign/Resources/" + key + ".png")
                : Resources.Load<Sprite>(key);
        }

        private static Sprite PortraitOf(Voice speaker)
        {
            return speaker == Voice.Dark ? HomewardArt("Dialogue/Dark") : Resources.Load<Sprite>("Dialogue/" + speaker);
        }

        private void ShowHomewardPicture()
        {
            dialogCard.gameObject.SetActive(false);
            menuOverlay.color = new Color32(21, 22, 31, 255);
            if (!endingPicture)
            {
                endingPicture = Surface(dialogRoot.transform, "Homeward bridge at sunrise", Color.white);
                endingPicture.sprite = HomewardArt("HomewardBridge");
                var fit = endingPicture.gameObject.AddComponent<AspectRatioFitter>();
                fit.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
                fit.aspectRatio = 16f / 9f;
                PlaceTraveler("Cast/HumanOffer", .593f, .185f, true);
                PlaceTraveler("Cast/SiblingPass", .656f, .132f, false);

                var end = Label(endingPicture.transform, "End title", 38,
                    new Color32(68, 51, 58, 255), TextAnchor.MiddleCenter);
                end.text = "끝";
                Place(end.rectTransform, .19f, .64f, .34f, .84f);

                endingExit = MenuButton(endingPicture.transform, "Return to title", 16, out var caption);
                endingExit.GetComponent<Image>().color = Color.clear;
                endingExit.targetGraphic = caption;
                caption.text = "제목으로  ↵";
                caption.gameObject.AddComponent<Shadow>().effectDistance = new Vector2(1,-2);
                Place(endingExit.GetComponent<RectTransform>(),1,0,1,0,-150,9,12,-55);
                endingExit.onClick.AddListener(() => HandleMenuAction(KeyCode.Return));
            }
            endingPicture.gameObject.SetActive(true);
            endingExit.Select();
        }

        private void PlaceTraveler(string resource, float x, float height, bool mirror)
        {
            var art = Surface(endingPicture.transform, resource, Color.white);
            art.sprite = Resources.Load<Sprite>(resource);
            float width = height * art.sprite.rect.width / art.sprite.rect.height * 9f / 16f;
            const float deck = .328f;
            Place(art.rectTransform,x-width/2,deck,x+width/2,deck+height);
            if (mirror) art.rectTransform.localScale = new Vector3(-1,1,1);
        }
    }
}
