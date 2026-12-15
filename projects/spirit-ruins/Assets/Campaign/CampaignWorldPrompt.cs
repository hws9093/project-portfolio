using UnityEngine;
using UnityEngine.UI;

namespace SpiritRuins.Campaign
{
    public partial class CampaignStage
    {
        private RectTransform worldPrompt, keycap, pointer;
        private Text promptKey, promptVerb;
        private int promptFrame = -1;
        private Vector3 promptPoint;
        private bool promptReady;
        private bool promptShowKey;
        private bool promptLayoutDirty;
        private CampaignAction promptAction;
        private KeyCode displayedPromptKey;

        // The same proximity check that accepts input also decides when to show the key.
        internal void OfferWorldPrompt(Vector3 point, string verb, bool ready = true,
                                       CampaignAction action = CampaignAction.Interact, bool showKey = true)
        {
            if (!hudGroup || panel != "" || CampaignSceneTransition.Busy) return;
            if (promptFrame == Time.frameCount && promptReady && !ready) return;
            if (!worldPrompt) BuildWorldPrompt();
            promptFrame = Time.frameCount;
            promptPoint = point;
            promptReady = ready;
            promptAction = action;
            if (promptShowKey != showKey)
            {
                promptShowKey = showKey;
                promptLayoutDirty = true;
            }
            if (promptVerb.text != verb)
            {
                promptVerb.text = verb;
                promptLayoutDirty = true;
            }
        }

        private void BuildWorldPrompt()
        {
            worldPrompt = new GameObject("Nearby action", typeof(RectTransform)).GetComponent<RectTransform>();
            worldPrompt.SetParent(hudGroup.transform, false);
            worldPrompt.pivot = new Vector2(.5f, 0);
            keycap = Surface(worldPrompt, "Key shadow", Ink).rectTransform;
            var face = Surface(keycap, "Key face", Parchment);
            Place(face.rectTransform, 0, 0, 1, 1, 2, 4, 2, 2);
            promptKey = Label(face.transform, "Bound key", 17, Ink, TextAnchor.MiddleCenter);
            promptKey.fontStyle = FontStyle.Bold;
            Place(promptKey.rectTransform, 0, 0, 1, 1);
            promptVerb = Label(worldPrompt, "Action", 19, Parchment, TextAnchor.MiddleLeft);
            promptVerb.fontStyle = FontStyle.Bold;
            var stroke = promptVerb.gameObject.AddComponent<Outline>();
            stroke.effectColor = new Color32(24, 22, 30, 255);
            stroke.effectDistance = new Vector2(1.5f, -1.5f);
            pointer = Surface(worldPrompt, "Marker", Ink).rectTransform;
            Place(pointer, .5f, 0, .5f, 0, -5, 0, -5, -10);
            pointer.localRotation = Quaternion.Euler(0, 0, 45);
            var center = Surface(pointer, "Glint", Parchment);
            Place(center.rectTransform, 0, 0, 1, 1, 2, 2, 2, 2);
            worldPrompt.gameObject.SetActive(false);
        }

        private void RefreshWorldPrompt()
        {
            if (!worldPrompt) return;
            Vector3 view = follow.WorldToViewportPoint(promptPoint);
            bool visible = promptFrame == Time.frameCount && panel == "" && !CampaignSceneTransition.Busy &&
                           view.z > 0 && view.x > 0 && view.x < 1 && view.y > 0 && view.y < 1;
            if (worldPrompt.gameObject.activeSelf != visible) worldPrompt.gameObject.SetActive(visible);
            if (!visible) return;
            var root = (RectTransform)hudGroup.transform;
            var canvasRect = (RectTransform)status.canvas.transform;
            Rect bounds = canvasRect.rect;
            Vector2 point = Rect.NormalizedToPoint(bounds, view);
            int slot = CampaignBindings.Get(promptAction) == KeyCode.None ? 1 : 0;
            var key = CampaignBindings.Get(promptAction, slot);
            if (displayedPromptKey != key || promptKey.text.Length == 0)
            {
                displayedPromptKey = key;
                promptKey.text = CampaignBindings.Label(promptAction, slot);
                promptLayoutDirty = true;
            }
            if (promptLayoutDirty)
            {
                float capWidth = Mathf.Max(28, Mathf.Ceil(promptKey.preferredWidth) + 13);
                float verbLeft = promptShowKey ? capWidth + 7 : 0;
                worldPrompt.sizeDelta = new Vector2(verbLeft + Mathf.Ceil(promptVerb.preferredWidth), 43);
                Place(keycap, 0, 0, 0, 1, 0, 13, -capWidth, 0);
                Place(promptVerb.rectTransform, 0, 0, 1, 1, verbLeft, 13);
                promptLayoutDirty = false;
            }
            bool keyVisible = promptReady && promptShowKey;
            if (keycap.gameObject.activeSelf != keyVisible) keycap.gameObject.SetActive(keyVisible);
            promptVerb.enabled = promptReady;
            float halfWidth = promptReady ? worldPrompt.sizeDelta.x * .5f : 6;
            point.x = Mathf.Clamp(point.x, bounds.xMin + halfWidth + 4, bounds.xMax - halfWidth - 4);
            point.y = Mathf.Min(point.y, bounds.yMax - (promptReady ? 45 : 14));
            worldPrompt.localPosition = root.InverseTransformPoint(canvasRect.TransformPoint(point));
        }
    }
}
