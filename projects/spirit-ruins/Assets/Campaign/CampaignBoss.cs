// 면접 공부 · 보스전의 진행, 공격 시간, 명중·체력과 보스 격파를 처리한다. 필살기와 반격 장치는 다른 partial 파일을 함께 본다.
// UnityEngine의 타입을 전체 이름 없이 사용한다.
using UnityEngine;

// 프로젝트 타입을 같은 이름의 다른 라이브러리 코드와 구분한다.
namespace SpiritRuins.Campaign
{
    // partial로 나뉜 파일들이 컴파일 시 하나의 클래스로 합쳐진다.
    public sealed partial class CampaignBoss : MonoBehaviour
    {
        public CampaignStage stage;
        public CampaignArenaEntrance entrance;
        private GuardianActor actor;
        // 통로와 장치 관련 상태를 필드에 두어 다음 호출과 프레임에서도 읽는다.
        private SpriteRenderer gatekeeper;
        private float summoningAt = -1;
        private bool releasing;
        // 초기화한 저장 공간을 재사용한다. readonly는 이 필드에 다른 객체를 다시 대입하는 것을 막는다.
        private readonly SpriteRenderer[] trail=new SpriteRenderer[6];
        // 초기화한 저장 공간을 재사용한다. readonly는 이 필드에 다른 객체를 다시 대입하는 것을 막는다.
        private readonly SpriteRenderer[] landingEdges=new SpriteRenderer[2];
        // 초기화한 저장 공간을 재사용한다. readonly는 이 필드에 다른 객체를 다시 대입하는 것을 막는다.
        private readonly Vector2[] path=new Vector2[2];
        // 타이밍 관련 상태를 필드에 두어 다음 호출과 프레임에서도 읽는다.
        private float started, windup, attackTime;
        // 지면과 발 위치 관련 상태를 필드에 두어 다음 호출과 프레임에서도 읽는다.
        private Vector2 lastFoot;
        private bool waterFacingRight;
        private CampaignHazard mouthSpit;
        // 피해와 체력 관련 상태를 필드에 두어 다음 호출과 프레임에서도 읽는다.
        private int directDamage, walls;
        // A phase is health-based. Any successful strike can cross its boundary.
        // 진행 단계 관련 상태를 필드에 두어 다음 호출과 프레임에서도 읽는다.
        private static readonly int[] PhaseHealth = { 0, 2375, 5100, 3050, 3750, 3150, 2650, 1950 };
        // 호출자가 값을 읽는 시점에 오른쪽 식을 계산해 전달한다.
        internal int RoundGuard => PhaseHealth[stage.chapter];
        // 여러 곳에서 기준을 일관되게 적용하도록 고정값에 이름을 붙인다.
        private const float ShadowWidth = 1.15f;
        // 호출자가 값을 읽는 시점에 오른쪽 식을 계산해 전달한다.
        public GuardianActor Actor => actor;
        // 호출자가 값을 읽는 시점에 오른쪽 식을 계산해 전달한다.
        public int MaxHealth => (stage.chapter == 7 ? 6 : stage.chapter == 1 ? 3 : 4) * RoundGuard;
        // 호출자가 값을 읽는 시점에 오른쪽 식을 계산해 전달한다.
        public int CurrentHealth => Mathf.Max(0, MaxHealth - round * RoundGuard - directDamage);
        // 호출자가 값을 읽는 시점에 오른쪽 식을 계산해 전달한다.
        public int ResolvedRounds => round;
        // 호출자가 값을 읽는 시점에 오른쪽 식을 계산해 전달한다.
        public bool ShowGuardHud => Fighting && !releasing;
#if UNITY_EDITOR || CAMPAIGN_PLAYER_QA
        // 호출자가 값을 읽는 시점에 오른쪽 식을 계산해 전달한다.
        internal int CompletedRounds => round;
        // 외부에서는 읽을 수 있고 쓰기는 내부에서만 하도록 상태 변경 위치를 제한한다.
        internal CampaignHazard PerchWarning {get;private set;}
        // 외부에서는 읽을 수 있고 쓰기는 내부에서만 하도록 상태 변경 위치를 제한한다.
        internal Vector2 MarkedPerch {get;private set;}
        // 호출자가 값을 읽는 시점에 오른쪽 식을 계산해 전달한다.
        internal bool TakeLowRefuge => stage.chapter==7 && AttackElement==3 && followupRefuge.HasValue;
        internal float RefugeX(float playerX)
        {
            // Both split cinders die inside the far ledges. Stay there instead of crossing their paths.
            // 'stage.chapter==3 && followupRefuge.HasValue'이 성립할 때 이 분기의 처리를 실행한다.
            if(stage.chapter==3 && followupRefuge.HasValue)return Center+(playerX<Center?-5.65f:5.65f);
            // 'followupRefuge.HasValue'이 성립할 때 이 분기의 처리를 실행한다.
            if(followupRefuge.HasValue)return followupRefuge.Value;
            // 하나의 상태나 종류에 따라 여러 동작 중 현재 경우를 고른다.
            switch(AttackElement)
            {
                case 4: return SafeDiveX(playerX);
                case 5: return Center+shadowRefuge;
                case 6: return Center;
                default: return Center+(playerX<Center?-5.15f:5.15f);
            }
        }
        internal float SafeDiveX(float playerX)
        {
            bool right=path[1].x>path[0].x;
            float limb=actor.ContactOffset(4,right,1).x;
            // 판정 크기 계산에 쓸 중간값이나 참조를 현재 호출에 보관한다.
            float half=actor.ContactSize(4).x*.5f;
            float left=Mathf.Min(path[0].x,path[1].x)+limb-half-.85f;
            float edge=Mathf.Max(path[0].x,path[1].x)+limb+half+.85f;
            // 'playerX<left || playerX>edge'이 성립할 때 이 분기의 처리를 실행한다.
            if(playerX<left || playerX>edge)return playerX;
            return playerX-left<edge-playerX?left:edge;
        }
#endif
        // 호출자가 값을 읽는 시점에 오른쪽 식을 계산해 전달한다.
        public bool Attacking => Fighting && Time.time>=started+windup && Time.time<started+windup+attackTime;
        private static readonly int[] CrownOrder = { 1, 4, 2, 3, 5, 6 };
        // 초기화한 저장 공간을 재사용한다. readonly는 이 필드에 다른 객체를 다시 대입하는 것을 막는다.
        private static readonly Color[] Colors = { Color.white, new Color(.76f,.62f,.35f), Color.cyan, new Color(1,.37f,.16f), new Color(.6f,1,.75f), new Color(.74f,.45f,1), new Color(1,.92f,.4f) };
        private int round, patternRound;
        private int patternSequence;
        private float shadowRefuge;
        private float opensAt, closesAt;
        private bool engaged;
        // 호출자가 값을 읽는 시점에 오른쪽 식을 계산해 전달한다.
        public int AttackElement => stage.chapter==7 ? CrownOrder[Mathf.Min(patternRound,5)] : stage.chapter;
        // 호출자가 값을 읽는 시점에 오른쪽 식을 계산해 전달한다.
        public bool Window => engaged && !ClimaxActive && Time.time>=opensAt && Time.time<closesAt;
        // 호출자가 값을 읽는 시점에 오른쪽 식을 계산해 전달한다.
        private float Center => transform.position.x;
        // 호출자가 값을 읽는 시점에 오른쪽 식을 계산해 전달한다.
        public bool Fighting => engaged && !Defeated;
        // 외부에서는 읽을 수 있고 쓰기는 내부에서만 하도록 상태 변경 위치를 제한한다.
        internal bool KeeperFreed {get;private set;}
        // 호출자가 값을 읽는 시점에 오른쪽 식을 계산해 전달한다.
        internal bool ReturningHeart => stage.chapter == 7 && (releasing || Defeated);
        // 대상 관련 상태를 필드에 두어 다음 호출과 프레임에서도 읽는다.
        private static readonly string[] BossFlags = { "boss0", "boss1", "boss2", "boss3", "boss4", "boss5", "boss6", "boss7" };
        // 호출자가 값을 읽는 시점에 오른쪽 식을 계산해 전달한다.
        public bool Defeated => stage.Record != null && stage.Record.flags.Contains(BossFlags[stage.chapter]);
        // 경기장의 보스 상태와 공격 표현에 필요한 참조를 준비한다.
        private void Start()
        {
            // 벽과 장애물 처리에 사용할 walls의 상태를 갱신한다.
            walls=LayerMask.GetMask("Platform");
            actor=GuardianActor.Create(stage,transform);
            // 개수나 순서, 인덱스가 필요한 처리이므로 지정한 범위에서 반복한다.
            for(int i=0;i<trail.Length;i++)
            {
                trail[i]=new GameObject("Lunge warning").AddComponent<SpriteRenderer>();
                trail[i].transform.SetParent(transform,false);
                // 화면 표현 처리에 사용할 trail[i].sprite의 상태를 갱신한다.
                trail[i].sprite=CampaignHazard.PathArrow;
                trail[i].sortingOrder=8;
            }
            // 개수나 순서, 인덱스가 필요한 처리이므로 지정한 범위에서 반복한다.
            for(int i=0;i<landingEdges.Length;i++)
            {
                var edge=new GameObject("Impact boundary").AddComponent<SpriteRenderer>();
                edge.transform.SetParent(transform,false);
                // 화면 표현 처리에 사용할 edge.sprite의 상태를 갱신한다.
                edge.sprite=CampaignHazard.ImpactEdge;
                edge.sortingOrder=8;
                // 화면 표현 처리에 사용할 edge.transform.localScale의 상태를 갱신한다.
                edge.transform.localScale=Vector3.one*.29f;
                edge.flipX=i==1;
                landingEdges[i]=edge;
            }
            // 'stage.chapter==7'이 성립할 때 이 분기의 처리를 실행한다.
            if(stage.chapter==7)
            {
                BuildAltarCatch();
                // 통로와 장치 처리에 사용할 gatekeeper의 상태를 갱신한다.
                gatekeeper=new GameObject("Gatekeeper at the altar").AddComponent<SpriteRenderer>();
                gatekeeper.transform.SetParent(transform,false);
                // 통로와 장치 처리에 사용할 gatekeeper.sortingOrder의 상태를 갱신한다.
                gatekeeper.sortingOrder=3;
            }
            ResetFight();
        }
        // 재시도에서 이전 공격과 상태가 남지 않게 전투를 초기화한다.
        public void ResetFight()
        {
            StopAllCoroutines();
            // 'mouthSpit'이 성립할 때 이 분기의 처리를 실행한다.
            if(mouthSpit){Destroy(mouthSpit.gameObject);mouthSpit=null;}
            ResetCasterShot();
            ResetPhysicalAttack();
            ResetKingMouth();
            ResetClimax();
            // 'entrance'이 성립할 때 이 분기의 처리를 실행한다.
            if(entrance)entrance.ResetEntrance();
            releasing=false;
            KeeperFreed=false;
            round=stage.chapter==7 ? (Mathf.Min(round,5)/2)*2 : 0;
            patternRound=round;
            patternSequence=0;
            summoningAt=-1;
            // 'gatekeeper'이 성립할 때 이 분기의 처리를 실행한다.
            if(gatekeeper)
            {
                // 통로와 장치 처리에 사용할 gatekeeper.enabled의 상태를 갱신한다.
                gatekeeper.enabled=!Defeated;
                // 통로와 장치 처리에 사용할 gatekeeper.sprite의 상태를 갱신한다.
                gatekeeper.sprite=stage.keeperForm;
                // 통로와 장치 처리에 사용할 gatekeeper.transform.localPosition의 상태를 갱신한다.
                gatekeeper.transform.localPosition=new Vector2(2,.10f);
                // 통로와 장치 처리에 사용할 gatekeeper.color의 상태를 갱신한다.
                gatekeeper.color=new Color(.70f,.86f,1,.9f);
            }
            engaged=false;
            // 피해와 체력 처리에 사용할 directDamage의 상태를 갱신한다.
            directDamage=0;
            // 'actor'이 성립할 때 이 분기의 처리를 실행한다.
            if (actor)
            {
                actor.SetContact(AttackElement,false);
                actor.Show(!Defeated && stage.chapter!=7);
                actor.SetResonance(Color.white,0);
                actor.Move((Vector2)transform.position+Vector2.right*2,false,GuardianActor.Pose.Idle);
            }
            // 현재 후보와 결과를 구분해서 처리하기 위해 컬렉션을 하나씩 순회한다.
            foreach(var tick in trail)if(tick)tick.enabled=false;
            // 현재 후보와 결과를 구분해서 처리하기 위해 컬렉션을 하나씩 순회한다.
            foreach(var edge in landingEdges)if(edge)edge.enabled=false;

        }

