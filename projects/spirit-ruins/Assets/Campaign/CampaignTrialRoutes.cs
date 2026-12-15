#if UNITY_EDITOR || CAMPAIGN_PLAYER_QA
using UnityEngine;

namespace SpiritRuins.Campaign
{
    // The replay reads the same mechanisms the player sees. Its outputs are movement and key presses.
    internal static class CampaignTrialRoutes
    {
        private static CampaignStage scene;
        private static CampaignDevice[] devices;
        private static CampaignGate[] gates;
        private static CampaignEnemy firstTrainingTarget;
        private static CampaignEnemy[] fieldTargets;
        private static CampaignSpikes[] spikes;
        private static bool landedBeyondGap, clearedApproach, launchedGapJump, launchedRidgeJump;
        private static readonly KeyCode[] RouteKeys={KeyCode.X,KeyCode.E,KeyCode.Q,KeyCode.F,KeyCode.DownArrow};

        private static void Press(KeyCode key)
        {
            if(!CampaignInput.Previous.Contains(key))CampaignInput.Held.Add(key);
        }

        private static int Approach(CampaignStage s,float target)
        {
            float dx=target-s.Body.position.x-s.Body.velocity.x*.09f;
            return Mathf.Abs(dx)<.09f?0:dx>0?1:-1;
        }

        private static bool Select(CampaignStage s,int element)
        {
            if(s.ActiveElement==element || s.CanBorrow(element))return true;
            if(s.Record.HasSpirit(element) && s.Motor.IsGrounded)Press(KeyCode.E);
            return false;
        }

        private static void ResetKeys()
        {
            foreach(var key in RouteKeys)CampaignInput.Held.Remove(key);
        }

        private static void Walk(CampaignStage s,int direction,ref int dir,ref bool jump)
        {
            dir=direction;jump=false;
            if(dir==0 || !s.Motor.IsGrounded)return;
            Vector2 foot=s.Body.position;
            int mask=LayerMask.GetMask("Platform");
            float look=Mathf.Abs(s.Body.velocity.x)>4.5f?1.1f:.72f;
            var ahead=Physics2D.Raycast(foot+new Vector2(dir*look,1.45f),Vector2.down,2.25f,mask);
            var wall=Physics2D.Raycast(foot+Vector2.up*.33f,Vector2.right*dir,.75f,mask);
            jump=!ahead.collider || ahead.point.y-foot.y>.22f || wall.collider && !wall.collider.usedByEffector;
        }

        private static void Activate(CampaignStage s,CampaignDevice d,ref int dir,ref bool jump)
        {
            jump=false;dir=0;
            float x=s.Body.position.x;
            float target=d.transform.position.x-(d.element==2?2.95f:d.element==6?1.35f:d.element==3?1.2f:d.element==5?.96f:.62f);
            if(d.element!=1 && !Select(s,d.element))return;
            if(d.element==3 && x>d.transform.position.x-.75f)
            {
                dir=-1;
                return;
            }
            if(d.element==3 && x<d.transform.position.x && d.transform.position.x-x<2f)
            {
                // The altar vine starts on the next stair. A horizontal fireball cast
                // from its lower approach passes under the stem and strikes masonry.
                float stemBottom=d.surface.GetComponent<Collider2D>().bounds.min.y;
                if(s.Body.position.y+.5f<stemBottom+.12f)
                {
                    jump=s.Motor.IsGrounded;
                    return;
                }
            }
            if(d.element==5 && s.Body.position.y>d.transform.position.y+.60f)
            {dir=Approach(s,d.transform.position.x-2.25f);return;}
            if(d.InRange(1) && x<=d.transform.position.x+.3f)
            {
                // Set the actual facing before the cast. A stationary hero keeps its last facing.
                dir=(d.element==2 || d.element==3) && !s.DeviceReady(d.element)?0:1;
                Press(d.element==1?CampaignBindings.Get(CampaignAction.Attack):KeyCode.X);return;
            }
            int toward=Approach(s,target);
            if(d.element==1 || Mathf.Abs(target-x)>2.6f)Walk(s,toward,ref dir,ref jump);
            else dir=toward;
            if(x<d.transform.position.x && Mathf.Abs(x-target)<.4f)dir=1;
        }

