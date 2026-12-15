using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Tilemaps;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using System.IO;
using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace SpiritRuins.Campaign.Editor
{
    public static class CampaignSceneBuilder
    {
        public static void Build()
        {
            Directory.CreateDirectory("Assets/Scenes/Campaign");
            var levels = File.ReadAllText("Docs/Production/02-Levels.md");
            var entries = new List<EditorBuildSettingsScene> {new EditorBuildSettingsScene("Assets/Scenes/TitleScreen.unity",true)};
            var types = new[]{"Earth","Water","Fire","Wind","Dark","Light"};
            var top=AssetDatabase.LoadAssetAtPath<TileBase>("Assets/TileMap/Top.asset");
            var dirt=AssetDatabase.LoadAssetAtPath<TileBase>("Assets/TileMap/Middle.asset");
            for(int i=0;i<8;i++)
            {
                var scene=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
                var stage=new GameObject("Chapter").AddComponent<CampaignStage>();
                stage.chapter=i;
                stage.earthPlatform=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/ElementalArt/Prefabs/Props/EarthSocket.prefab");
                stage.length=new[]{36,140,150,160,170,160,170,200}[i];
                stage.unlockX=new[]{0,57,51,53,53,51,53,0}[i];
                stage.checkpoints=CampaignRecord.Checkpoints[i];
                stage.forms=new GameObject[7]; stage.spirits=new GameObject[6];
                stage.forms[0]=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/ElementalArt/Prefabs/Player/Skull.prefab");
                for(int j=0;j<6;j++)
                {
                    stage.forms[j+1]=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/ElementalArt/Prefabs/Player/Forms/"+types[j]+"Form.prefab");
                    stage.spirits[j]=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/ElementalArt/Prefabs/Spirits/"+types[j]+".prefab");
                }
                var heights=new float[stage.length];
                var block=Regex.Match(levels,@"(?ms)^## C"+i.ToString("00")+@" [^\n]+\n(.*?)(?=^## |\z)").Groups[1].Value;
                var ledges=new CampaignLedges();
                var spikeColumns=new List<int>();
                float h=0;
                foreach(Match row in Regex.Matches(block,@"(?m)^\| (\d+)–(\d+) \| ([^|]+)\| ([^|]*)\|"))
                {
                    int start=int.Parse(row.Groups[1].Value),end=int.Parse(row.Groups[2].Value);
                    var layout=row.Groups[3].Value.Replace("`",string.Empty);
                    var baseline=Regex.Match(layout,@"기본 y=([−-]?\d+(?:\.\d+)?)");
                    if(baseline.Success) h=float.Parse(baseline.Groups[1].Value.Replace('−','-'),System.Globalization.CultureInfo.InvariantCulture);
                    for(int x=start;x<=end;x++) heights[x]=h;
                    foreach(Match feature in Regex.Matches(layout,@"(?<gap>틈 )?(?<ledge>\+)?(?<a>\d+)–(?<b>\d+)(?:@(?<y>[−-]?\d+(?:\.\d+)?))?"))
                    {
                        int a=int.Parse(feature.Groups["a"].Value),b=int.Parse(feature.Groups["b"].Value);
                        if(a<start || b>end) continue;
                        if(feature.Groups["gap"].Success) { for(int x=a;x<=b;x++) heights[x]=-8; continue; }
                        if(!feature.Groups["y"].Success) continue;
                        var y=float.Parse(feature.Groups["y"].Value.Replace('−','-'),System.Globalization.CultureInfo.InvariantCulture);
                        if(feature.Groups["ledge"].Success)ledges.Add(a,b,y);
                        else if(!CampaignLedges.IsLightBridge(i,a))
                            for(int x=a;x<=b;x++)heights[x]=y;
                    }
                    foreach(Match spike in Regex.Matches(layout,@"가시 x=(\d+)(?:–(\d+))?"))
                    {
                        int first=int.Parse(spike.Groups[1].Value);
                        int last=spike.Groups[2].Success?int.Parse(spike.Groups[2].Value):first;
                        if(first<start || last>end || last<first)throw new InvalidDataException("Invalid spike span: "+spike.Value);
                        for(int x=first;x<=last;x++)spikeColumns.Add(x);
                    }
                    foreach(Match feature in Regex.Matches(row.Groups[4].Value,@"\+(\d+)–(\d+)@([−-]?\d+(?:\.\d+)?)"))
                        ledges.Add(int.Parse(feature.Groups[1].Value),int.Parse(feature.Groups[2].Value),
                            float.Parse(feature.Groups[3].Value.Replace('−','-'),System.Globalization.CultureInfo.InvariantCulture));
                    if(heights[end]>-8) h=heights[end];
                }
                var terrain=BuildGround(i,heights,top,dirt);
                int[][] encounters={new[]{20,0,29,0},new[]{12,0,30,1,42,1,88,1,103,1,109,2,115,1,116,1},
                    new[]{12,1,29,1,38,2,109,1,114,2},new[]{27,1,39,2,96,1,118,2,127,1},
                    new[]{20,1,31,3,37,1,106,1,115,3,132,3,136,2},new[]{12,1,25,3,29,1,39,2,104,1,118,3,127,2},
                    new[]{13,1,29,1,40,2,132,1},new[]{37,1,44,2,88,3,93,2,137,3,144,1}};
                for(int j=0;j<encounters[i].Length;j+=2)
                {
                    int x=encounters[i][j],kind=encounters[i][j+1];
                    if(heights[x]<-4)throw new InvalidDataException($"C{i:00} enemy at {x} needs a supported patrol.");
                    int element=i==7?(x==37?2:x==44?1:x==88?4:x==93?3:x==137?5:6):i;
                    string model=kind==0?"Normal":kind==1?types[element-1]:kind==2?"Dragons/"+types[element-1]+"Dragon":"Flyers/"+(element==5?"CaveBat":"WindBird");
                    var prefab=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/ElementalArt/Prefabs/Monsters/"+model+".prefab");
                    var obj=(GameObject)PrefabUtility.InstantiatePrefab(prefab);
                    obj.transform.SetParent(stage.transform);
                    bool highGuard=(i==1 && x==116) || (i==2 && x==29) || (i==3 && x==118) || (i==4 && x==132) || (i==6 && x==29);
                    float patrolFloor=highGuard?ledges.Highest(x,heights[x]):heights[x];
                    var size=kind==0?new Vector2(.75f,.73f):kind==1?new Vector2(.78f,.65f):
                             kind==2?new Vector2(.85f,.76f):new Vector2(.75f,.42f);
                    obj.transform.position=new Vector3(x+.5f,patrolFloor+(model.Contains("WindBird")?2.4f:model.StartsWith("Flyers")?3.35f:size.y*.5f),0);
                    var hit=obj.AddComponent<BoxCollider2D>();hit.size=size;hit.isTrigger=true;
                    var enemy=obj.AddComponent<CampaignEnemy>();enemy.stage=stage;enemy.mapColumn=x;enemy.element=kind==0?0:model.Contains("Bat")?5:model.Contains("Bird")?4:element;enemy.training=i==0;enemy.health=kind==2?125:kind==1&&element==1?75:50;
                }
                stage.hero=new GameObject("Player",typeof(Rigidbody2D),typeof(CapsuleCollider2D),typeof(CampaignMotor));
                var cap=stage.hero.GetComponent<CapsuleCollider2D>(); cap.size=new Vector2(.7f,.88f); cap.offset=Vector2.up*.44f;
                stage.follow=new GameObject("Camera",typeof(Camera),typeof(AudioListener)).GetComponent<Camera>();
                stage.follow.orthographic=true; stage.follow.orthographicSize=5.625f; stage.follow.clearFlags=CameraClearFlags.SolidColor; stage.follow.backgroundColor=new Color(.09f,.16f,.18f);
                var canvas=new GameObject("HUD",typeof(Canvas),typeof(CanvasScaler)).GetComponent<Canvas>(); canvas.renderMode=RenderMode.ScreenSpaceOverlay;
                stage.status=new GameObject("Status",typeof(Text)).GetComponent<Text>(); stage.status.transform.SetParent(canvas.transform,false);
                stage.status.font=Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"); stage.status.rectTransform.anchorMin=new Vector2(0,.91f);stage.status.rectTransform.anchorMax=Vector2.one; stage.status.rectTransform.offsetMin=new Vector2(20,0);stage.status.rectTransform.offsetMax=Vector2.zero;
                Physics2D.SyncTransforms();
                CampaignContent.Install(stage,heights,terrain,ledges,spikeColumns);
                var path="Assets/Scenes/Campaign/"+CampaignStage.Scenes[i]+".unity";
                EditorSceneManager.SaveScene(scene,path);entries.Add(new EditorBuildSettingsScene(path,true));
            }
            EditorBuildSettings.scenes=entries.ToArray(); AssetDatabase.SaveAssets();
        }

        private static List<Tilemap> BuildGround(int chapter, float[] heights, TileBase top, TileBase dirt)
        {
            var grid = new GameObject("Grid", typeof(Grid)).transform;
            var maps = new List<Tilemap>();
            int platformLayer = LayerMask.NameToLayer("Platform");
            Tilemap AtHeight(float height)
            {
                float offset = height - Mathf.Floor(height);
                foreach (var map in maps)
                    if (Mathf.Abs(map.transform.localPosition.y - offset) < .0001f) return map;
                string name = offset == 0 ? "Ground" : "Ground " + offset.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture);
                var section = new GameObject(name, typeof(Tilemap), typeof(TilemapRenderer), typeof(TilemapCollider2D));
                section.transform.SetParent(grid, false);
                section.transform.localPosition = Vector3.up * offset;
                section.layer = platformLayer;
                var tiles = section.GetComponent<Tilemap>();
                maps.Add(tiles);
                return tiles;
            }
            void RecoveryStep(int x, float surface)
            {
                AtHeight(surface).SetTile(new Vector3Int(x, Mathf.FloorToInt(surface) - 1, 0), top);
            }
            for (int x = 0; x < heights.Length; x++)
            {
                float surface = heights[x];
                if (surface < -4) continue;
                var map = AtHeight(surface);
                int topRow = Mathf.FloorToInt(surface) - 1;
                int bottom = map.transform.localPosition.y > 0 ? -6 : -5;
                for (int y = bottom; y <= topRow; y++)
                    map.SetTile(new Vector3Int(x, y, 0), y == topRow ? top : dirt);
            }
            // Keep the recovery steps one unit below their banks, including on fractional ground.
            for (int x = 1; x < heights.Length - 1; x++)
            {
                if (heights[x] != -8 || heights[x-1] == -8 || CampaignLedges.IsLightBridge(chapter,x)) continue;
                int end = x;
                while (end + 1 < heights.Length && heights[end + 1] == -8) end++;
                if (end - x + 1 < 3 || end + 1 >= heights.Length) continue;
                float left = heights[x-1], right = heights[end+1];
                RecoveryStep((x+end)/2, Mathf.Min(left, right) - 1);
                if (right > left) RecoveryStep(end, right - 1);
            }
            if (chapter == 0) RecoveryStep(31, 2);
            foreach (var map in maps) map.GetComponent<TilemapCollider2D>().ProcessTilemapChanges();
            Physics2D.SyncTransforms();
            int fractionalColumns = 0;
            for (int x = 0; x < heights.Length; x++)
            {
                float expected = heights[x];
                if (expected < -4 || Mathf.Approximately(expected, Mathf.Round(expected))) continue;
                var hit = Physics2D.Raycast(new Vector2(x + .5f, expected + .5f), Vector2.down, 1f, 1 << platformLayer);
                if (!hit.collider || Mathf.Abs(hit.point.y - expected) > .025f)
                    throw new InvalidDataException($"C{chapter:00} column {x} needs ground at {expected}, measured {(hit.collider ? hit.point.y.ToString() : "no surface")}.");
                fractionalColumns++;
            }
            if (fractionalColumns > 0) Debug.Log($"CAMPAIGN TERRAIN C{chapter:00} verified {fractionalColumns} fractional ground columns.");
            return maps;
        }
    }
}
