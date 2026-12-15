using UnityEditor;
using UnityEngine;
using UnityEngine.Tilemaps;
using System.Collections.Generic;

namespace SpiritRuins.Campaign.Editor
{
    internal static class CampaignArchitecture
    {
        private const string Folder = "Assets/Campaign/Art/Architecture/";

        private static Tile DecorativeTile(string name)
        {
            string path = Folder + name;
            var tile = AssetDatabase.LoadAssetAtPath<Tile>(path + ".asset");
            if (tile) return tile;
            tile = ScriptableObject.CreateInstance<Tile>();
            tile.sprite = CampaignContent.ImportSprite(path + ".png");
            tile.colliderType = Tile.ColliderType.None;
            AssetDatabase.CreateAsset(tile, path + ".asset");
            return tile;
        }

        // A one-way refuge uses the upper seven pixel rows of its chapter's masonry.
        // Its top pivot is also the walking surface, so feet meet the bright lip.
        internal static Sprite RefugeLip(int chapter, Sprite cap)
        {
            string path = Folder + chapter + "-Refuge.asset";
            var saved = AssetDatabase.LoadAssetAtPath<Sprite>(path);
            if (saved) return saved;
            Rect rect = cap.rect;
            rect.yMin = rect.yMax - 7;
            var sprite = Sprite.Create(cap.texture, rect, new Vector2(.5f, 1), cap.pixelsPerUnit, 0, SpriteMeshType.FullRect);
            sprite.name = chapter + "-Refuge";
            AssetDatabase.CreateAsset(sprite, path);
            return sprite;
        }

        internal static Sprite Build(CampaignStage stage, float[] heights, List<Tilemap> terrain)
        {
            string prefix = stage.chapter + "-";
            var cap = DecorativeTile(prefix + "Cap");
            var wall = DecorativeTile(prefix + "Wall");
            var originalCap = AssetDatabase.LoadAssetAtPath<Tile>("Assets/TileMap/Top.asset");
            foreach (var collision in terrain)
            {
                var art = new GameObject("Chapter masonry", typeof(Tilemap), typeof(TilemapRenderer)).GetComponent<Tilemap>();
                art.transform.SetParent(collision.transform.parent, false);
                art.transform.localPosition = collision.transform.localPosition;
                collision.CompressBounds();
                var bounds = collision.cellBounds;
                var cells = collision.GetTilesBlock(bounds);
                for (int i=0; i<cells.Length; i++)
                    if (cells[i]) cells[i] = cells[i]==originalCap ? cap : wall;
                art.SetTilesBlock(bounds,cells);
                collision.GetComponent<TilemapRenderer>().enabled=false;
                if(stage.chapter==7 && !stage.chapterMasonry)stage.chapterMasonry=art;
            }
            if(stage.chapter==7)
            {
                stage.altarCap=cap;
                stage.altarWall=wall;
                stage.bridgeCap=DecorativeTile("0-Cap");
                stage.bridgeWall=DecorativeTile("0-Wall");
            }

            var landmark = CampaignContent.ImportSprite(Folder + prefix + "Landmark.png");
            // Landmarks mark the approach to the shrine and the defended reward.
            int[] approaches = stage.chapter == 0 ? new[] { 24 } :
                stage.chapter == 7 ? new[] { 11, 149 } :
                new[] { CampaignStage.RescueColumns[stage.chapter]-7,
                        CampaignEncounterLayout.GuardedGold[stage.chapter]-4 };
            foreach (int x in approaches)
            {
                if (heights[x]<-4) continue;
                Prop(stage,landmark,x,heights[x],"Ruins", -6);
            }

            var checkpointStone = CampaignContent.ImportSprite(Folder + "CheckpointStone.png");
            foreach (int checkpoint in stage.checkpoints)
            {
                var mark=Prop(stage,checkpointStone,checkpoint,heights[checkpoint],"Checkpoint stone", -1);
                // Put the standard on the save line when the adjacent tile supports its base.
                // The center of the tile remains clear for coins on the same route.
                if (checkpoint > 0 && Mathf.Approximately(heights[checkpoint-1], heights[checkpoint]))
                    mark.transform.localPosition += Vector3.left * .5f;
                var beacon=mark.gameObject.AddComponent<CampaignBeacon>();
                beacon.stage=stage;
                beacon.checkpoint=checkpoint;
                beacon.lamp=mark;
            }
            return cap.sprite;
        }

        private static SpriteRenderer Prop(CampaignStage stage,Sprite sprite,int x,float y,string label,int layer)
        {
            var mark=new GameObject(label+" "+x).AddComponent<SpriteRenderer>();
            mark.sprite=sprite;
            mark.sortingOrder=layer;
            mark.transform.SetParent(stage.transform,false);
            mark.transform.localPosition=new Vector3(x+.5f, y+sprite.bounds.extents.y,0);
            return mark;
        }
    }
}
