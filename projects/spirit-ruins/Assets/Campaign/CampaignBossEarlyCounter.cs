// 면접 공부 · 땅·물·불 구역의 반격 장치와 공격 중 사용 가능한 상호작용을 담당한다.
// System.Collections의 타입을 전체 이름 없이 사용한다.
using System.Collections;
// UnityEngine의 타입을 전체 이름 없이 사용한다.
using UnityEngine;

// 프로젝트 타입을 같은 이름의 다른 라이브러리 코드와 구분한다.
namespace SpiritRuins.Campaign
{
    // partial로 나뉜 파일들이 컴파일 시 하나의 클래스로 합쳐진다.
    public sealed partial class CampaignBoss
    {
        // 초기화한 저장 공간을 재사용한다. readonly는 이 필드에 다른 객체를 다시 대입하는 것을 막는다.
        private static readonly Sprite[,] ApparatusPoses=new Sprite[3,3];
        private SpriteRenderer apparatus, quarrySight, fallingStone;
        private bool earlySolved;
        // 외부에서는 읽을 수 있고 쓰기는 내부에서만 하도록 상태 변경 위치를 제한한다.
        internal bool EarlyTrialOpen {get;private set;}
        // 외부에서는 읽을 수 있고 쓰기는 내부에서만 하도록 상태 변경 위치를 제한한다.
        internal bool QuarryLocked {get;private set;}
        // 호출자가 값을 읽는 시점에 오른쪽 식을 계산해 전달한다.
        internal Vector2 ApparatusContact => (Vector2)apparatus.transform.position+
            Vector2.up*(stage.chapter==1?.20f:1.0f);

        private void ResetEarlyCounter()
        {
            EarlyTrialOpen=QuarryLocked=earlySolved=false;
            // 'stage && stage.Motor'이 성립할 때 이 분기의 처리를 실행한다.
            if(stage && stage.Motor)stage.Motor.Impact-=StrikeQuarryFooting;
            // 'quarrySight'이 성립할 때 이 분기의 처리를 실행한다.
            if(quarrySight)quarrySight.enabled=false;
            // 'fallingStone'이 성립할 때 이 분기의 처리를 실행한다.
            if(fallingStone)fallingStone.enabled=false;
            // '!stage || stage.chapter<1 || stage.chapter>3'일 때 뒤쪽 갱신을 건너뛰고 현재 호출을 끝낸다.
            if(!stage || stage.chapter<1 || stage.chapter>3)return;
            // '!apparatus'이 성립할 때 이 분기의 처리를 실행한다.
            if(!apparatus)
            {
                // '!ApparatusPoses[0,0]'이 성립할 때 이 분기의 처리를 실행한다.
                if(!ApparatusPoses[0,0])
                {
                    var sheet=Resources.Load<Texture2D>("GuardianClimax/EarlyApparatus");
                    // 개수나 순서, 인덱스가 필요한 처리이므로 지정한 범위에서 반복한다.
                    for(int chapter=0;chapter<3;chapter++)
                        // 개수나 순서, 인덱스가 필요한 처리이므로 지정한 범위에서 반복한다.
                        for(int frame=0;frame<3;frame++)
                            ApparatusPoses[chapter,frame]=Sprite.Create(sheet,
                                new Rect(frame*64,(2-chapter)*40,64,40),new Vector2(.5f,0),16,0,SpriteMeshType.FullRect);
                }
                string[] names={"","Cracked quarry footing","Sluice bypass","Furnace pressure line"};
                apparatus=new GameObject(names[stage.chapter]).AddComponent<SpriteRenderer>();
                apparatus.transform.SetParent(transform,false);
                // The plate sits inside the channel, clear of the overhanging one-way refuge.
                // 위치 또는 방향 처리에 사용할 apparatus.transform.localPosition의 상태를 갱신한다.
                apparatus.transform.localPosition=Vector2.right*(stage.chapter==1?1.55f:stage.chapter==2?-1.85f:1.80f);
                apparatus.sortingOrder=1;
            }
            SetApparatus(0);
        }

        private void SetApparatus(int pose)
        {
            // 화면 표현 처리에 사용할 apparatus.color의 상태를 갱신한다.
            apparatus.color=Color.white;
            // 화면 표현 처리에 사용할 apparatus.sprite의 상태를 갱신한다.
            apparatus.sprite=ApparatusPoses[stage.chapter-1,pose];
        }

