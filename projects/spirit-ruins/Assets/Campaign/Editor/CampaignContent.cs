using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace SpiritRuins.Campaign.Editor
{
    internal static class CampaignContent
    {
        static readonly int[][] Bronze={new int[0],new[]{5,10,25,72,86,112},new[]{6,16,43,63,83,116},new[]{5,15,45,57,83,114},new[]{6,17,44,60,96,120},new[]{6,15,45,57,85,111},new[]{7,14,45,59,87,117}};
        static readonly int[][] Silver={new int[0],new[]{91,104},new[]{67,97},new[]{68,94},new[]{76,140},new[]{73,94},new[]{76,101}};
        static readonly int[][] Gold={new int[0],new[]{35,77,120},new[]{27,103,117},new[]{30,108,123},new[]{37,112,132},new[]{29,108,124},new[]{28,108,129}};
        static readonly string[] Spirit={"","Earth","Water","Fire","Wind","Dark","Light"};
        static readonly string[] Item={"LifeVessel","SpringSeed","FeatherCharm","CoinCharm"};
        static readonly int[][] Loot={new int[0],new[]{113,4},new[]{22,5,74,6},new[]{102,4},new[]{63,5,105,4},new[]{44,6},new[]{23,5,120,4},new int[0]};
        static readonly int[][] Devices={new int[0],new[]{66,1,93,1},new[]{61,2,77,1,86,2},new[]{62,3,79,2,88,3},new[]{83,1},new[]{61,5,81,3,87,5},new[]{61,6,83,5,89,6},new[]{15,1,27,2,66,3,114,5,120,6}};
        static Sprite AssetSprite(string path)=>AssetDatabase.LoadAssetAtPath<Sprite>(path);
        internal static Sprite ImportSprite(string path)
        {
            var importer=(TextureImporter)AssetImporter.GetAtPath(path);
            if(importer.textureType!=TextureImporterType.Sprite || importer.spritePixelsPerUnit!=16 || importer.filterMode!=FilterMode.Point)
            {
                importer.textureType=TextureImporterType.Sprite;importer.spriteImportMode=SpriteImportMode.Single;
                importer.spritePixelsPerUnit=16;importer.filterMode=FilterMode.Point;importer.mipmapEnabled=false;importer.SaveAndReimport();
            }
            return AssetSprite(path);
        }
        internal static PolygonCollider2D PaintedTrigger(SpriteRenderer renderer)
        {
            var shape=renderer.gameObject.AddComponent<PolygonCollider2D>();
            var sprite=renderer.sprite;
            int paths=sprite.GetPhysicsShapeCount();
            if(paths==0)throw new InvalidDataException("Missing trap outline: "+sprite.name);
            shape.pathCount=paths;
            var points=new List<Vector2>();
            for(int i=0;i<paths;i++)
            {
                points.Clear();
                sprite.GetPhysicsShape(i,points);
                shape.SetPath(i,points);
            }
            shape.isTrigger=true;
            return shape;
        }
        static SpriteRenderer Mark(Transform parent,string name,Sprite image,Vector2 position)
        {
            var r=new GameObject(name).AddComponent<SpriteRenderer>();r.sprite=image;r.transform.SetParent(parent);r.transform.position=position;r.sortingOrder=2;return r;
        }
        private static void Gate(CampaignStage stage,int x,float y,string id,string[] keys)
        {
            var root=new GameObject(id+" mechanism");
            root.transform.SetParent(stage.transform,false);
            Vector2 foot=new Vector2(x+.5f,y);
            root.transform.position=foot;
            const float height=4.85f;
            int chapter=stage.chapter==7 && id!="altar"?(id=="sluice"?2:id=="vent"?3:6):stage.chapter;
            CampaignPassageLayout.Housing(root.transform,chapter,foot,height);
            var mark=Mark(root.transform,"Moving door",CampaignPassageLayout.Leaf(chapter),foot+Vector2.up*(height*.5f));
            mark.transform.localScale=new Vector3(.96f/mark.sprite.bounds.size.x,height/mark.sprite.bounds.size.y,1);
            var collider=root.AddComponent<BoxCollider2D>();collider.size=new Vector2(.94f,height);collider.offset=Vector2.up*(height*.5f);
            var gate=root.AddComponent<CampaignGate>();gate.stage=stage;gate.id=stage.chapter+".gate."+id;gate.required=keys;gate.mark=mark;
            if(id=="altar")
            {
                gate.requiredSpirits=6;gate.missingHint="여섯 정령과 세 개의 봉인이 제단문을 연다.";
                return;
            }
            var devices=stage.GetComponentsInChildren<CampaignDevice>();
            gate.firstDevice=devices.Single(d=>d.id+".used"==keys[0]);
            gate.secondDevice=devices.FirstOrDefault(d=>d.id+".used"==keys[1]);
            if(gate.secondDevice)gate.secondDevice.routeGate=gate;
            gate.needsGust=keys[1].EndsWith(".gust");
            if(stage.chapter==2)gate.firstLanding=new Vector2(82,85);
            if(stage.chapter==3)gate.firstLanding=new Vector2(83,86);
            if(stage.chapter==4){gate.firstLanding=new Vector2(81,85);gate.finalLanding=new Vector2(91,94);}
            if(stage.chapter==6)gate.finalLanding=new Vector2(96,99);
            if(stage.chapter==7 && id=="sluice")gate.firstLanding=new Vector2(21,25);
            if(stage.chapter==7 && id=="vent")gate.finalLanding=new Vector2(80,84);
            if(stage.chapter==7 && id=="stars")gate.finalLanding=new Vector2(128,132);
            gate.missingHint=gate.needsGust?"첫 문양에서 힘을 얻고, 틈 위에서 돌풍을 쓴 뒤 착지하자.":
                "두 문양의 장치를 순서대로 작동하고 발판에 착지하자.";
            Sprite first=stage.spirits[gate.firstDevice.element-1].GetComponentInChildren<SpriteRenderer>().sprite;
            Sprite last=stage.spirits[(gate.needsGust?4:gate.secondDevice.element)-1].GetComponentInChildren<SpriteRenderer>().sprite;
            gate.firstRune=Mark(root.transform,"First spirit",first,foot+new Vector2(-.47f,height+.30f));
            gate.secondRune=Mark(root.transform,"Second spirit",last,foot+new Vector2(.47f,height+.30f));
        }
        private static AudioClip Score(string name)
        {
            return AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Campaign/Audio/"+name+".wav");
        }

        private static int MainRouteColumn(int chapter,int kind,int original)
        {
            // Preserve collection IDs across the placement revision. Coins sit on the run out
            // of a rescue or a memory, away from the airborne approach to the next patrol.
            if(chapter==1 && kind==0 && original>=112 && original<=113)return original-54;
            if(chapter==1 && kind==0 && original>=86 && original<=87)return original-12;
            if(chapter==1 && kind==1 && original>=91 && original<=92)return original-31;
            if(chapter==2 && kind==0 && original>=16 && original<=17)return original-13;
            if(chapter==2 && kind==0 && original>=6 && original<=7)return original+44;
            return original;
        }

        private static CampaignArenaEntrance ArenaDoor(CampaignStage stage,CampaignBoss boss,int column,Func<int,float> floorAt)
        {
            float floor=floorAt(column);
            var root=new GameObject("Arena threshold");
            root.transform.SetParent(boss.transform,false);
            root.transform.position=new Vector2(column+.5f,floor);
            var entrance=root.AddComponent<CampaignArenaEntrance>();
            entrance.lowerFraction=new[]{0f,0f,1f,0f,0f,1f,.5f,.5f}[stage.chapter];
            if(stage.chapter==4)
            {
                entrance.openAir=true;
                var vane=ImportSprite("Assets/Campaign/Art/Architecture/RidgeVane.png");
                CampaignPassageLayout.Piece(root.transform,"Broken wind vane",vane,
                    new Vector2(column-1.15f,floorAt(column-2)+vane.bounds.extents.y),-3);
                return entrance;
            }
            entrance.barrier=root.AddComponent<BoxCollider2D>();
            entrance.barrier.enabled=false;
            var grille=CampaignPassageLayout.Leaf(stage.chapter);
            const float height=CampaignArenaEntrance.Height;
            foreach(bool above in new[]{true,false})
            {
                var leaf=Mark(root.transform,above?"Head gate":"Sill gate",grille,root.transform.position);
                leaf.sortingOrder=4;
                leaf.maskInteraction=SpriteMaskInteraction.VisibleInsideMask;
                if(above)entrance.upper=leaf;else entrance.lower=leaf;
            }
            var mask=new GameObject("Gate aperture").AddComponent<SpriteMask>();
            mask.transform.SetParent(root.transform,false);
            mask.transform.localPosition=Vector3.up*(height*.5f);
            mask.transform.localScale=new Vector3(1.1f,height,1);
            entrance.aperture=mask;
            entrance.barrier.size=new Vector2(1f,height);
            entrance.barrier.offset=Vector2.up*(height*.5f);
            entrance.barrier.enabled=false;
            root.layer=LayerMask.NameToLayer("Platform");
            CampaignPassageLayout.Housing(root.transform,stage.chapter,root.transform.position,height);
            var footing=ImportSprite("Assets/Campaign/Art/Architecture/"+stage.chapter+"-Wall.png");
            foreach(float side in new[]{-1f,1f})
            {
                float x=column+.5f+1.55f*side;
                float lowerFloor=floorAt(Mathf.FloorToInt(x));
                if(lowerFloor>=floor)continue;
                var pier=CampaignPassageLayout.Piece(root.transform,"Terrace footing",footing,
                    new Vector2(x,(floor+lowerFloor)*.5f),-4);
                pier.transform.localScale=new Vector3(1.50f/footing.bounds.size.x,(floor-lowerFloor)/footing.bounds.size.y,1);
            }
            var handle=CampaignPassageLayout.Piece(root.transform,"Emergency pawl",
                ImportSprite("Assets/Campaign/Art/Architecture/PatrolWinch.png"),
                new Vector2(column+2.15f,floorAt(column+2)+.65f),1);
            handle.transform.localScale=Vector3.one*.51f;
            entrance.releaseHandle=handle;
            return entrance;
        }

        public static void Install(CampaignStage stage,float[] ground, List<UnityEngine.Tilemaps.Tilemap> terrain, CampaignLedges ledges,List<int> spikeColumns)
        {
            int n=stage.chapter;
            string[] fieldScores = {"Bridge","Roots","Sluice","Furnace","Cliffs","Hollow","Orrery","Altar"};
            string[] guardianScores = {null,"Guardian","FloodgateCoil","AshAndIron","MaskOnTheGale","WalkersReflection","LensInOrbit","EpicBossBattle"};
            stage.musicLoop=Score(fieldScores[n]);
            stage.guardianScore=n==0?null:Score(guardianScores[n]);
            stage.merchantScore=n>0 && n<7?Score("MendersWaltz"):null;
            stage.memoryScore=Score("EchoOfTheGate");
            stage.homeScore=n==7?Score("Home"):null;
            if(n==7)stage.homecomingSky=AssetSprite("Assets/Campaign/Art/Homecoming.png");
            stage.spellEffects=Array.ConvertAll(new[]{"EarthShards","WaterDrop","FirePatch","WindGust","DarkPulse","LightRay"},
                key=>AssetDatabase.LoadAssetAtPath<GameObject>("Assets/ElementalArt/Prefabs/Effects/"+key+".prefab"));
            stage.landingEffect=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/ElementalArt/Prefabs/Effects/SkidDust.prefab");
            stage.stompEffect=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/ElementalArt/Prefabs/Effects/StompImpact.prefab");
            stage.vesselBreakEffect=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/ElementalArt/Prefabs/Effects/VesselBreak.prefab");
            const string sounds="Assets/Casual Game Sounds U6/CasualGameSounds/DM-CGS-";
            stage.impactSound=AssetDatabase.LoadAssetAtPath<AudioClip>(sounds+"08.wav");
            var backdrop=Mark(stage.follow.transform,"Distant ruins",ImportSprite("Assets/Campaign/Art/Ruins"+n+".png"),Vector2.zero);
            stage.distantRuins=backdrop;
            backdrop.transform.localPosition=new Vector3(0,0,16);backdrop.sortingOrder=-20;
            backdrop.transform.localScale=Vector3.one*(22f/backdrop.sprite.bounds.size.x);
            Func<int,float> floor=x=>ground[x]<-4?ground[Mathf.Max(0,x-3)]:ground[x];
            var capArt=CampaignArchitecture.Build(stage,ground,terrain);
            var lip=CampaignArchitecture.RefugeLip(n,capArt);
            ledges.Install(stage.transform,lip);
            var spikeSprite=ImportSprite("Assets/Campaign/Art/Architecture/IronFloorSpike.png");
            // The opaque tooth is eight rows high; each row narrows by one pixel on either side.
            var spikeOutline=new Vector2[32];
            for(int row=0;row<8;row++)
            {
                float left=(row-8)/16f;
                float bottom=(row-8)/16f;
                float top=(row-7)/16f;
                spikeOutline[2*row]=new Vector2(left,bottom);
                spikeOutline[2*row+1]=new Vector2(left,top);
                spikeOutline[30-2*row]=new Vector2(-left,top);
                spikeOutline[31-2*row]=new Vector2(-left,bottom);
            }
            void Spike(int column,float surface)
            {
                if(surface< -4 || Array.IndexOf(stage.checkpoints,column)>=0)
                    throw new InvalidDataException("Unsafe spike placement C"+n+" x="+column);
                var teeth=Mark(stage.transform,"Iron spike "+column,spikeSprite,new Vector2(column+.5f,surface+.5f));
                var danger=teeth.gameObject.AddComponent<PolygonCollider2D>();
                danger.points=spikeOutline;
                danger.isTrigger=true;
                teeth.gameObject.AddComponent<CampaignSpikes>().stage=stage;
            }
            foreach(int column in spikeColumns)Spike(column,ground[column]);
            if(n==5)Spike(31,ledges.Highest(31,ground[31]));
            var coins=AssetDatabase.LoadAllAssetsAtPath("Assets/Simple 2D Platformer BE2/Sprites/Coins.png").OfType<Sprite>().ToArray();
            var icons=new Sprite[7];
            for(int k=0;k<3;k++)icons[k]=coins.First(c=>c.name==new[]{"Bronze 0","Silver 0","Gold 0"}[k]);
            for(int k=0;k<4;k++)icons[k+3]=AssetSprite("Assets/ElementalArt/Sprites/Items/"+Item[k]+"/Frame0.png");
            stage.silverCoinIcon=icons[1];stage.goldCoinIcon=icons[2];stage.shopCoin=icons[0];stage.shopSeed=icons[4];
            stage.vesselIcon=icons[3];
            stage.humanForm=AssetSprite("Assets/Campaign/Resources/Cast/Human.png");
            stage.sibling=AssetSprite("Assets/Campaign/Resources/Cast/Sibling.png");
            stage.keeperForm=AssetSprite("Assets/Campaign/Resources/Cast/Keeper.png");
            if(n==7)
            {
                stage.siblingGreeting=AssetSprite("Assets/Campaign/Resources/Cast/SiblingArrive.png");
                stage.keeperClaim=AssetSprite("Assets/Campaign/Resources/Cast/KeeperClaim.png");
            }
            if(n==0)
            {
                var scene=stage.gameObject.AddComponent<CampaignPrologue>();
                scene.stage=stage;scene.masonry=capArt;scene.stone=AssetSprite("Assets/TitleScreen/Art/SpiritStone.png");
                scene.skeleton=stage.forms[0].GetComponentInChildren<SpriteRenderer>().sprite;
            }
            void Pickup(int x,int kind,int? upperShelf=null)
            {
                float Support(int c) => kind==2 || upperShelf.HasValue ? ledges.Highest(c,ground[c]) : ledges.PickupSupport(c,ground[c]);
                int planned=upperShelf ?? MainRouteColumn(n,kind,x),column=planned;
                float top=Support(column);
                if(upperShelf.HasValue && (ground[column]<-4 || top-ground[column]<2))
                    throw new InvalidDataException($"C{n} needs an optional upper reward shelf at x={column}.");
                // Currency and consumables over a pit belong on the nearest safe lip.
                for(int radius=1;top<-4 && radius<stage.length;radius++)
                    foreach(int candidate in new[]{planned-radius,planned+radius})
                    {
                        if(candidate<0 || candidate>=stage.length)continue;
                        float support=Support(candidate);
                        if(support<-4)continue;
                        top=support;column=candidate;break;
                    }
                bool overSpike=spikeColumns.Contains(column) && Mathf.Abs(top-ground[column])<.1f;
                float grabHeight=overSpike?1.55f:.8f;
                var r=Mark(stage.transform,"Pickup "+kind+" "+x,icons[kind],new Vector2(column+.5f,top+grabHeight));
                var p=r.gameObject.AddComponent<CampaignPickup>();p.stage=stage;p.kind=kind;p.id=n+"."+kind+"."+x;
            }
            if(n>0 && n<7)
            {
                for(int k=0;k<3;k++)
                    foreach(int x in new[]{Bronze[n],Silver[n],Gold[n]}[k])
                    {
                        if(k==2 && x==CampaignEncounterLayout.GuardedGold[n])continue;
                        Pickup(x,k);if(k<2)Pickup(x+1,k);
                    }
            }
            // Keep the quarry vessel's collection ID when moving it off the main path.
            if(n==1)Pickup(7,3,upperShelf:39);
            for(int j=0;j<Loot[n].Length;j+=2)Pickup(Loot[n][j],Loot[n][j+1]);
            for(int j=0;j<Devices[n].Length;j+=2)
            {
                int x=Devices[n][j],e=Devices[n][j+1];float y=floor(x);
                var sign=Mark(stage.transform,"Device "+Spirit[e],icons[2],new Vector2(x+.5f,y+.45f));
                sign.sprite=stage.spirits[e-1].GetComponentInChildren<SpriteRenderer>().sprite;
                sign.transform.localScale=Vector3.one*1.6f;
                var d=sign.gameObject.AddComponent<CampaignDevice>();d.stage=stage;d.element=e;d.id=n+".device."+x;d.sign=sign;
                if(e==6)
                {
                    int firstWidth=3,secondWidth=n==7?3:2;
                    float firstTop=n==7?2.7f:x==61?.9f:2.55f;
                    float secondTop=n==7?3.45f:x==61?1.8f:3.25f;
                    d.surface=CampaignLedges.Platform(stage.transform,lip,x+2,firstWidth,firstTop,"Hidden star path I");
                    d.extraSurfaces=new[]{CampaignLedges.Platform(stage.transform,lip,x+2+firstWidth,secondWidth,secondTop,"Hidden star path II")};
                    continue;
                }
                var surface=Mark(stage.transform,Spirit[e]+" surface",e==1?stage.earthPlatform.GetComponentInChildren<SpriteRenderer>().sprite:sign.sprite,new Vector2(x+.5f+(e==6?2:0),y+(e==1?.12f:e==6?.9f:1)));
                surface.transform.localScale=new Vector3(e==1||e==6?2.5f:1.25f,e==1||e==6?.45f:2f,1);
                d.surface=surface.gameObject;
                if(e==2)
                {
                    var nozzle=ImportSprite("Assets/Campaign/Art/Architecture/SteamNozzle.png");
                    Mark(stage.transform,"Steam nozzle",nozzle,new Vector2(x+.5f,y+nozzle.bounds.extents.y));
                    surface.sprite=ImportSprite("Assets/Campaign/Art/Architecture/SteamVent.png");
                    surface.transform.localScale=Vector3.one;
                    PaintedTrigger(surface);
                    surface.gameObject.AddComponent<SteamDamage>().stage=stage;
                }
                else
                {
                    var col=surface.gameObject.AddComponent<BoxCollider2D>();col.size=Vector2.one;
                    surface.gameObject.layer=LayerMask.NameToLayer("Platform");
                    if(e==1){var effector=surface.gameObject.AddComponent<PlatformEffector2D>();effector.useOneWay=true;effector.surfaceArc=145;col.usedByEffector=true;}
                }
            }
            if(n>0 && n<7)
            {
                var shrine=Mark(stage.transform,"Rescue shrine",stage.spirits[n-1].GetComponentInChildren<SpriteRenderer>().sprite,new Vector2(stage.unlockX+.5f,floor(stage.unlockX)+1));
                shrine.transform.localScale=Vector3.one*2;
                stage.captiveSpirit=shrine;
                int switchX=CampaignStage.RescueColumns[n];
                string[] apparatus={"","0","Spillway-Housing","Firebox-Housing","GuardSigil","Waylamp","Lens-Housing"};
                Sprite switchArt=n==1?stage.earthPlatform.GetComponentInChildren<SpriteRenderer>().sprite:ImportSprite("Assets/Campaign/Art/Architecture/"+apparatus[n]+".png");
                stage.rescueDevice=Mark(stage.transform,"Spirit release",switchArt,new Vector2(switchX+.5f,floor(switchX)+.24f));
                int storyX=CampaignStage.MemoryColumns[n];
                var evidence=AssetSprite("Assets/Campaign/Resources/DialogueProps/"+n+".png");
                float shelf=ledges.Highest(storyX,floor(storyX));
                stage.memoryRelic=Mark(stage.transform,"Gatekeeper memory",evidence,new Vector2(storyX+1.25f,shelf+evidence.bounds.extents.y+.25f));
                stage.memoryRelic.sortingOrder=-2;
            }
            switch(n)
            {
                case 2: Gate(stage,89,floor(89),"sluice",new[]{"2.device.77.used","2.device.86.used"});break;
                case 3: Gate(stage,90,floor(90),"vent",new[]{"3.device.79.used","3.device.88.used"});break;
                case 4: Gate(stage,93,floor(93),"bridge",new[]{"4.device.83.used","4.gust"});break;
                case 5: Gate(stage,90,floor(90),"veil",new[]{"5.device.81.used","5.device.87.used"});break;
                case 6: Gate(stage,98,floor(98),"stars",new[]{"6.device.83.used","6.device.89.used"});break;
                case 7:
                    Gate(stage,30,floor(30),"sluice",new[]{"7.device.15.used","7.device.27.used"});
                    Gate(stage,84,floor(84),"vent",new[]{"7.device.66.used","7.gust"});
                    Gate(stage,132,floor(132),"stars",new[]{"7.device.114.used","7.device.120.used"});
                    Gate(stage,151,floor(151),"altar",new[]{"7.gate.sluice","7.gate.vent","7.gate.stars"});break;
            }
            CampaignEncounterLayout.Install(stage,ground,ledges,icons);
            if(n==0)return;
            var boss=new GameObject("Guardian arena").AddComponent<CampaignBoss>();
            boss.transform.SetParent(stage.transform);boss.stage=stage;
            // Leave room behind the furnace's extended fist on the return charge.
            int exitClearance=n==7?17:n==3?11:9;
            int bx=stage.length-exitClearance;
            boss.transform.position=new Vector2(bx+.5f,floor(bx));
            int gateColumn=bx-10;
            boss.entrance=ArenaDoor(stage,boss,gateColumn,floor);
            var ledgeArt=lip;
            foreach(int side in new[]{-1,1})
            {
                for(int tile=3;tile<=6;tile++)
                {
                    var ledge=Mark(n==7?boss.transform:stage.transform,"Refuge",ledgeArt,new Vector2(bx+.5f+side*tile,floor(bx)+1.75f));
                    ledge.sortingOrder=-3;
                    ledge.gameObject.layer=LayerMask.NameToLayer("Platform");
                    var platform=ledge.gameObject.AddComponent<BoxCollider2D>();platform.size=new Vector2(1,.2f);platform.offset=Vector2.down*.1f;
                    platform.usedByEffector=true;ledge.gameObject.AddComponent<PlatformEffector2D>().useOneWay=true;
                }
            }
        }
    }
}