        // 현재 보스와 전투 상태를 보고 다음 공격의 시점과 판정을 준비한다.
        private void BeginPattern()
        {
            patternRound=Mathf.Min(patternRound+1,round);
            patternSequence++;
            float x=Center, y=transform.position.y;
            float side=patternSequence%2==1?1:-1;
            Vector2 origin=new Vector2(x,y);
            started=Time.time;
            // 지면과 발 위치 처리에 사용할 lastFoot의 상태를 갱신한다.
            lastFoot=actor.Foot;
            bool escalated=patternRound>0;
            windup=escalated?1.00f:1.22f;
            // 'AttackElement==4 || AttackElement==5'이 성립할 때 이 분기의 처리를 실행한다.
            if(AttackElement==4 || AttackElement==5)windup+=.23f;
            stage.WarnOfGuardianAttack(windup);
            // 타이밍 처리에 사용할 attackTime의 상태를 갱신한다.
            attackTime=AttackElement==4?.85f:1.65f;
            opensAt=started+windup+attackTime+.30f;
            closesAt=opensAt+(escalated?1.90f:2.40f);
            // 하나의 상태나 종류에 따라 여러 동작 중 현재 경우를 고른다.
            switch(stage.chapter)
            {
                case 1:
                    path[0]=origin+new Vector2(0,2.15f);
                    path[1]=origin;
                    break;
                case 2:
                    // Give the extended head room to fire toward the player, even when
                    // the hero was standing inside the coiled body at the last opening.
                    float bank=-3.8f*side;
                    // 'Mathf.Abs(stage.Body.position.x-(Center+bank))<4.1f'이 성립할 때 이 분기의 처리를 실행한다.
                    if(Mathf.Abs(stage.Body.position.x-(Center+bank))<4.1f)
                        bank=stage.Body.position.x<Center?3.8f:-3.8f;
                    path[0]=path[1]=origin+Vector2.right*bank;
                    waterFacingRight=stage.Body.position.x>=path[0].x;
                    Vector2 source=path[0]+actor.WaterFiringOffset(waterFacingRight);
                    Vector2 aim=stage.Body.position+Vector2.up*.45f-source;
                    // 위치 또는 방향 계산에 쓸 중간값이나 참조를 현재 호출에 보관한다.
                    Vector2 direction=aim.sqrMagnitude>.01f?aim.normalized:Vector2.down;
                    float reach=Mathf.Min(aim.magnitude+1.2f,15f);
                    mouthSpit=CampaignHazard.Spawn(this,source,new Vector2(.78f,.55f),direction*8f,
                        windup,reach/8f,Colors[2],2,true);
                    mouthSpit.PositionAtSocket(actor.WaterMouth,false);
                    break;
                case 3:
                    // Reserve the last body width on either edge. The fist still
                    // sweeps the refuge, but the trailing body can finish in view.
                    path[0]=origin+Vector2.right*4.25f*side;
                    path[1]=origin+Vector2.left*3.9f*side;
                    break;
                case 4:
                    path[0]=origin+new Vector2(-3.8f*side,1.85f);
                    path[1]=origin+new Vector2(.2f*side,.04f);
                    break;
                case 5:
                case 6:
                    BeginCasterPattern(origin,side);
                    break;
                case 7:
                    BeginKingPattern(origin,side);
                    break;
            }
            // 타이밍 계산에 쓸 중간값이나 참조를 현재 호출에 보관한다.
            float contactDelay=AttackElement==1?attackTime*.23f:AttackElement==3?attackTime*.09f:0;
            // 여러 프레임에 걸쳐 순서대로 할 처리를 시작한다.
            StartCoroutine(StrikeSound(AttackElement,windup+contactDelay));
            // 'AttackElement==1 || AttackElement==3'이 성립할 때 이 분기의 처리를 실행한다.
            if(AttackElement==1 || AttackElement==3)
                // 여러 프레임에 걸쳐 순서대로 할 처리를 시작한다.
                StartCoroutine(StrikeCamera(AttackElement,path[1],windup+attackTime*(AttackElement==1?.23f:.82f)));
            // 'stage.chapter==2'이 성립할 때 이 분기의 처리를 실행한다.
            if(stage.chapter==2)
            {
                ScheduleWaterCurrent(origin,escalated);
                return;
            }
            // 'stage.chapter==7'이 성립할 때 이 분기의 처리를 실행한다.
            if(stage.chapter==7)
            {
                ScheduleKingAftermath(origin,side);
                return;
            }
            // 'stage.chapter==5'이 성립할 때 이 분기의 처리를 실행한다.
            if(stage.chapter==5) SpreadShadowPillars(origin,escalated);
            else BeginPhysicalAttack();
            // 'stage.chapter>=3 && stage.chapter<=4 && patternSequence%2==1'이 성립할 때 이 분기의 처리를 실행한다.
            if(stage.chapter>=3 && stage.chapter<=4 && patternSequence%2==1)
            {
                // Alternate the targeted volley with the room sweep so their escape routes cannot conflict.
                followupRefuge=null;
                followupWindupStart=followupWindupEnd=0;
                // 여러 프레임에 걸쳐 순서대로 할 처리를 시작한다.
                StartCoroutine(FlushPerch());
            }
            else ScheduleAftershock(origin,side);
#if UNITY_EDITOR || CAMPAIGN_PLAYER_QA
            Debug.Log($"ARENA TELL chapter={stage.chapter} element={AttackElement} pattern={patternSequence} phase={patternRound}");
#endif
        }

