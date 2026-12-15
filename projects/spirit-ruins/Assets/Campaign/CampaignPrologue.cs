using UnityEngine;
using UnityEngine.UI;

namespace SpiritRuins.Campaign
{
    public sealed class CampaignPrologue : MonoBehaviour
    {
        public CampaignStage stage;
        public Sprite stone, masonry, skeleton;

        // Coordinates below are pixels in the chapter's 352 × 192 bridge painting.
        private static readonly Vector2 BrokenLip = new Vector2(181, 135);
        private static readonly Vector2 FarLip = new Vector2(250, 116);
        private RectTransform picture, landscape, bridge, child, player, spiritStone, heart, shade;
        private readonly RectTransform[] rain = new RectTransform[26];
        private Image playerImage, childImage, shadeImage;
        private Sprite humanIdle, humanReach, humanBrace, skullAwaken;
        private Sprite childIdle, childSlip, childRun, childPass, childArrive;
        private Sprite keeperIdle, keeperClaim;
        private Sprite deckCourse;
        private int lastPage = -1;
        private float pageStarted;
        private bool hidGameplayActor;

        private static Image Piece(Transform parent, string name, Sprite sprite, Vector2 size, Color color)
        {
            var image = new GameObject(name, typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            image.rectTransform.SetParent(parent, false);
            image.rectTransform.sizeDelta = size;
            image.sprite = sprite;
            image.color = color;
            image.raycastTarget = false;
            return image;
        }

        private RectTransform Actor(string name, Sprite sprite, float size, Color tint)
        {
            var image = Piece(landscape, name, sprite, Vector2.one * size, tint);
            image.preserveAspect = true;
            // The family's sprite sheets end at the soles of their feet.
            image.rectTransform.pivot = new Vector2(.5f, 0);
            return image.rectTransform;
        }

        private void Start()
        {
            if (!stage.ShowingBridgeIntro) { enabled = false; return; }
            stage.ShowBridgeGameplayActor(false);
            hidGameplayActor = true;
            var cover = Piece(stage.StoryBackdrop.parent, "The broken crossing", null, Vector2.zero,
                              new Color32(20, 29, 54, 255));
            picture = cover.rectTransform;
            picture.SetAsFirstSibling();
            picture.anchorMin = Vector2.zero;
            picture.anchorMax = Vector2.one;
            picture.offsetMin = picture.offsetMax = Vector2.zero;
            var background = stage.distantRuins.sprite;
            landscape = Piece(picture, "Storm over the broken bridge", background, background.rect.size, Color.white).rectTransform;

            // Four adjoining courses rise into the real break between the painted bridge's two piers.
            bridge = new GameObject("Rising bridge stone", typeof(RectTransform)).GetComponent<RectTransform>();
            bridge.SetParent(landscape, false);
            Vector2 span = FarLip - BrokenLip;
            bridge.localRotation = Quaternion.Euler(0, 0, Mathf.Atan2(-span.y, span.x) * Mathf.Rad2Deg);
            Rect courseRect = masonry.rect;
            courseRect.yMin = courseRect.yMax - 5;
            deckCourse = Sprite.Create(masonry.texture, courseRect, new Vector2(.5f,.5f), masonry.pixelsPerUnit);
            float courseWidth = span.magnitude / 4;
            for (int i = 0; i < 4; i++)
            {
                var slab = Piece(bridge, "Deck course", deckCourse, new Vector2(courseWidth + .25f, 4.5f),
                                 new Color32(139, 148, 177, 255)).rectTransform;
                slab.anchoredPosition = new Vector2((i - 1.5f) * courseWidth, -2.25f);
            }
            Sprite Cast(string name) => Resources.Load<Sprite>("Cast/" + name);
            humanIdle = Cast("Human"); humanReach = Cast("HumanReach"); humanBrace = Cast("HumanBrace");
            skullAwaken = Cast("SkullAwaken");
            childIdle = Cast("Sibling"); childSlip = Cast("SiblingSlip"); childRun = Cast("SiblingRun");
            childPass = Cast("SiblingPass"); childArrive = Cast("SiblingArrive");
            keeperIdle = Cast("Keeper"); keeperClaim = Cast("KeeperClaim");
            // All twelve drawings share a 64-pixel canvas and the same foot baseline.
            const float actorSize = 45;
            player = Actor("Keeper", humanIdle, actorSize, Color.white);
            playerImage = player.GetComponent<Image>();
            child = Actor("Sibling", childIdle, actorSize, Color.white);
            childImage = child.GetComponent<Image>();
            shade = Actor("Gatekeeper shade", keeperIdle, actorSize, Color.white);
            shadeImage = shade.GetComponent<Image>();
            spiritStone = Piece(landscape, "Spirit stone", stone, Vector2.one * 9, Color.white).rectTransform;
            heart = Piece(landscape, "Stolen heart", Resources.Load<Sprite>("StoryHeart"), Vector2.one * 8, Color.white).rectTransform;
            for (int i = 0; i < rain.Length; i++)
            {
                rain[i] = Piece(landscape, "Rain", null, new Vector2(.5f, 3.5f), new Color(.64f,.77f,.90f,.44f)).rectTransform;
                rain[i].localRotation = Quaternion.Euler(0, 0, -16);
            }
            DrawPage();
        }

        private void Update()
        {
            if (!stage.ShowingBridgeIntro)
            {
                if (picture) { picture.gameObject.SetActive(false); Destroy(picture.gameObject); }
                enabled = false;
                return;
            }
            if (picture) DrawPage();
        }

        private void OnDisable()
        {
            if (hidGameplayActor && stage) stage.ShowBridgeGameplayActor(true);
            hidGameplayActor = false;
        }

        private void OnDestroy()
        {
            if (deckCourse) Destroy(deckCourse);
        }

        private void FitLandscape()
        {
            Vector2 view = picture.rect.size;
            Vector2 art = landscape.sizeDelta;
            if (view.x <= 0 || view.y <= 0) return;
            float cover = Mathf.Max(view.x / art.x, view.y / art.y);
            // Keep both sides of the crossing in frame even in a narrow Game view.
            float sx = Mathf.Min(cover, view.x / 202f);
            float sy = Mathf.Max(sx, view.y / art.y);
            float extraWidth = Mathf.Max(0, (art.x * sx - view.x) * .5f);
            float extraHeight = Mathf.Max(0, (art.y * sy - view.y) * .5f);
            float lift = Mathf.Max(0, (BrokenLip.y - art.y * .5f) * sy - view.y * .17f);
            landscape.localScale = new Vector3(sx, sy, 1);
            landscape.anchoredPosition = new Vector2(-Mathf.Min(42 * sx, extraWidth), Mathf.Min(lift, extraHeight));
            Vector3 actorScale = new Vector3(1, sx / sy, 1);
            player.localScale = child.localScale = shade.localScale = actorScale;
        }

        private void Put(RectTransform piece, float x, float y)
        {
            Vector2 art = landscape.sizeDelta;
            piece.anchoredPosition = new Vector2(x - art.x * .5f, art.y * .5f - y);
        }

        private static float DeckHeight(float x)
        {
            if (x < BrokenLip.x) return Mathf.Lerp(126, BrokenLip.y, Mathf.InverseLerp(169, BrokenLip.x, x));
            if (x < FarLip.x) return Mathf.Lerp(BrokenLip.y, FarLip.y, Mathf.InverseLerp(BrokenLip.x, FarLip.x, x));
            return Mathf.Lerp(FarLip.y, 111, Mathf.InverseLerp(FarLip.x, 266, x));
        }

        private void DrawPage()
        {
            FitLandscape();
            int page = stage.ConversationPage;
            float time = Time.unscaledTime;
            if (page != lastPage) { lastPage = page; pageStarted = time; }
            float elapsed = time - pageStarted;
            float rise = page == 1 ? Mathf.SmoothStep(0, 1, elapsed / .48f) : page > 1 ? 1 : 0;
            float cross = page == 1 ? Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.38f, 1.65f, elapsed)) : page > 1 ? 1 : 0;
            float curse = page > 1 ? Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.12f, 1.05f, elapsed)) : 0;
            bridge.gameObject.SetActive(page > 0 && rise > .05f);
            Vector2 midpoint = (BrokenLip + FarLip) * .5f;
            Put(bridge, midpoint.x, midpoint.y + 25 * (1 - rise));
            float stumble = page == 0 ? Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.08f, .37f, elapsed)) : 1;
            playerImage.sprite = page > 1 ? skullAwaken : page == 1 ? humanBrace : stumble > .12f ? humanReach : humanIdle;
            float lean = page == 0 ? stumble : 0;
            player.localRotation = Quaternion.Euler(0, 0, -31 * lean);
            Put(player, Mathf.Lerp(147, 142, lean), Mathf.Lerp(113, 111, lean));
            float childX = Mathf.Lerp(Mathf.Lerp(175, 181, stumble), 258, cross);
            float footY = DeckHeight(childX);
            if (cross >= 1) childImage.sprite = childArrive;
            else if (cross > 0)
            {
                // Alternate the contact and passing drawings on each stride, including when timeScale is zero.
                float stride = cross * 4;
                childImage.sprite = Mathf.Repeat(stride, 1) < .5f ? childRun : childPass;
                footY -= 2.5f * Mathf.Abs(Mathf.Sin(stride * Mathf.PI));
            }
            else childImage.sprite = stumble > .12f ? childSlip : childIdle;
            child.localRotation = Quaternion.Euler(0, 0, -11 * stumble * (1 - Mathf.Clamp01(cross * 10)));
            Put(child, childX, footY);
            // The shard rises to the open palms on the brace drawing, clear of the face.
            spiritStone.gameObject.SetActive(page < 2);
            Put(spiritStone, Mathf.Lerp(158, 159, rise), Mathf.Lerp(121, 84, rise) + .6f * Mathf.Sin(time * 3));
            Put(shade, 293, 111);
            shadeImage.sprite = curse > .015f ? keeperClaim : keeperIdle;
            shade.gameObject.SetActive(page > 1);
            heart.gameObject.SetActive(page > 1);
            Put(heart, Mathf.Lerp(147, 275, curse), Mathf.Lerp(94, 87, curse) - 19 * Mathf.Sin(curse * Mathf.PI));
            for (int i = 0; i < rain.Length; i++)
                Put(rain[i], Mathf.Repeat(i * 61 - time * 11, 352), Mathf.Repeat(i * 37 + time * 42, 192));
        }
    }
}