        // 여러 프레임에 걸쳐 단계를 진행할 수 있도록 코루틴으로 처리한다.
        private IEnumerator EarlyGuardianTrial(int chapter,Vector2 origin,float side)
        {
            // '!apparatus'이 성립할 때 이 분기의 처리를 실행한다.
            if(!apparatus)ResetEarlyCounter();
            EarlyTrialOpen=true;
            // 'chapter==1'이 성립할 때 이 분기의 처리를 실행한다.
            if(chapter==1)stage.Motor.Impact+=StrikeQuarryFooting;
            // 입력과 점프 처리에 사용할 ClimaxJump의 상태를 갱신한다.
            ClimaxJump=false;
            SetApparatus(1);
            float aim=origin.x;
            climaxRefuge=origin.x;
            followupWindupStart=Time.time;
            followupWindupEnd=Time.time+(chapter==1?2.5f:3f);
            opensAt=followupWindupEnd+1.25f;
            closesAt=opensAt+ClimaxRecoverySeconds;
#if UNITY_EDITOR || CAMPAIGN_PLAYER_QA
            Debug.Log($"EARLY COUNTER START chapter={chapter} time={Time.time:F2}");
#endif
            // 조건이 유지되는 동안 반복하고 조건이 끝나면 다음 단계로 넘어간다.
            while(Time.time<followupWindupEnd && Fighting && !earlySolved)
            {
                // 지면과 발 위치 계산에 쓸 중간값이나 참조를 현재 호출에 보관한다.
                var foot=stage.Body.position;
                var gap=foot-ApparatusContact;
                // 'chapter==1'이 성립할 때 이 분기의 처리를 실행한다.
                if(chapter==1)
                {
                    aim=Mathf.Clamp(foot.x,Center-6,Center+6);
                    ShowQuarryAim(aim);
                }
                else if(chapter==2)
                {
                    bool reachable=stage.Motor.IsGrounded && Mathf.Abs(gap.x)<1.05f &&
                        Mathf.Abs(foot.y+.6f-ApparatusContact.y)<.85f;
                    // 'gap.sqrMagnitude<3.5f*3.5f'이 성립할 때 이 분기의 처리를 실행한다.
                    if(gap.sqrMagnitude<3.5f*3.5f)
                        stage.OfferWorldPrompt(ApparatusContact+Vector2.up*1.55f,"배수 레버 열기",reachable);
                    // 'reachable && CampaignInput.Down(CampaignAction.Interact)'이 성립할 때 이 분기의 처리를 실행한다.
                    if(reachable && CampaignInput.Down(CampaignAction.Interact))earlySolved=true;
                }
                // 현재 진행 상태를 유지하고 다음 프레임에 이 지점 이후를 실행한다.
                yield return null;
            }
            // '!Fighting'일 때 이후 단계를 실행하지 않고 코루틴을 끝낸다.
            if(!Fighting)yield break;
            // 'chapter==1'이 성립할 때 이 분기의 처리를 실행한다.
            if(chapter==1)stage.Motor.Impact-=StrikeQuarryFooting;
            // 'chapter==1 && !earlySolved'이 성립할 때 이 분기의 처리를 실행한다.
            if(chapter==1 && !earlySolved)
            {
                QuarryLocked=true;
                float evadeSide=aim>=Center?-1:1;
                climaxRefuge=aim+2.4f*evadeSide;
                quarrySight.enabled=false;
                // The shadow ceases tracking, giving the hero a full warning before impact.
                var spot=new Vector2(aim,origin.y+.60f);
                const float dropWarningSeconds = 1f;
                CampaignHazard.Spawn(this,spot,new Vector2(1.8f,1.20f),Vector2.zero,dropWarningSeconds,.26f,Colors[1],1,true);
                stage.WarnOfGuardianAttack(dropWarningSeconds);
                followupWindupStart=Time.time;
                followupWindupEnd=Time.time+dropWarningSeconds;
                opensAt=followupWindupEnd+.40f;
                // '!fallingStone'이 성립할 때 이 분기의 처리를 실행한다.
                if(!fallingStone)
                {
                    fallingStone=new GameObject("Falling quarry block").AddComponent<SpriteRenderer>();
                    fallingStone.transform.SetParent(transform,false);
                    fallingStone.sortingOrder=5;
                    // 화면 표현 처리에 사용할 fallingStone.sprite의 상태를 갱신한다.
                    fallingStone.sprite=CampaignHazard.Raster("....++++++.....","..++######++...",
                        ".+##########++.","+###++####+++++","+####++#++##+#+","+####+##+#####+",
                        ".+##+###++++##+","..++#####+++#+.","....+++++++++..");
                    // 화면 표현 처리에 사용할 fallingStone.color의 상태를 갱신한다.
                    fallingStone.color=new Color(.72f,.65f,.47f);
                    // 화면 표현 처리에 사용할 fallingStone.transform.localScale의 상태를 갱신한다.
                    fallingStone.transform.localScale=Vector3.one*1.48f;
                }
                fallingStone.enabled=true;
                // 조건이 유지되는 동안 반복하고 조건이 끝나면 다음 단계로 넘어간다.
                while(Time.time<followupWindupEnd && Fighting)
                {
                    float t=Mathf.InverseLerp(followupWindupStart,followupWindupEnd,Time.time);
                    // 위치 또는 방향 처리에 사용할 fallingStone.transform.position의 상태를 갱신한다.
                    fallingStone.transform.position=spot+Vector2.up*(4.5f*(1-t*t));
                    // 현재 진행 상태를 유지하고 다음 프레임에 이 지점 이후를 실행한다.
                    yield return null;
                }
                fallingStone.enabled=false;
                // '!Fighting'일 때 이후 단계를 실행하지 않고 코루틴을 끝낸다.
                if(!Fighting)yield break;
                earlySolved=Mathf.Abs(aim-ApparatusContact.x)<1.0f;
                stage.GuardianImpulse(1,1,spot);
                // 이 대기 단계가 끝나야 코루틴의 다음 처리를 진행한다.
                yield return new WaitForSeconds(.28f);
            }
            // '!Fighting'일 때 이후 단계를 실행하지 않고 코루틴을 끝낸다.
            if(!Fighting)yield break;
            EarlyTrialOpen=QuarryLocked=false;
            // 'quarrySight'이 성립할 때 이 분기의 처리를 실행한다.
            if(quarrySight)quarrySight.enabled=false;
            SetApparatus(earlySolved?2:0);
#if UNITY_EDITOR || CAMPAIGN_PLAYER_QA
            Debug.Log($"EARLY COUNTER RESULT chapter={chapter} success={earlySolved} time={Time.time:F2}");
#endif
            // 'earlySolved'이 성립할 때 이 분기의 처리를 실행한다.
            if(earlySolved)
            {
                CompleteGuardianCounter(chapter==1?330:chapter==2?0:380,chapter==2?6f:5f);
            }
        }