        // 플레이어 아래로 레이를 쏘아 파도의 층을 정하고, 그 높이에서 움직일 파도 코루틴을 예약한다.
        private void ScheduleWaterCurrent(Vector2 origin,bool escalated)
        {
            bool sweep=patternSequence%2==1;
            float left=entrance ? entrance.transform.position.x+.45f : origin.x-8f;
            float right=stage.length-.5f;
            float speed=escalated?8.8f:7.6f;
            float travel=sweep ? (right-left)/speed : Mathf.Max(origin.x-left,right-origin.x)/speed;
            // 타이밍 계산에 쓸 중간값이나 참조를 현재 호출에 보관한다.
            float delay=windup+attackTime;
            float recovery=closesAt-opensAt;
            opensAt=started+delay+AftershockLead+travel+(sweep?.12f:.38f);
            closesAt=opensAt+recovery;
            // 여러 프레임에 걸쳐 순서대로 할 처리를 시작한다.
            StartCoroutine(WaterCurrent(origin,left,right,speed,delay,sweep));
        }

        // 지연 후 파도 판정이 위치를 바꿔 진행하는 과정을 프레임별로 처리한다.
        private System.Collections.IEnumerator WaterCurrent(Vector2 origin, float left, float right, float speed, float delay, bool sweep)
        {
            // 이 대기 단계가 끝나야 코루틴의 다음 처리를 진행한다.
            yield return new WaitForSeconds(delay);
            // '!Fighting || releasing || ClimaxActive'일 때 이후 단계를 실행하지 않고 코루틴을 끝낸다.
            if (!Fighting || releasing || ClimaxActive) yield break;
            // Sample the surface under the player's feet once, including one-way shelves.
            Vector2 rayStart = stage.HeroCollider.bounds.center;
            // 현재 위치와 판정 모양을 바탕으로 공간을 검사한 결과를 보관한다.
            RaycastHit2D groundHit = Physics2D.Raycast(rayStart, Vector2.down, 20f, walls);
            // 지면과 발 위치 계산에 쓸 중간값이나 참조를 현재 호출에 보관한다.
            float groundY = groundHit.collider ? groundHit.point.y : origin.y;
            float waveY = groundY + 0.5f;
            stage.WarnOfGuardianAttack(AftershockLead);
            void Wave(float from,float to,float beat)
            {
                var area=CampaignHazard.Spawn(this,new Vector2(from, waveY),new Vector2(sweep?1.65f:1.2f,.86f),
                    Vector2.right*(Mathf.Sign(to-from)*speed),AftershockLead+beat,Mathf.Abs(to-from)/speed,
                    Colors[2],2,true,beat);
#if UNITY_EDITOR || CAMPAIGN_PLAYER_QA
                // 정령이나 속성 처리에 사용할 area.ArenaElement의 상태를 갱신한다.
                area.ArenaElement=2;
                Debug.Log($"WATER CURRENT from={from:F2} to={to:F2} tier={waveY:F2} player={stage.Body.position} sweep={sweep}");
#endif
            }
            Wave(left,sweep?right:origin.x,0);
            // '!sweep'이 성립할 때 이 분기의 처리를 실행한다.
            if(!sweep)Wave(right,origin.x,.26f);
            // 이 대기 단계가 끝나야 코루틴의 다음 처리를 진행한다.
            yield return new WaitForSeconds(AftershockLead);
            // 'Fighting && !releasing'이 성립할 때 이 분기의 처리를 실행한다.
            if(Fighting && !releasing)stage.PlayGuardianStrike(2,.7f);
        }

