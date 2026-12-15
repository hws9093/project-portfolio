#if UNITY_EDITOR || CAMPAIGN_PLAYER_QA
using System.Collections.Generic;
using UnityEngine;

namespace SpiritRuins.Campaign
{
    // Receding-horizon input search. Predictions are disposable values; only the chosen keys reach the player.
    internal static class TrialNavigator
    {
        private struct Path
        {
            public Vector2 p,v;
            public bool floor,firstJump;
            public float score;
        }
        private static readonly int mask=LayerMask.GetMask("Platform");
        private static bool Simulate(ref Path path,bool jump,CampaignEnemy[] enemies)
        {
            if(jump && path.floor){path.v.y=10.8f;path.floor=false;}
            for(int j=0;j<6;j++)
            {
                path.v.x=Mathf.MoveTowards(path.v.x,7.2f,(path.floor?44:27)*.02f);
                float dx=path.v.x*.02f;
                var wall=Physics2D.Raycast(path.p+new Vector2(.32f,.46f),Vector2.right,Mathf.Max(0,dx+.02f),mask);
                if(wall.collider){dx=Mathf.Min(dx,Mathf.Max(0,wall.distance-.015f));path.v.x=0;}
                path.p.x+=dx;
                path.v.y=Mathf.Max(-15,path.v.y-.54f);
                float dy=path.v.y*.02f;
                path.floor=false;
                if(dy<=0)
                {
                    float surface=-100;
                    foreach(float off in Foot)
                    {
                        var hit=Physics2D.Raycast(path.p+new Vector2(off,.065f),Vector2.down,-dy+.085f,mask);
                        if(hit.collider && hit.normal.y>.65f)surface=Mathf.Max(surface,hit.point.y);
                    }
                    if(surface>-99){path.p.y=surface+.012f;path.v.y=0;dy=0;path.floor=true;}
                }
                else
                {
                    var head=Physics2D.Raycast(path.p+Vector2.up*.84f,Vector2.up,dy+.02f,mask);
                    if(head.collider && !head.collider.usedByEffector){dy=0;path.v.y=0;}
                }
                path.p.y+=dy;
                foreach(var enemy in enemies)
                {
                    var d=path.p-(Vector2)enemy.transform.position;
                    if(Mathf.Abs(d.x)>.63f)continue;
                    if(d.y>.14f && d.y<.49f && path.v.y<0){path.v.y=7.6f;path.floor=false;}
                    else if(d.y<.18f && d.y>-.9f)return false;
                }
                if(path.p.y < -3.5f)return false;
            }
            return true;
        }
        private static readonly float[] Foot={-.18f,.18f};
        public static bool Jump(CampaignStage stage,CampaignEnemy[] enemies)
        {
            var paths=new List<Path>{new Path{p=stage.Body.position,v=stage.Body.velocity,floor=true}};
            var candidates=new List<Path>();
            for(int depth=0;depth<10;depth++)
            {
                candidates.Clear();
                foreach(var previous in paths)
                for(int choice=0;choice<(previous.floor?2:1);choice++)
                {
                    var path=previous;
                    if(depth==0)path.firstJump=choice==1;
                    if(!Simulate(ref path,choice==1,enemies))continue;
                    path.score=path.p.x+.12f*path.p.y+(path.floor?.35f:0)+Mathf.Min(0,path.v.y)*.015f;
                    candidates.Add(path);
                }
                if(candidates.Count==0)break;
                candidates.Sort((a,b)=>b.score.CompareTo(a.score));
                paths.Clear();
                foreach(var c in candidates)
                {
                    bool duplicate=false;
                    foreach(var existing in paths)if(Mathf.Abs(c.p.x-existing.p.x)<.18f && Mathf.Abs(c.p.y-existing.p.y)<.20f && Mathf.Abs(c.v.y-existing.v.y)<1f){duplicate=true;break;}
                    if(!duplicate)paths.Add(c);
                    if(paths.Count==8)break;
                }
            }
            return paths.Count>0 && paths[0].firstJump;
        }
    }
}
#endif