        // 낙석이 향할 목표를 먼저 보여주어 회피하거나 반격을 준비할 수 있게 한다.
        private void ShowQuarryAim(float x)
        {
            // '!quarrySight'이 성립할 때 이 분기의 처리를 실행한다.
            if(!quarrySight)
            {
                quarrySight=new GameObject("Falling stone shadow").AddComponent<SpriteRenderer>();
                quarrySight.transform.SetParent(transform,false);
                quarrySight.sortingOrder=4;
                // 화면 표현 처리에 사용할 quarrySight.sprite의 상태를 갱신한다.
                quarrySight.sprite=CampaignHazard.Raster(".....+++++.....","..+++#####+++..",
                    ".+###########+.","..+++#####+++..",".....+++++.....");
                // 화면 표현 처리에 사용할 quarrySight.transform.localScale의 상태를 갱신한다.
                quarrySight.transform.localScale=new Vector3(1.65f,.65f,1);
            }
            quarrySight.enabled=true;
            // 화면 표현 처리에 사용할 quarrySight.color의 상태를 갱신한다.
            quarrySight.color=Mathf.Abs(x-ApparatusContact.x)<1f?new Color(.98f,.76f,.33f,.8f):new Color(.37f,.29f,.34f,.8f);
            // 위치 또는 방향 처리에 사용할 quarrySight.transform.position의 상태를 갱신한다.
            quarrySight.transform.position=new Vector2(x,transform.position.y+.12f);
        }

        // 타격으로 금이 간 낙석 발판을 깨뜨릴 수 있는 조건을 검사한다.
        private void StrikeQuarryFooting(bool stomp)
        {
            // '!stomp || !EarlyTrialOpen || QuarryLocked || !Fighting'일 때 뒤쪽 갱신을 건너뛰고 현재 호출을 끝낸다.
            if(!stomp || !EarlyTrialOpen || QuarryLocked || !Fighting)return;
            Vector2 gap=stage.Body.position-ApparatusContact;
            // 'Mathf.Abs(gap.x)>.90f || Mathf.Abs(gap.y)>.60f'일 때 뒤쪽 갱신을 건너뛰고 현재 호출을 끝낸다.
            if(Mathf.Abs(gap.x)>.90f || Mathf.Abs(gap.y)>.60f)return;
            earlySolved=true;
#if UNITY_EDITOR || CAMPAIGN_PLAYER_QA
            Debug.Log($"QUARRY STOMP foot={stage.Body.position} slab={ApparatusContact}");
#endif
        }

        // 화로 연결관을 무기 공격으로 끊어 반격할 수 있는지 검사한다.
        private bool TryBreakFurnaceLine(Bounds strike,Vector2 source)
        {
            // '!EarlyTrialOpen || earlySolved || stage.chapter!=3'에 해당하면 기능이 성립할 조건이 아니므로 곧바로 실패로 끝낸다.
            if(!EarlyTrialOpen || earlySolved || stage.chapter!=3)return false;
            var joint=new Bounds(ApparatusContact,new Vector3(1.03f,1.08f,1));
            // '!joint.Intersects(strike) || Physics2D.Linecast(source,ApparatusContact,walls).collider'에 해당하면 기능이 성립할 조건이 아니므로 곧바로 실패로 끝낸다.
            if(!joint.Intersects(strike) || Physics2D.Linecast(source,ApparatusContact,walls).collider)return false;
            earlySolved=true;
            return true;
        }

        // 현재 공격 박자에 맞는 초반 구역 반격 진행을 갱신한다.
        private Vector2 EarlyCounterBeat(Vector2 origin,float side,out int soundElement)
        {
            // 정령이나 속성 처리에 사용할 soundElement의 상태를 갱신한다.
            soundElement=stage.chapter;
            // 입력과 점프 처리에 사용할 ClimaxJump의 상태를 갱신한다.
            ClimaxJump=false;
            climaxRefuge=origin.x;
            return ApparatusContact;
        }
    }
}