        // 여러 프레임에 걸쳐 단계를 진행할 수 있도록 코루틴으로 처리한다.
        private System.Collections.IEnumerator FlushPerch()
        {
            // Watch the end of the main attack. Players already crossing the arena get the usual opening.
            // 이 대기 단계가 끝나야 코루틴의 다음 처리를 진행한다.
            yield return new WaitForSeconds(windup);
            Vector2 perch=stage.Body.position;
            // 타이밍 계산에 쓸 중간값이나 참조를 현재 호출에 보관한다.
            float observedUntil=Time.time+.78f;
            // 조건이 유지되는 동안 반복하고 조건이 끝나면 다음 단계로 넘어간다.
            while(Time.time<observedUntil)
            {
                // '!Fighting || releasing || ClimaxActive || (stage.Body.position-perch).sqrMagnitude>1f'이 성립할 때 이 분기의 처리를 실행한다.
                if(!Fighting || releasing || ClimaxActive || (stage.Body.position-perch).sqrMagnitude>1f)
                    // 코루틴의 남은 단계를 건너뛰고 종료한다.
                    yield break;
                // 현재 진행 상태를 유지하고 다음 프레임에 이 지점 이후를 실행한다.
                yield return null;
            }
            // '!Fighting || releasing || ClimaxActive'일 때 이후 단계를 실행하지 않고 코루틴을 끝낸다.
            if(!Fighting || releasing || ClimaxActive)yield break;
            // 대상 계산에 쓸 중간값이나 참조를 현재 호출에 보관한다.
            Vector2 target=stage.Body.position+Vector2.up*.48f;
            float warning=patternRound==0?.98f:.78f;
            // 공격 계산에 쓸 중간값이나 참조를 현재 호출에 보관한다.
            var attack=QueuePerchShot(target,warning);
#if UNITY_EDITOR || CAMPAIGN_PLAYER_QA
            PerchWarning=attack;
            MarkedPerch=target;
            // 정령이나 속성 처리에 사용할 attack.ArenaElement의 상태를 갱신한다.
            attack.ArenaElement=stage.chapter;
            Debug.Log($"PERCH ATTACK chapter={stage.chapter} x={target.x:F1} y={target.y:F1}");
#endif
        }

        // 예약한 공격 시점에 소리를 맞춘다.
        private System.Collections.IEnumerator StrikeSound(int element,float delay)
        {
            // 이 대기 단계가 끝나야 코루틴의 다음 처리를 진행한다.
            yield return new WaitForSeconds(delay);
            // 'Fighting && !releasing'이 성립할 때 이 분기의 처리를 실행한다.
            if(Fighting && !releasing)stage.PlayGuardianStrike(element,1f);
        }

        // 예약한 타이밍에 화면 피드백을 맞춘다.
        private System.Collections.IEnumerator StrikeCamera(int element,Vector2 landing,float delay)
        {
            // 이 대기 단계가 끝나야 코루틴의 다음 처리를 진행한다.
            yield return new WaitForSeconds(delay);
            // 'Fighting'이 성립할 때 이 분기의 처리를 실행한다.
            if(Fighting)stage.GuardianImpulse(element,-1,landing);
        }

        // 그림자 기둥의 위치와 시각을 나누어 여러 공격 구간을 만든다.
        private void SpreadShadowPillars(Vector2 origin,bool escalated)
        {
            void Pillar(float x,float height,float width,float beat,float duration)
            {
                var area=CampaignHazard.Spawn(this,origin+new Vector2(x,height*.5f),new Vector2(width,height),
                    Vector2.zero,windup+beat,duration,Colors[5],5,true,beat);
#if UNITY_EDITOR || CAMPAIGN_PLAYER_QA
                // 정령이나 속성 처리에 사용할 area.ArenaElement의 상태를 갱신한다.
                area.ArenaElement=5;
#endif
            }
            // 개수나 순서, 인덱스가 필요한 처리이므로 지정한 범위에서 반복한다.
            for(int lane=-2;lane<=2;lane++)
                // 'lane*3!=shadowRefuge'이 성립할 때 이 분기의 처리를 실행한다.
                if(lane*3!=shadowRefuge)
                    Pillar(lane*3,2.76f,escalated?2.30f:1.90f,casterImpactDelay+.095f*Mathf.Abs(lane),.62f);
            // 'patternRound>=2'이 성립할 때 이 분기의 처리를 실행한다.
            if(patternRound>=2)Pillar(path[1].x-origin.x,2.4f,1.15f,casterImpactDelay+1.04f,.48f);
        }

        private static GuardianActor.Pose RestFrame(float time)
        {
            return Mathf.Repeat(time,1.46f)<.85f?GuardianActor.Pose.Idle:GuardianActor.Pose.Breathe;
        }