        private static void CrossWind(CampaignStage s,float takeoff,float end,ref int dir,ref bool jump)
        {
            dir=0;jump=false;
            if(!Select(s,4))return;
            float x=s.Body.position.x;
            // Climb the approach stairs using their actual floor. Reserve the gust
            // and the gap jump until the flat runway at the very end of the bank.
            if(x<takeoff-1.5f)
            {
                Walk(s,1,ref dir,ref jump);
                return;
            }
            dir=x<end?1:Approach(s,end+.2f);
            if(s.Motor.IsGrounded)jump=x>=takeoff && x<end-.2f;
            else if(x>=takeoff+.15f && x<end && s.Body.velocity.y<6.8f)Press(KeyCode.X);
        }

        private static void CrossObservatorySteps(CampaignStage s,CampaignDevice lens,ref int dir,ref bool jump)
        {
            ResetKeys();dir=0;jump=false;
            if(!Select(s,6))return;
            bool lit=lens.surface.activeSelf && System.Array.TrueForAll(lens.extraSurfaces,p=>p.activeSelf);
            if(!lit)
            {
                if(lens.InRange(1)){Press(KeyCode.X);return;}
                Walk(s,Approach(s,lens.transform.position.x-.75f),ref dir,ref jump);
                return;
            }
            float x=s.Body.position.x;
            dir=1;
            // Take off from the bank, the first tread, and the second tread into the far bank.
            jump=s.Motor.IsGrounded && (x>=61.25f && x<63 || x>=64.85f && x<66 || x>=66.83f && x<68.1f);
        }

        private static void CrossLift(CampaignStage s,CampaignGate gate,ref int dir,ref bool jump)
        {
            float launch=gate.firstDevice.transform.position.x;
            float x=s.Body.position.x;
            float top=gate.firstDevice.surface.GetComponent<Collider2D>().bounds.max.y;
            if(x<=launch+1.4f && s.Body.position.y<top-.11f)
            {
                dir=Approach(s,launch+.25f);jump=s.Motor.IsGrounded;return;
            }
            if(x<gate.firstLanding.x)
            {
                dir=1;jump=s.Motor.IsGrounded && x>=launch+.54f;return;
            }
            Walk(s,Approach(s,gate.firstLanding.centerX()),ref dir,ref jump);
        }

        private static float centerX(this Vector2 span)=>(span.x+span.y)*.5f;

        internal static bool ApproachingSpike(CampaignStage s,int direction)
        {
            if(s!=scene || direction==0 || !s.Motor.IsGrounded)return false;
            var foot=s.Body.position;
            float lead=Mathf.Clamp(Mathf.Abs(s.Body.velocity.x)*.26f,1.08f,1.95f);
            foreach(var spike in spikes)
            {
                float offset=(spike.transform.position.x-foot.x)*direction;
                float surface=spike.transform.position.y-.5f;
                if(offset>=-.2f && offset<lead+.47f && surface<foot.y+1.6f && surface>foot.y-1.85f)
                    return true;
            }
            return false;
        }

        // Make a run-up on the lower route. The combat replay otherwise launches at enemy 12,
        // spending its jump before the three-column gap and falling short of the far bank.
        private static bool CrossFirstChasm(CampaignStage s,ref int dir,ref bool jump)
        {
            Vector2 foot=s.Body.position;
            float x=foot.x;
            if(x<14)landedBeyondGap=launchedGapJump=false;
            if(x>=34)return false;
            ResetKeys();
            dir=1;jump=false;
            if(x<7 && !Select(s,6)){dir=0;return true;}
            Press(KeyCode.X);
            Press(KeyCode.Z);
            if(landedBeyondGap)return true;
            if(!launchedGapJump && !s.Motor.IsGrounded && x>=13.4f && x<17f && foot.y>-.62f)
            {
                // A burrowing slime can toss the player before the launch ledge.
                // Land on the near bank and recover a running start.
                dir=Approach(s,14.05f);
                return true;
            }
            if(s.Motor.IsGrounded && x>=20.22f)
            {
                landedBeyondGap=true;
                Debug.Log($"FIELD OPENING landed chapter={s.chapter} feet={foot}");
                return true;
            }
            if(s.Motor.IsGrounded && x>=15.75f && x<17)
            {
                jump=true;
                launchedGapJump=true;
                if(!CampaignInput.Previous.Contains(KeyCode.Space))
                    Debug.Log($"FIELD OPENING jump chapter={s.chapter} feet={foot} speed={s.Body.velocity.x:F2}");
            }
            // Stop on the far bank before the bat or upper observatory ledge comes into range.
            if(x>19.4f)dir=Approach(s,20.65f);
            return true;
        }

