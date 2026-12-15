using System.Linq;
using UnityEngine;
using UnityEngine.Tilemaps;

namespace SpiritRuins.Campaign.Editor
{
    internal static class CampaignEncounterLayout
    {
        private const string Art="Assets/Campaign/Art/Architecture/";
        // One of the three existing gold coins in each elemental chapter is guarded.
        internal static readonly int[] GuardedGold={-1,35,27,123,132,124,28,-1};

        internal static void Install(CampaignStage stage,float[] heights,CampaignLedges ledges,Sprite[] items)
        {
            var enemies=stage.GetComponentsInChildren<CampaignEnemy>();
            var gateArt=CampaignContent.ImportSprite(Art+"PatrolBridge.png");
            var winchArt=CampaignContent.ImportSprite(Art+"PatrolWinch.png");
            var guardMark=CampaignContent.ImportSprite(Art+"GuardSigil.png");
            var goldMark=CampaignContent.ImportSprite(Art+"BountySigil.png");
            var cap=CampaignContent.ImportSprite(Art+stage.chapter+"-Cap.png");
            var lip=CampaignArchitecture.RefugeLip(stage.chapter,cap);

            CampaignEncounter Sentry(int guardColumn,int gateColumn)
            {
                var target=enemies.Single(e=>e.mapColumn==guardColumn);
                var room=Room(stage,target,gateColumn,guardMark);
                float floor=heights[gateColumn];
                const float span=4.70f;
                room.lattice=Visual(room.transform,gateArt,"Raised patrol bridge",new Vector2(room.GateX,floor+span*.5f),2);
                room.lattice.transform.localScale=new Vector3(.56f/gateArt.bounds.size.x,span/gateArt.bounds.size.y,1);
                Visual(room.transform,winchArt,"Counterweight and hinge",new Vector2(room.GateX-1.0f,floor+winchArt.bounds.extents.y),-2);
                var bar=room.gameObject.AddComponent<BoxCollider2D>();
                bar.size=new Vector2(.55f,span);bar.offset=new Vector2(0,floor+span*.5f);
                room.barrier=bar;
                if(target.element==2 || target.element==3 || target.element==6)
                    BuildTrap(room,target.element,floor);
                return room;
            }

            CampaignEncounter Bounty(int x)
            {
                var target=enemies.Single(e=>e.mapColumn==x);
                var room=Room(stage,target,x,goldMark);
                int coin=GuardedGold[stage.chapter];
                room.rewardKind=coin<0?3:2;
                int column=coin<0?x:coin;
                room.rewardSprite=items[room.rewardKind];
                room.rewardId=coin<0?"7.bat.vessel":stage.chapter+".2."+coin;
                float top=ledges.Highest(column,heights[column]);
                room.rewardPosition=new Vector2(column+.5f,top+.8f);
                return room;
            }

            // Short one-way landings give the player a way to read an attack and choose a height.
            void Perch(int x,float rise,int tiles)
            {
                CampaignLedges.Platform(stage.transform,lip,x,tiles,heights[x]+rise,"Lookout");
            }

            switch(stage.chapter)
            {
                case 0:
                    var training=Sentry(29,33);
                    training.sluiceSteps=CampaignLedges.Platform(stage.transform,lip,29,2,3.2f,"Retractable exit step").transform;
                    break;
                case 1:
                    Perch(84,1.6f,2);Perch(106,1.55f,2);
                    Sentry(88,92);
                    var shell=Bounty(30);
                    shell.sluiceSteps=CampaignLedges.Platform(stage.transform,lip,30,2,1.8f,"Shell quarry return step").transform;
                    break;
                case 2:
                    Perch(8,1.45f,2);
                    var sluice=Sentry(12,17);
                    sluice.sluiceSteps=new GameObject("Sluice stepping stones").transform;
                    sluice.sluiceSteps.SetParent(stage.transform,false);
                    for(int x=19;x<=20;x++)
                    {
                        var step=Visual(sluice.sluiceSteps,cap,"Drain cover",new Vector2(x+.5f,-.27f),1);
                        step.transform.localScale=new Vector3(1,.54f,1);
                        step.gameObject.layer=LayerMask.NameToLayer("Platform");
                        var support=step.gameObject.AddComponent<BoxCollider2D>();
                        support.size=Vector2.one;
                        support.usedByEffector=true;
                        step.gameObject.AddComponent<PlatformEffector2D>().useOneWay=true;
                    }
                    Bounty(29);
                    break;
                case 3:
                    Perch(124,1.45f,2);
                    Sentry(127,130);
                    Bounty(118);
                    break;
                case 4:
                    Perch(102,1.7f,2);
                    var wing=Sentry(106,110);
                    wing.sluiceSteps=CampaignLedges.Platform(stage.transform,lip,106,2,3.4f,"Windmill return step").transform;
                    Bounty(132);
                    break;
                case 5:
                    Perch(124,1.35f,2);
                    Sentry(127,131);
                    Bounty(118);
                    break;
                case 6:
                    Perch(130,1.35f,2);
                    Sentry(132,136);
                    Bounty(29);
                    break;
                case 7:
                    Perch(40,1.5f,2);Perch(90,1.45f,2);
                    Sentry(44,48);
                    Sentry(93,97);
                    Bounty(137);
                    break;
            }
        }

        private static void BuildTrap(CampaignEncounter room,int element,float floor)
        {
            string style=element==2?"Spillway":element==3?"Firebox":"Lens";
            float span=element==3?1.6f:3.1f;
            float height=element==3?1.15f:element==2?.65f:.4f;
            float edge=room.GateX-1;
            var housing=Visual(room.transform,CampaignContent.ImportSprite(Art+style+"-Housing.png"),
                style,new Vector2(edge,floor+.48f),3);
            var discharge=Visual(room.transform,CampaignContent.ImportSprite(Art+style+"-Discharge.png"),
                "Discharge",new Vector2(edge-span*.5f,floor+height*.5f+.12f),5);
            discharge.transform.localScale=new Vector3(span/discharge.sprite.bounds.size.x,height/discharge.sprite.bounds.size.y,1);
            discharge.enabled=false;
            var trap=housing.gameObject.AddComponent<CampaignFieldTrap>();
            trap.stage=room.stage;
            trap.discharge=discharge;
            // The splash, flame and beam sprites carry their painted silhouette.
            // Keep the harmless warning off the physics query until the attack fires.
            trap.danger=CampaignContent.PaintedTrigger(discharge);
            trap.danger.enabled=false;
            discharge.gameObject.layer=LayerMask.NameToLayer("Ignore Raycast");
            room.trap=trap;
        }

        private static CampaignEncounter Room(CampaignStage stage,CampaignEnemy guard,int column,Sprite badge)
        {
            var room=new GameObject("Guard post "+guard.mapColumn).AddComponent<CampaignEncounter>();
            room.transform.SetParent(stage.transform,false);
            room.transform.position=new Vector3(column+.5f,0,0);
            room.guard=guard;room.stage=stage;
            room.recordKey="guard."+stage.chapter+"."+guard.mapColumn;
            room.marker=Visual(room.transform,badge,"Target badge",guard.transform.position+Vector3.up*.94f,6);
            guard.encounter=room;
            return room;
        }

        private static SpriteRenderer Visual(Transform parent,Sprite sprite,string label,Vector2 position,int sort)
        {
            var renderer=new GameObject(label).AddComponent<SpriteRenderer>();
            renderer.transform.SetParent(parent,false);
            renderer.sprite=sprite;
            renderer.transform.position=position;
            renderer.sortingOrder=sort;
            return renderer;
        }
    }
}
