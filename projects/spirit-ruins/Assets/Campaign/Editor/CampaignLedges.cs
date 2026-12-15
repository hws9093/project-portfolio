using System.Collections.Generic;
using UnityEngine;

namespace SpiritRuins.Campaign.Editor
{
    // Keep pass-through ledges apart from solid Tilemap columns and preserve their sub-tile heights.
    internal sealed class CampaignLedges
    {
        private readonly List<Rect> spans = new List<Rect>();

        public void Add(int from, int to, float top)
        {
            spans.Add(new Rect(from, top, to - from + 1, 0));
        }

        public float Highest(int column, float ground)
        {
            foreach (Rect span in spans)
                if (column >= span.xMin && column < span.xMax) ground = Mathf.Max(ground, span.y);
            return ground;
        }

        public float PickupSupport(int column,float ground)
        {
            if(ground< -4)return Highest(column,ground);
            // A pickup sits .8 above its support. A low ledge can intersect the sprite
            // or the grab line from the player's feet. Place it on that ledge instead.
            float top=ground;
            while(true)
            {
                float next=float.PositiveInfinity;
                foreach(var span in spans)
                    if(column>=span.xMin && column<span.xMax && span.y>top+.001f && span.y<=top+1.25f)
                        next=Mathf.Min(next,span.y);
                if(float.IsPositiveInfinity(next))return top;
                top=next;
            }
        }

        public void Install(Transform parent, Sprite lip)
        {
            foreach (Rect span in spans)
                Platform(parent, lip, (int)span.x, (int)span.width, span.y, "One-way ledge");
        }

        public static GameObject Platform(Transform parent, Sprite lip, int from, int width, float y, string label)
        {
            var go = new GameObject(label);
            go.transform.SetParent(parent, false);
            go.transform.position = new Vector2(from + width * .5f, y);
            go.layer = LayerMask.NameToLayer("Platform");
            var box = go.AddComponent<BoxCollider2D>();
            box.size = new Vector2(width, .20f);
            box.offset = Vector2.down * .1f;
            box.usedByEffector = true;
            go.AddComponent<PlatformEffector2D>().useOneWay = true;
            for (int i=0; i<width; i++)
            {
                var tile = new GameObject("Lip").AddComponent<SpriteRenderer>();
                tile.transform.SetParent(go.transform, false);
                tile.transform.localPosition = Vector3.right * (i + .5f - width * .5f);
                tile.sprite = lip;
                tile.sortingOrder = -3;
            }
            return go;
        }

        public static bool IsLightBridge(int chapter, int column)
        {
            return chapter == 6 && ((column >= 62 && column <= 67) || (column >= 90 && column <= 95)) ||
                   chapter == 7 && column >= 121 && column <= 127;
        }
    }
}