        internal static bool Drive(CampaignStage s,ref int dir,ref bool jump)
        {
            if(s.Record.ending)return false;
            if(s!=scene)
            {
                scene=s;devices=s.GetComponentsInChildren<CampaignDevice>();gates=s.GetComponentsInChildren<CampaignGate>();
                fieldTargets=s.GetComponentsInChildren<CampaignEnemy>();
                spikes=s.GetComponentsInChildren<CampaignSpikes>();
                if(s.chapter==0)firstTrainingTarget=System.Array.Find(fieldTargets,e=>e.mapColumn==20);
                landedBeyondGap=clearedApproach=false;
            }
            if(s.chapter==0)
            {
                float footX=s.Body.position.x;
                // After a death the earlier hint has already closed. Jump at the
                // practice step when its side stops a fresh run from the starting floor.
                if(footX>=4.35f && footX<5 && s.Motor.IsGrounded && Mathf.Abs(s.Body.velocity.x)<1)
                {dir=1;jump=true;return true;}
                if(footX<13){landedBeyondGap=clearedApproach=false;}
                if(!landedBeyondGap && footX>=13 && footX<20)
                {
                    if(s.Motor.IsGrounded && footX>=18.18f)landedBeyondGap=true;
                    else
                    {
                        dir=footX<16.7f?1:Approach(s,18.45f);
                        jump=s.Motor.IsGrounded && footX>=14.72f && footX<16;
                        return true;
                    }
                }
                if(landedBeyondGap && !clearedApproach && firstTrainingTarget && footX<22)
                {
                    if(!firstTrainingTarget.isActiveAndEnabled || !firstTrainingTarget.GetComponent<Collider2D>().enabled)clearedApproach=true;
                    else
                    {
                        float enemyX=firstTrainingTarget.transform.position.x;
                        bool high=s.Body.position.y>firstTrainingTarget.Top+.38f;
                        dir=high?Approach(s,enemyX):Approach(s,Mathf.Min(enemyX-.95f,18.7f));
                        jump=s.Motor.IsGrounded;
                        return true;
                    }
                }
                if(!s.Record.flags.Contains("guard.0.29") || s.Body.position.x<24.0f)return false;
                float y=s.Body.position.y;
                float target=y<2.31f?26.5f:y<3.05f?29.65f:y<4.22f?32.6f:35.35f;
                dir=Approach(s,target);
                jump=s.Motor.IsGrounded && y<4.22f && (y>=2.31f || Mathf.Abs(s.Body.position.x-target)<1.5f);
                return true;
            }
            float x=s.Body.position.x;
            if(s.chapter==2 && x>=33 && x<40)
            {
                // Save the fireball for the water sentry on the raised bank.
                var sentry=System.Array.Find(fieldTargets,e=>e.mapColumn==38);
                if(sentry && sentry.isActiveAndEnabled && sentry.GetComponent<Collider2D>().enabled)
                {
                    ResetKeys();
                    if(!Select(s,3)){dir=0;jump=false;return true;}
                    dir=x<36.15f || s.FacingDirection<0 ? 1 : 0;
                    jump=s.Motor.IsGrounded;
                    if(Mathf.Abs(s.Body.position.y+.52f-sentry.GetComponent<Collider2D>().bounds.center.y)<.42f)
                        Press(KeyCode.X);
                    return true;
                }
            }
            if(s.chapter==4 && x<20)launchedRidgeJump=false;
            if(s.chapter==4 && x>=28 && x<34)
            {
                var bird=System.Array.Find(fieldTargets,e=>e.mapColumn==31);
                if(bird && bird.isActiveAndEnabled && bird.GetComponent<Collider2D>().enabled)
                {
                    ResetKeys();jump=false;
                    float birdX=bird.transform.position.x;
                    dir=Approach(s,Mathf.Clamp(birdX,29.3f,31.25f));
                    if(Select(s,1) && Mathf.Abs(birdX-x)<.95f)
                    {
                        CampaignInput.Held.Add(KeyCode.UpArrow);
                        Press(KeyCode.X);
                    }
                    return true;
                }
            }
            if(s.chapter==4 && x>=16 && x<31.2f)
            {
                ResetKeys();Press(KeyCode.Z);Press(KeyCode.X);
                dir=1;jump=false;
                if(!launchedRidgeJump && x>=21.1f && x<25f)
                {
                    if(!s.Motor.IsGrounded && s.Body.position.y>1)
                        dir=Approach(s,22.35f);
                    if(s.Motor.IsGrounded && x>=23.65f)
                    {
                        jump=true;
                        launchedRidgeJump=true;
                    }
                }
                return true;
            }
            if(s.chapter==7 && x>=99 && x<113)
            {
                // Walk down into the broken seal bed and jump after touching its
                // lower floor. An unrelated attack button here can launch an air gust.
                ResetKeys();dir=1;
                jump=s.Motor.IsGrounded && x>=105.45f && x<107f;
                return true;
            }
            if(s.chapter==1 && (x<16 || x>=40 && x<49))
            {
                // Keep wind thrust for a deliberate use. The quarry lip and the
                // first patrol are both clearable with the normal jump and blade.
                CampaignInput.Held.Remove(KeyCode.X);
                Press(KeyCode.Z);
            }
            if(s.chapter==5 && CrossFirstChasm(s,ref dir,ref jump))return true;
            if(s.chapter==6 && x<37.5f)
            {
                // The lantern sentry watches the upper colonnade. Run beneath it and
                // take off from the near lip of the observation shaft at column 32.
                ResetKeys();dir=1;jump=s.Motor.IsGrounded && x>=31.1f && x<32f;
                if(x<7 && !Select(s,6)){dir=0;return true;}
                Press(KeyCode.X);Press(KeyCode.Z);
                return true;
            }
            if(s.chapter==6 && s.Record.HasRescued(6) && x>=57.2f && x<68.1f)
            {
                var lens=System.Array.Find(devices,d=>d.element==6 && d.transform.position.x<70);
                if(lens){CrossObservatorySteps(s,lens,ref dir,ref jump);return true;}
            }
            if(s.chapter<7 && !s.Record.HasRescued(s.chapter) && s.rescueDevice &&
               x>=s.rescueDevice.transform.position.x-2.8f && x<s.unlockX+4.5f)
            {
                ResetKeys();float target=s.rescueDevice.transform.position.x;
                dir=Approach(s,target);jump=s.chapter==1 && Mathf.Abs(target-x)<1.05f;
                if(!s.Motor.IsGrounded && s.chapter==1)CampaignInput.Held.Add(KeyCode.Space);
                if(Mathf.Abs(target-x)<1.35f)Press(KeyCode.F);
                return true;
            }
            if(s.chapter<7 && s.Record.HasRescued(s.chapter))
            {
                float memory=CampaignStage.MemoryColumns[s.chapter]+.5f;
                bool needsMemory=!s.Record.flags.Contains("clue"+s.chapter);
                if(s.chapter==4 && x>=63 && x<=memory+3.5f && (needsMemory || x<72.3f))
                {
                    ResetKeys();
                    bool practiced=s.Record.flags.Contains("4.practiceGust");
                    // A saved gust can have been performed before a fall. Cross the gap again on this life.
                    if(!practiced || x<72.3f)
                    {
                        if(x>72.5f)Walk(s,-1,ref dir,ref jump);
                        else CrossWind(s,64.9f,72.3f,ref dir,ref jump);
                    }
                    else {dir=Approach(s,memory);jump=false;Press(KeyCode.F);}
                    return true;
                }
                if(s.chapter!=4)
                {
                    var d=System.Array.Find(devices,v=>v.element==s.chapter && v.transform.position.x<memory);
                    if(d && x>=d.transform.position.x-4.4f && x<=memory+3.5f)
                    {
                        bool onNearSide=x<=d.transform.position.x+.1f;
                        bool needsCast=onNearSide && (!d.Active || d.element==5);
                        if(needsCast || needsMemory)
                        {
                            ResetKeys();
                            if(needsCast || !s.Record.flags.Contains(d.id+".used"))Activate(s,d,ref dir,ref jump);
                            else Walk(s,Approach(s,memory),ref dir,ref jump);
                            return true;
                        }
                    }
                }
            }
            if(s.chapter==1 && s.Record.flags.Contains("guard.1.88") && x>=90.1f && x<98.7f)
            {
                var lift=System.Array.Find(devices,d=>d.element==1 && d.transform.position.x>90);
                if(!lift)return false;
                ResetKeys();
                if(!lift.Active){Activate(s,lift,ref dir,ref jump);return true;}
                float top=lift.surface.GetComponent<Collider2D>().bounds.max.y;
                if(x<lift.transform.position.x+.9f && s.Body.position.y<top-.18f)
                {dir=Approach(s,lift.transform.position.x+.1f);jump=s.Motor.IsGrounded;}
                else {dir=1;jump=s.Motor.IsGrounded && x>=lift.transform.position.x+.45f;}
                return true;
            }
            if(s.chapter==1 && x>=98.7f && x<119f)
            {
                // The upper shell guards optional gold. Stay on the continuous lower path
                // and use wind against the enemies on it instead of turning back for the upper shell.
                ResetKeys();dir=1;jump=false;
                Press(KeyCode.Z);
                foreach(var enemy in fieldTargets)
                {
                    if(enemy.mapColumn<103 || enemy.mapColumn>115 || !enemy.isActiveAndEnabled ||
                       !enemy.GetComponent<Collider2D>().enabled)continue;
                    Vector2 offset=(Vector2)enemy.transform.position-s.Body.position;
                    if(offset.x<-.2f || offset.x>1.95f || offset.y<-.7f || offset.y>1.2f)continue;
                    if(s.Motor.IsGrounded)jump=true;
                    else Press(KeyCode.X);
                    break;
                }
                return true;
            }
            foreach(var gate in gates)
            {
                var first=gate.firstDevice;
                if(!first || x<first.transform.position.x-4.65f || x>gate.transform.position.x+1.75f)continue;
                // The gate stays unlocked across deaths. The jet and the shadow wall
                // still need their normal inputs when approaching on a fresh attempt.
                if(s.Record.flags.Contains(gate.id))
                {
                    if(s.chapter==7 && first.element==1 && x<gate.firstLanding.x+.15f)
                    {
                        ResetKeys();
                        if(!first.Active)Activate(s,first,ref dir,ref jump);
                        else CrossLift(s,gate,ref dir,ref jump);
                        return true;
                    }
                    foreach(var device in devices)
                    {
                        if(device!=first && device!=gate.secondDevice)continue;
                        bool needsInput=device.element==2 && !device.Active || device.element==5;
                        if(needsInput && x>=device.transform.position.x-4.2f && x<device.transform.position.x)
                        {
                            ResetKeys();Activate(s,device,ref dir,ref jump);return true;
                        }
                    }
                    continue;
                }
                ResetKeys();
                bool used=first.LastActivated>float.NegativeInfinity || first.element==3 && first.Active;
                if(!used || (first.element==2 && !first.Active)){Activate(s,first,ref dir,ref jump);return true;}
                if(gate.firstLanding.y>gate.firstLanding.x && !gate.HasFirstLanding)
                {
                    if(first.element==1 && s.chapter==4)
                    {
                        dir=Approach(s,first.transform.position.x);
                        float top=first.surface.GetComponent<Collider2D>().bounds.max.y;
                        jump=s.Motor.IsGrounded && s.Body.position.y<top-.16f;
                    }
                    else if(first.element==1)CrossLift(s,gate,ref dir,ref jump);
                    else if(s.chapter==3){dir=Approach(s,gate.firstLanding.centerX());jump=false;}
                    else Walk(s,Approach(s,gate.firstLanding.centerX()),ref dir,ref jump);
                    return true;
                }
                if(gate.needsGust && !gate.HasSecond)
                {
                    CrossWind(s,s.chapter==4?83.72f:72.65f,gate.finalLanding.x+.15f,ref dir,ref jump);return true;
                }
                if(gate.secondDevice && (!gate.HasSecond || gate.secondDevice.element==2 && !gate.secondDevice.Active))
                {
                    Activate(s,gate.secondDevice,ref dir,ref jump);return true;
                }
                if(gate.finalLanding.y>gate.finalLanding.x && !gate.HasFinalLanding)
                {
                    Walk(s,Approach(s,gate.finalLanding.centerX()),ref dir,ref jump);return true;
                }
                Walk(s,1,ref dir,ref jump);return true;
            }
            return false;
        }
    }
}
#endif
