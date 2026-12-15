using UnityEngine;

namespace SpiritRuins.Campaign.Editor
{
    internal static class CampaignPassageLayout
    {
        private const string Folder="Assets/Campaign/Art/Architecture/";
        internal static Sprite Leaf(int chapter) => CampaignContent.ImportSprite(Folder+chapter+"-Leaf.png");

        internal static SpriteRenderer Piece(Transform parent,string name,Sprite sprite,Vector2 position,int depth)
        {
            var item=new GameObject(name).AddComponent<SpriteRenderer>();
            item.transform.SetParent(parent,false);
            item.transform.position=position;
            item.sprite=sprite;
            item.sortingOrder=depth;
            return item;
        }

        internal static void Housing(Transform parent,int chapter,Vector2 foot,float opening)
        {
            var sprite=CampaignContent.ImportSprite(Folder+chapter+"-Threshold.png");
            // The mechanism's axle is 84 rows above its footing in the master drawing.
            float scale=opening/(84f/16);
            var housing=Piece(parent,"Footings and overhead drive",sprite,
                foot+Vector2.up*(sprite.bounds.extents.y*scale),-3);
            housing.transform.localScale=Vector3.one*scale;
        }
    }
}