        // 전투 상태와 공격 진행률을 보스의 포즈 및 위치로 표현한다.
        private void AnimateCombatant()
        {
            // 타이밍 계산에 쓸 중간값이나 참조를 현재 호출에 보관한다.
            float elapsed=Time.time-started;
            float t=Mathf.Clamp01((elapsed-windup)/attackTime);
            float side=patternSequence%2==1?1:-1;
            // 정령이나 속성 계산에 쓸 중간값이나 참조를 현재 호출에 보관한다.
            int element=AttackElement;
            bool warning=elapsed<windup;
            // 공격 계산에 쓸 중간값이나 참조를 현재 호출에 보관한다.
            bool attacking=elapsed>=windup && elapsed<windup+attackTime;
            bool lunge=element==1 || element==3 || element==4;
            // 지면과 발 위치 계산에 쓸 중간값이나 참조를 현재 호출에 보관한다.
            Vector2 foot;
            // 화면 표현 계산에 쓸 중간값이나 참조를 현재 호출에 보관한다.
            GuardianActor.Pose pose;
            // 판정 크기 계산에 쓸 중간값이나 참조를 현재 호출에 보관한다.
            float height=1;
            // 접촉이나 명중 계산에 쓸 중간값이나 참조를 현재 호출에 보관한다.
            bool contact=false;
            bool right=stage.chapter==2 ? waterFacingRight : element==2 || element==6 || path[1].x>path[0].x;
            // 'warning'이 성립할 때 이 분기의 처리를 실행한다.
            if(warning)
            {
                float anticipation=Mathf.Clamp01(elapsed/windup);
                // 지면과 발 위치 처리에 사용할 foot의 상태를 갱신한다.
                foot=Vector2.Lerp(lastFoot,path[0],Mathf.SmoothStep(0,1,anticipation/.78f));
                // 화면 표현 처리에 사용할 pose의 상태를 갱신한다.
                pose=anticipation<.56f?GuardianActor.Pose.Windup:GuardianActor.Pose.Coil;
                // 판정 크기 처리에 사용할 height의 상태를 갱신한다.
                height=1-.055f*Mathf.Sin(Mathf.PI*anticipation);
            }
            else if(attacking)
            {
                float travel,finish;
                // 하나의 상태나 종류에 따라 여러 동작 중 현재 경우를 고른다.
                switch(element)
                {
                    case 1:
                    case 5:
                        travel=Mathf.Pow(Mathf.Clamp01(t/.23f),1.65f);
                        finish=.37f;
                        // 접촉이나 명중 처리에 사용할 contact의 상태를 갱신한다.
                        contact=element==1 && t>=.10f && t<finish;
                        break;
                    case 3:
                        // The raised fist snaps forward, then the lowered fist
                        // carries the actual charge just below the ledge.
                        travel=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.06f,.82f,t));
                        finish=.82f;
                        // 접촉이나 명중 처리에 사용할 contact의 상태를 갱신한다.
                        contact=t>=.09f && t<finish;
                        break;
                    case 4:
                        travel=Mathf.SmoothStep(0,1,t/.72f);
                        finish=.72f;
                        // 접촉이나 명중 처리에 사용할 contact의 상태를 갱신한다.
                        contact=t<finish;
                        break;
                    default:
                        travel=1;
                        finish=.30f;
                        break;
                }
                // 지면과 발 위치 처리에 사용할 foot의 상태를 갱신한다.
                foot=Vector2.Lerp(path[0],path[1],travel);
                float followAt=element==3?.09f:finish;
                bool lowJaw=element==3 || element==4;
                // 화면 표현 계산에 쓸 중간값이나 참조를 현재 호출에 보관한다.
                var followPose=stage.chapter==7 && !lowJaw?GuardianActor.Pose.Strike:GuardianActor.Pose.Follow;
                // 화면 표현 처리에 사용할 pose의 상태를 갱신한다.
                pose=t<followAt?GuardianActor.Pose.Strike:t<Mathf.Max(.68f,finish+.12f)?followPose:GuardianActor.Pose.Recover;
            }
            else
            {
                // Ranged guardians stay on their bank while recovering.
                float offset;
                // 하나의 상태나 종류에 따라 여러 동작 중 현재 경우를 고른다.
                switch(element)
                {
                    case 2: offset=stage.chapter==2?Center-path[1].x:-5.1f;break;
                    case 3: offset=-1.3f*side;break;
                    case 5: offset=-.30f*side;break;
                    case 6: offset=stage.chapter==7?-5.8f:-4.7f;break;
                    default: offset=0;break;
                }
                Vector2 destination=(Vector2)transform.position+new Vector2(offset,element==4?.32f:0);
                float settle=Mathf.Clamp01((elapsed-windup-attackTime)/(stage.chapter==2?1.75f:.48f));
                // 지면과 발 위치 처리에 사용할 foot의 상태를 갱신한다.
                foot=Vector2.Lerp(path[1],destination,Mathf.SmoothStep(0,1,settle));
                // 'stage.chapter==2 && settle<1'이 성립할 때 이 분기의 처리를 실행한다.
                if(stage.chapter==2 && settle<1)
                {
                    right=destination.x>path[1].x;
                    // 지면과 발 위치 처리에 사용할 foot.y의 상태를 갱신한다.
                    foot.y+=.13f*Mathf.Sin(settle*Mathf.PI*4)*Mathf.Sin(settle*Mathf.PI);
                }
                // 'element==4||element==6'이 성립할 때 이 분기의 처리를 실행한다.
                if(element==4||element==6)foot.y+=.09f*Mathf.Sin(elapsed*3)*settle;
                // After the swing the guardian stays folded over for the whole opening.
                // Keeping its facing fixed also leaves the player room to pass behind it.
                // 화면 표현 처리에 사용할 pose의 상태를 갱신한다.
                pose=stage.chapter==7?GuardianActor.Pose.Follow:GuardianActor.Pose.Recover;
                float stagger = Mathf.SmoothStep(0,1,(Time.time-opensAt+.30f)/.30f);
                float breath = .025f * Mathf.Sin((Time.time-opensAt)*3.8f);
                // 판정 크기 처리에 사용할 height의 상태를 갱신한다.
                height=Mathf.Lerp(1,(stage.chapter==7?.69f:.78f)+breath,stagger);
                // 'followupWindupStart>0 && Time.time>=followupWindupStart && Time.time<opensAt'이 성립할 때 이 분기의 처리를 실행한다.
                if(followupWindupStart>0 && Time.time>=followupWindupStart && Time.time<opensAt)
                {
                    float draw=Mathf.InverseLerp(followupWindupStart,followupWindupEnd,Time.time);
                    float cast=Mathf.InverseLerp(followupWindupEnd,opensAt,Time.time);
                    // 화면 표현 처리에 사용할 pose의 상태를 갱신한다.
                    pose=draw<.58f?GuardianActor.Pose.Windup:draw<1?GuardianActor.Pose.Coil:
                        cast<.36f?GuardianActor.Pose.Strike:GuardianActor.Pose.Follow;
                    // 판정 크기 처리에 사용할 height의 상태를 갱신한다.
                    height=cast==0?Mathf.Lerp(1,.93f,draw):1+.055f*Mathf.Sin(Mathf.PI*cast);
                }
            }
            PoseCaster(elapsed,t,warning,attacking,ref foot,ref pose,ref height,ref right);
            // 'stage.chapter==7 && !ClimaxActive'이 성립할 때 이 분기의 처리를 실행한다.
            if(stage.chapter==7 && !ClimaxActive)PoseKingPattern(t,warning,attacking,ref foot,ref right,ref pose,ref height);
            PosePhysicalAttack(ref pose,ref right);
            PerformClimax(ref foot,ref pose,ref height,ref right);
            actor.Move(foot,right,pose,height);
            UpdatePhysicalAttack();
            UpdateCasterShot(warning);
            // 'stage.chapter==7'이 성립할 때 이 분기의 처리를 실행한다.
            if(stage.chapter==7)UpdateKingMouth();
            // 'mouthSpit'이 성립할 때 이 분기의 처리를 실행한다.
            if(mouthSpit)
            {
                mouthSpit.PositionAtSocket(actor.WaterMouth,!warning);
                // '!warning'이 성립할 때 이 분기의 처리를 실행한다.
                if(!warning)mouthSpit=null;
            }
            actor.SetContact(element,contact);
            // 'stage.chapter==7'이 성립할 때 이 분기의 처리를 실행한다.
            if(stage.chapter==7)
            {
                float light=Window?.70f+.10f*Mathf.Sin((Time.time-opensAt)*3.8f):
                    warning?Mathf.SmoothStep(.15f,1,elapsed/windup):
                    Mathf.SmoothStep(1,.28f,Mathf.InverseLerp(.12f,1,t));
                // 'ClimaxActive'이 성립할 때 이 분기의 처리를 실행한다.
                if(ClimaxActive)
                {
                    float charge=Mathf.InverseLerp(followupWindupStart,followupWindupEnd,Time.time);
                    float release=Mathf.InverseLerp(followupWindupEnd,opensAt,Time.time);
                    light=release>0?Mathf.Lerp(1,.30f,release):Mathf.Lerp(.30f,1,charge);
                }
                actor.SetResonance(Colors[ClimaxActive?climaxElement:element],light);
            }
            // 개수나 순서, 인덱스가 필요한 처리이므로 지정한 범위에서 반복한다.
            for(int i=0;i<trail.Length;i++)
            {
                var mark=trail[i];
                mark.enabled=warning && lunge;
                // '!mark.enabled'에 해당하는 후보를 제외하고 다음 후보로 간다.
                if(!mark.enabled)continue;
                float fraction=(i+.5f)/trail.Length;
                // 위치 또는 방향 처리에 사용할 mark.transform.position의 상태를 갱신한다.
                mark.transform.position=Vector2.Lerp(path[0],path[1],fraction)+actor.ContactOffset(element,right,1);
                // 위치 또는 방향 계산에 쓸 중간값이나 참조를 현재 호출에 보관한다.
                Vector2 direction=path[1]-path[0];
                mark.transform.rotation=Quaternion.Euler(0,0,Mathf.Atan2(direction.y,direction.x)*Mathf.Rad2Deg);
                // 화면 표현 처리에 사용할 mark.transform.localScale의 상태를 갱신한다.
                mark.transform.localScale=Vector3.one*(element==1?.24f:.34f);
                // 화면 표현 처리에 사용할 mark.color의 상태를 갱신한다.
                mark.color=Color.Lerp(Colors[element],Color.white,.45f+.55f*Mathf.PingPong(elapsed*4-fraction,1));
            }
            // Bracket the same landing footprint the attack uses, including the king's larger limbs.
            // 개수나 순서, 인덱스가 필요한 처리이므로 지정한 범위에서 반복한다.
            for(int i=0;i<landingEdges.Length;i++)
            {
                var edge=landingEdges[i];
                edge.enabled=warning && (element==1 || element==4 || element==5);
                // '!edge.enabled'에 해당하는 후보를 제외하고 다음 후보로 간다.
                if(!edge.enabled)continue;
                bool shadow=element==5;
                float center=shadow?path[0].x:path[1].x+actor.ContactOffset(element,right,1).x;
                // 판정 크기 계산에 쓸 중간값이나 참조를 현재 호출에 보관한다.
                float width=shadow?ShadowWidth:actor.ContactSize(element).x;
                float edgeX=center+(i==0?-1:1)*(width*.5f-.09f);
                // 위치 또는 방향 처리에 사용할 edge.transform.position의 상태를 갱신한다.
                edge.transform.position=new Vector2(edgeX,transform.position.y+.17f);
                // 화면 표현 처리에 사용할 edge.color의 상태를 갱신한다.
                edge.color=Color.Lerp(Colors[element],Color.white,.78f);
            }
        }

        // 경기장 입장, 현재 패턴 종료, 다음 공격과 필살기 조건을 갱신한다.
        private void Update()
        {
            // 'Time.timeScale<=0 || stage.Record==null || Defeated || releasing || !stage.Body'일 때 뒤쪽 갱신을 건너뛰고 현재 호출을 끝낸다.
            if(Time.timeScale<=0 || stage.Record==null || Defeated || releasing || !stage.Body)return;
            // 'engaged && entrance && entrance.PlayerRetreated(stage)'이 성립할 때 이 분기의 처리를 실행한다.
            if(engaged && entrance && entrance.PlayerRetreated(stage))
            {
                // 현재 후보와 결과를 구분해서 처리하기 위해 컬렉션을 하나씩 순회한다.
                foreach(var shot in GetComponentsInChildren<CampaignHazard>())
                {
                    // GameObject의 활성 상태를 바꿔 표시와 컴포넌트 동작을 갱신한다.
                    shot.gameObject.SetActive(false);
                    // 역할이 끝난 객체를 이후 갱신과 판정에서 정리한다.
                    Destroy(shot.gameObject);
                }
                round=0;
                ResetFight();
                return;
            }
            // '!engaged'이 성립할 때 이 분기의 처리를 실행한다.
            if(!engaged)
            {
                float triggerX=Center-(stage.chapter==1?5.9f:7f);
                // 'entrance?!entrance.Admit(stage,triggerX):stage.Body.position.x<triggerX'이 성립할 때 이 분기의 처리를 실행한다.
                if(entrance?!entrance.Admit(stage,triggerX):stage.Body.position.x<triggerX)
                {
                    Vector2 perch=(Vector2)transform.position+Vector2.right*2;
                    // 'entrance && entrance.openAir'이 성립할 때 이 분기의 처리를 실행한다.
                    if(entrance && entrance.openAir)
                    {
                        actor.Show(entrance.Presenting);
                        perch+=Vector2.up*Mathf.Lerp(6,.85f,Mathf.SmoothStep(0,1,entrance.Progress));
                    }
                    actor.Move(perch,false,RestFrame(Time.time));
                    return;
                }
                // 'entrance && entrance.openAir'이 성립할 때 이 분기의 처리를 실행한다.
                if(entrance && entrance.openAir)actor.Show(true);
                // 'gatekeeper && round==0'이 성립할 때 이 분기의 처리를 실행한다.
                if(gatekeeper && round==0)
                {
                    // 'summoningAt<0'이 성립할 때 이 분기의 처리를 실행한다.
                    if(summoningAt<0)summoningAt=Time.time;
                    // 타이밍 계산에 쓸 중간값이나 참조를 현재 호출에 보관한다.
                    float elapsed=Time.time-summoningAt;
                    // 'elapsed<1f'이 성립할 때 이 분기의 처리를 실행한다.
                    if(elapsed<1f)
                    {
                        // 통로와 장치 처리에 사용할 gatekeeper.sprite의 상태를 갱신한다.
                        gatekeeper.sprite=stage.keeperClaim;
                        // 통로와 장치 처리에 사용할 gatekeeper.transform.localPosition의 상태를 갱신한다.
                        gatekeeper.transform.localPosition=new Vector2(2,.10f+elapsed);
                        // 통로와 장치 처리에 사용할 gatekeeper.color의 상태를 갱신한다.
                        gatekeeper.color=new Color(.70f,.86f,1,1-elapsed);
                        stage.status.text="문지기의 원혼이 석룡에 깃든다.";
                        return;
                    }
                }
                // 'gatekeeper'이 성립할 때 이 분기의 처리를 실행한다.
                if(gatekeeper){gatekeeper.enabled=false;actor.Show(true);}
                // 'stage.ShowGuardianVow()'일 때 뒤쪽 갱신을 건너뛰고 현재 호출을 끝낸다.
                if(stage.ShowGuardianVow())return;
                engaged=true;
                BeginPattern();
            }
            // 공격 계산에 쓸 중간값이나 참조를 현재 호출에 보관한다.
            bool nextAttack=Time.time>=closesAt || (round>patternRound && Time.time>=opensAt+.82f);
            // 'nextAttack && !ClimaxActive && Time.time>=climaxRecoverUntil && !TryStartClimax()'이 성립할 때 이 분기의 처리를 실행한다.
            if(nextAttack && !ClimaxActive && Time.time>=climaxRecoverUntil && !TryStartClimax())BeginPattern();
            AnimateCombatant();
            var p=stage.Body.position;
            // 'stage.Motor.IsStomping && actor.WithinStompReach(.24f)'이 성립할 때 이 분기의 처리를 실행한다.
            if(stage.Motor.IsStomping && actor.WithinStompReach(.24f))
            {
                float plateY=actor.StompHeight;
                // 'p.y>plateY-.90f && p.y<plateY+.45f'이 성립할 때 이 분기의 처리를 실행한다.
                if(p.y>plateY-.90f && p.y<plateY+.45f)
                {
                    stage.Bounce();
                    DealDamage(Window?110:80,"찍기",new Vector2(p.x,plateY));
                    return;
                }
            }
        }

        // 맞은 판정이 실제 보스에게 피해를 줄 수 있는 상태인지 확인하고 피해 계산으로 넘긴다.
        public bool ReceiveFieldStrike(int element, Bounds worldHit, Vector2 origin,float multiplier=1,int swingStyle=0)
        {
            // '!Fighting || releasing || stage.Record.ending || !actor || element<0 || element>6'에 해당하면 기능이 성립할 조건이 아니므로 곧바로 실패로 끝낸다.
            if (!Fighting || releasing || stage.Record.ending || !actor || element<0 || element>6) return false;
            // 'TryBreakFurnaceLine(worldHit,origin)'을 충족하면 다른 후보를 검사할 필요 없이 성공을 알린다.
            if(TryBreakFurnaceLine(worldHit,origin))return true;
            // '!actor.HitBy(worldHit,origin,walls)'에 해당하면 기능이 성립할 조건이 아니므로 곧바로 실패로 끝낸다.
            if (!actor.HitBy(worldHit,origin,walls)) return false;
            // 피해와 체력 계산에 쓸 중간값이나 참조를 현재 호출에 보관한다.
            int baseDamage = element == 0 ? 65 : CampaignEnemy.Damage(element,AttackElement);
            // 피해와 체력 계산에 쓸 중간값이나 참조를 현재 호출에 보관한다.
            int damage = Mathf.Max(1,Mathf.RoundToInt(baseDamage * multiplier * (Window ? 1f : .72f)));
            string kind = element == 0 ? "근접" : element == CampaignEnemy.WeaknessOf(AttackElement) ? "약점" :
                baseDamage == 75 ? "저항" : "명중";
            DealDamage(damage,kind,worldHit.ClosestPoint(actor.VisualBounds.center),element,swingStyle:swingStyle);
            return true;
        }

        // 체력을 줄이고 숫자·타격 효과를 내보낸다. 남은 체력에 따라 격파로 연결한다.
        private void DealDamage(int amount,string kind,Vector2 contact,int element=-1,bool environment=false,int swingStyle=0)
        {
            int before = CurrentHealth;
            // '!environment'이 성립할 때 이 분기의 처리를 실행한다.
            if (!environment) amount *= CampaignStage.PlayerDamageMultiplier;
            // 피해와 체력 처리에 사용할 directDamage의 상태를 갱신한다.
            directDamage += Mathf.Min(amount,before);
            stage.RefreshGuardianMeter();
            actor.Flash(contact);
            Bounds body = actor.VisualBounds;
            stage.ShowDamage(this, before - CurrentHealth, body.ClosestPoint(contact),
                new Vector2(body.center.x, body.max.y + .16f));
            // '!environment'이 성립할 때 이 분기의 처리를 실행한다.
            if(!environment)stage.PlayWeaponContact(true,element==0?swingStyle:element);
#if UNITY_EDITOR || CAMPAIGN_PLAYER_QA
            // '!environment'이 성립할 때 이 분기의 처리를 실행한다.
            if(!environment)CampaignTrial.CheckSoloHit(stage,element);
            Debug.Log("GUARDIAN HP "+stage.chapter+" "+kind+" "+before+" -> "+CurrentHealth);
#endif
            // 'directDamage<RoundGuard'일 때 뒤쪽 갱신을 건너뛰고 현재 호출을 끝낸다.
            if(directDamage<RoundGuard)return;
            round += directDamage / RoundGuard;
            directDamage %= RoundGuard;
            // 'CurrentHealth>0'일 때 뒤쪽 갱신을 건너뛰고 현재 호출을 끝낸다.
            if(CurrentHealth>0)return;
            DefeatGuardian();
        }

        // 보스 격파 후 남아 있는 공격을 정리하고 구역 또는 최종 전투의 후속 흐름으로 넘긴다.
        private void DefeatGuardian()
        {
            engaged=false;
            StopAllCoroutines();
            ResetKingMouth();
            ResetCasterShot();
            ResetPhysicalAttack();
            ResetEarlyCounter();
            ResetLateCounter();
            ClimaxActive=ClimaxJump=IsAimingRay=false;
            // 'rayMarker'이 성립할 때 이 분기의 처리를 실행한다.
            if(rayMarker)rayMarker.enabled=false;
            followupWindupStart=followupWindupEnd=0;
            releasing=true;
            // 'entrance'이 성립할 때 이 분기의 처리를 실행한다.
            if(entrance)entrance.Open();
            actor.SetContact(AttackElement,false);
            bool crown=stage.chapter==7;
            stage.CommitProgress(()=>
            {
                stage.Record.Flag(BossFlags[stage.chapter]);
                // 'crown'이 성립할 때 이 분기의 처리를 실행한다.
                if(crown)stage.Record.ending=true;
            },()=>
            {
                // 현재 후보와 결과를 구분해서 처리하기 위해 컬렉션을 하나씩 순회한다.
                foreach(var hazard in stage.GetComponentsInChildren<CampaignHazard>()){hazard.gameObject.SetActive(false);Destroy(hazard.gameObject);}
                // 여러 프레임에 걸쳐 순서대로 할 처리를 시작한다.
                StartCoroutine(ReleaseGuardian());
            });
        }

        // 최종 전투에서 심장을 되찾는 연출을 단계별로 재생한다.
        private System.Collections.IEnumerator ReturnHeart()
        {
            var body=stage.Body;
            // 속도 처리에 사용할 body.velocity의 상태를 갱신한다.
            body.velocity=Vector2.zero;
            stage.Motor.enabled=false;
            body.simulated=false;
            float x=body.position.x+(body.position.x<Center?2.45f:-2.45f);
            // 지면과 발 위치 계산에 쓸 중간값이나 참조를 현재 호출에 보관한다.
            Vector2 foot=new Vector2(x,stage.Floor(x));
            // 통로와 장치 처리에 사용할 gatekeeper.enabled의 상태를 갱신한다.
            gatekeeper.enabled=true;
            // 통로와 장치 처리에 사용할 gatekeeper.sprite의 상태를 갱신한다.
            gatekeeper.sprite=stage.keeperForm;
            // 통로와 장치 처리에 사용할 gatekeeper.transform.position의 상태를 갱신한다.
            gatekeeper.transform.position=foot;
            // 통로와 장치 처리에 사용할 gatekeeper.transform.localScale의 상태를 갱신한다.
            gatekeeper.transform.localScale=Vector3.one*1.3f;
            // 통로와 장치 처리에 사용할 gatekeeper.flipX의 상태를 갱신한다.
            gatekeeper.flipX=x<body.position.x;
            // 통로와 장치 처리에 사용할 gatekeeper.sortingOrder의 상태를 갱신한다.
            gatekeeper.sortingOrder=12;
            var iron=Resources.Load<Sprite>("Altar/HeartShackle");
            int split=Mathf.FloorToInt(iron.rect.width*.5f);
            // 화면 표현 계산에 쓸 중간값이나 참조를 현재 호출에 보관한다.
            var leftSprite=CampaignStage.CropEndingSprite(iron,new Rect(0,0,split,iron.rect.height),new Vector2(1,.5f));
            // 화면 표현 계산에 쓸 중간값이나 참조를 현재 호출에 보관한다.
            var rightSprite=CampaignStage.CropEndingSprite(iron,new Rect(split,0,iron.rect.width-split,iron.rect.height),new Vector2(0,.5f));
            SpriteRenderer Piece(string label,Sprite sprite,float size)
            {
                var r=new GameObject(label).AddComponent<SpriteRenderer>();
                r.transform.SetParent(transform,false);
                // 화면 표현 처리에 사용할 r.sprite의 상태를 갱신한다.
                r.sprite=sprite;
                // 화면 표현 처리에 사용할 r.transform.localScale의 상태를 갱신한다.
                r.transform.localScale=Vector3.one*size;
                r.sortingOrder=13;
                return r;
            }
            var left=Piece("Left shackle",leftSprite,.78f);
            var right=Piece("Right shackle",rightSprite,.78f);
            var heart=Piece("Returning heart",Resources.Load<Sprite>("StoryHeart"),.62f);
            Vector2 clasp=foot+Vector2.up*.90f;
            stage.status.text="쇠고리가 갈라진다.";
            // 개수나 순서, 인덱스가 필요한 처리이므로 지정한 범위에서 반복한다.
            for(float elapsed=0;elapsed<3.1f;elapsed+=Time.deltaTime)
            {
                float opening=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.30f,1.04f,elapsed));
                // 위치 또는 방향 처리에 사용할 left.transform.position의 상태를 갱신한다.
                left.transform.position=clasp+new Vector2(-.68f*opening,-.62f*opening*opening);
                // 위치 또는 방향 처리에 사용할 right.transform.position의 상태를 갱신한다.
                right.transform.position=clasp+new Vector2(.68f*opening,-.62f*opening*opening);
                left.transform.rotation=Quaternion.Euler(0,0,35*opening);
                right.transform.rotation=Quaternion.Euler(0,0,-35*opening);
                float travel=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.72f,1.80f,elapsed));
                // 위치 또는 방향 처리에 사용할 heart.transform.position의 상태를 갱신한다.
                heart.transform.position=Vector2.Lerp(clasp,body.position+Vector2.up*.55f,travel)+Vector2.up*(.65f*Mathf.Sin(travel*Mathf.PI));
                heart.enabled=travel<1;
                float away=Mathf.SmoothStep(0,1,Mathf.InverseLerp(1.75f,3.05f,elapsed));
                // 통로와 장치 처리에 사용할 gatekeeper.transform.position의 상태를 갱신한다.
                gatekeeper.transform.position=foot+Vector2.up*(away*.77f);
                // 통로와 장치 처리에 사용할 gatekeeper.color의 상태를 갱신한다.
                gatekeeper.color=new Color(.85f,.96f,1,(1-away)*Mathf.Clamp01(elapsed/.18f));
                // '!KeeperFreed && opening>.96f'이 성립할 때 이 분기의 처리를 실행한다.
                if(!KeeperFreed && opening>.96f)
                {
                    KeeperFreed=true;
                    stage.status.text="문지기  “이제야… 손을 놓는구나.”";
                }
                // 현재 진행 상태를 유지하고 다음 프레임에 이 지점 이후를 실행한다.
                yield return null;
            }
            // 역할이 끝난 객체를 이후 갱신과 판정에서 정리한다.
            Destroy(leftSprite);
            // 역할이 끝난 객체를 이후 갱신과 판정에서 정리한다.
            Destroy(rightSprite);
            // 역할이 끝난 객체를 이후 갱신과 판정에서 정리한다.
            Destroy(left.gameObject);
            // 역할이 끝난 객체를 이후 갱신과 판정에서 정리한다.
            Destroy(right.gameObject);
            // 역할이 끝난 객체를 이후 갱신과 판정에서 정리한다.
            Destroy(heart.gameObject);
            body.simulated=true;
            stage.Motor.enabled=true;
            stage.BeginEnding();
        }

        // 보스를 해방하는 연출을 순서대로 실행한다.
        private System.Collections.IEnumerator ReleaseGuardian()
        {
            Vector2 start=actor.Foot;
            bool right=actor.BodyRenderer.flipX;
            actor.SetContact(AttackElement,false);
            actor.SetResonance(Color.white,0);
            // 현재 후보와 결과를 구분해서 처리하기 위해 컬렉션을 하나씩 순회한다.
            foreach(var tick in trail)tick.enabled=false;
            // 현재 후보와 결과를 구분해서 처리하기 위해 컬렉션을 하나씩 순회한다.
            foreach(var edge in landingEdges)edge.enabled=false;
            // 개수나 순서, 인덱스가 필요한 처리이므로 지정한 범위에서 반복한다.
            for(float t=0;t<.72f;t+=Time.deltaTime)
            {
                float fade=Mathf.InverseLerp(.24f,.72f,t);
                var recoil=stage.chapter==7?GuardianActor.Pose.Strike:GuardianActor.Pose.Follow;
                // 화면 표현 계산에 쓸 중간값이나 참조를 현재 호출에 보관한다.
                GuardianActor.Pose pose=t<.16f?recoil:t<.40f?GuardianActor.Pose.Recover:GuardianActor.Pose.Breathe;
                actor.Move(start+Vector2.up*(fade*.40f),right,pose,1-.09f*fade);
                // 화면 표현 계산에 쓸 중간값이나 참조를 현재 호출에 보관한다.
                Color color=actor.BodyRenderer.color;
                // 화면 표현 처리에 사용할 color.a의 상태를 갱신한다.
                color.a=1-fade;
                // 화면 표현 처리에 사용할 actor.BodyRenderer.color의 상태를 갱신한다.
                actor.BodyRenderer.color=color;
                // 현재 진행 상태를 유지하고 다음 프레임에 이 지점 이후를 실행한다.
                yield return null;
            }
            actor.Show(false);
            // 'stage.chapter==7'이 성립할 때 이 분기의 처리를 실행한다.
            if(stage.chapter==7)StartCoroutine(ReturnHeart());
            else stage.status.text="수호령이 길을 열었다.";
        }
    }
}
