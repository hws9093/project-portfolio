// 면접 공부 · 체력이 25%에 이르렀을 때의 필살기, 예고·공격·회복 사이 시간, 최종 광선의 추적을 담당한다.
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
        // 여러 곳에서 기준을 일관되게 적용하도록 고정값에 이름을 붙인다.
        private const float ClimaxRecoverySeconds = 3f;
        // 여러 곳에서 기준을 일관되게 적용하도록 고정값에 이름을 붙인다.
        private const float AltarRecoverySeconds = 4.5f;
        // 최종 광선 조준 위치가 플레이어를 따라가는 시간이다. 시간이 끝나면 공격 위치가 고정된다.
        private const float RayTrackingSeconds = 1f;
        // 여러 곳에서 기준을 일관되게 적용하도록 고정값에 이름을 붙인다.
        private const float RayAimRange = 5.4f;
        // 여러 곳에서 기준을 일관되게 적용하도록 고정값에 이름을 붙인다.
        private const float AltarHalfWidth = 1.15f;
        private bool climaxUsed;
        // 정령이나 속성 관련 상태를 필드에 두어 다음 호출과 프레임에서도 읽는다.
        private int climaxElement, climaxBeat;
        // 지면과 발 위치 관련 상태를 필드에 두어 다음 호출과 프레임에서도 읽는다.
        private Vector2 windupFoot, landingFoot;
        // 대상 관련 상태를 필드에 두어 다음 호출과 프레임에서도 읽는다.
        private float recoveryStarted, rayTargetX;
        // 접촉이나 명중 관련 상태를 필드에 두어 다음 호출과 프레임에서도 읽는다.
        private bool rayHitsAltar;
        private SpriteRenderer rayMarker, altarCatch;
        // 초기화한 저장 공간을 재사용한다. readonly는 이 필드에 다른 객체를 다시 대입하는 것을 막는다.
        private static readonly Sprite[] CatchFaces=new Sprite[3];

        private void BuildAltarCatch()
        {
            // '!CatchFaces[0]'이 성립할 때 이 분기의 처리를 실행한다.
            if(!CatchFaces[0])
            {
                var sheet=Resources.Load<Texture2D>("GuardianClimax/AltarCatch");
                // 개수나 순서, 인덱스가 필요한 처리이므로 지정한 범위에서 반복한다.
                for(int i=0;i<CatchFaces.Length;i++)
                    CatchFaces[i]=Sprite.Create(sheet,new Rect(0,23*i,108,23),new Vector2(.5f,1),16,0,SpriteMeshType.FullRect);
            }
            altarCatch=new GameObject("Heart shackle foundation").AddComponent<SpriteRenderer>();
            altarCatch.transform.SetParent(transform,false);
            // 위치 또는 방향 처리에 사용할 altarCatch.transform.localPosition의 상태를 갱신한다.
            altarCatch.transform.localPosition=Vector3.up*.025f;
            altarCatch.sortingOrder=2;
            // 화면 표현 처리에 사용할 altarCatch.sprite의 상태를 갱신한다.
            altarCatch.sprite=CatchFaces[0];
        }

        // 외부에서는 읽을 수 있고 쓰기는 내부에서만 하도록 상태 변경 위치를 제한한다.
        internal bool IsAimingRay { get; private set; }
        // 타이밍 관련 상태를 필드에 두어 다음 호출과 프레임에서도 읽는다.
        private float climaxRecoverUntil, climaxRefuge;
        // 외부에서는 읽을 수 있고 쓰기는 내부에서만 하도록 상태 변경 위치를 제한한다.
        internal bool ClimaxActive { get; private set; }
        // 외부에서는 읽을 수 있고 쓰기는 내부에서만 하도록 상태 변경 위치를 제한한다.
        internal bool ClimaxJump { get; private set; }
        internal float ClimaxRefugeX(float playerX) => ClimaxActive ? climaxRefuge : playerX;

        private float counterRecovery;
        private bool counterSucceeded;

        // 현재 필살기 중 반격 성공을 기록하고 대응 처리를 연결한다.
        private void CompleteGuardianCounter(int bonusDamage,float recoverySeconds)
        {
            // 'counterSucceeded || !ClimaxActive || !Fighting'일 때 뒤쪽 갱신을 건너뛰고 현재 호출을 끝낸다.
            if(counterSucceeded || !ClimaxActive || !Fighting)return;
            counterSucceeded=true;
            counterRecovery=recoverySeconds;
            stage.PlayGuardianCounter();
#if UNITY_EDITOR || CAMPAIGN_PLAYER_QA
            CampaignMovieCapture.MarkChapterCounter(stage.chapter);
            Debug.Log($"GUARDIAN COUNTER chapter={stage.chapter} hp={CurrentHealth} damage={Mathf.Min(bonusDamage,CurrentHealth)} recovery={counterRecovery:F2}");
#endif
            // 'bonusDamage>0'이 성립할 때 이 분기의 처리를 실행한다.
            if(bonusDamage>0)DealDamage(bonusDamage,"반격",actor.Heart,environment:true);
        }

        // 새 전투·재시도에서 필살기 진행 표시와 반격 정보를 되돌린다.
        private void ResetClimax()
        {
            ResetEarlyCounter();
            ResetLateCounter();
            counterSucceeded=false;
            counterRecovery=0;
            climaxUsed = ClimaxActive = ClimaxJump = false;
            // 타이밍 처리에 사용할 climaxRecoverUntil의 상태를 갱신한다.
            climaxRecoverUntil = recoveryStarted = 0;
            IsAimingRay=rayHitsAltar=false;
            // 'rayMarker'이 성립할 때 이 분기의 처리를 실행한다.
            if(rayMarker)rayMarker.enabled=false;
            // 'altarCatch'이 성립할 때 이 분기의 처리를 실행한다.
            if(altarCatch)altarCatch.sprite=CatchFaces[0];
        }

        // 최대 체력의 4분의 1 이하이고 이 싸움에서 아직 필살기를 쓰지 않았을 때 한 번 시작한다.
        private bool TryStartClimax()
        {
            // 현재 체력이 최대 체력의 4분의 1보다 큰 동안에는 필살기를 시작하지 않는다.
            if (climaxUsed || CurrentHealth * 4 > MaxHealth) return false;
            // 이번 전투에서 이미 사용함과 현재 진행 중 상태를 동시에 설정한다.
            climaxUsed = ClimaxActive = true;
            // 여러 프레임에 걸쳐 순서대로 할 처리를 시작한다.
            StartCoroutine(ClimaxSequence());
            return true;
        }

        // 공격 단계마다 예고와 피해 시간을 나눈다. 최종 광선은 추적 시간 동안만 플레이어 위치를 갱신한다.
        private IEnumerator ClimaxSequence()
        {
            // 게임 진행 위치 계산에 쓸 중간값이나 참조를 현재 호출에 보관한다.
            int chapter = stage.chapter;
            int count = chapter == 7 ? 4 : 3;
            Vector2 origin = transform.position;
            float side = stage.Body.position.x < Center ? -1 : 1;
            followupRefuge = null;
            // 접촉이나 명중 처리에 사용할 rayHitsAltar의 상태를 갱신한다.
            rayHitsAltar=false;
            // 정령이나 속성 처리에 사용할 climaxElement의 상태를 갱신한다.
            climaxElement = chapter == 7 ? 1 : chapter;
            stage.PlayGuardianClimax(climaxElement, 0, actor.VisualBounds.center);
#if UNITY_EDITOR || CAMPAIGN_PLAYER_QA
            Debug.Log($"CLIMAX START chapter={chapter} time={Time.time:F2} beat=0 hp={CurrentHealth}");
#endif
            // 개수나 순서, 인덱스가 필요한 처리이므로 지정한 범위에서 반복한다.
            for (int beat = 1; beat <= count; beat++)
            {
                climaxBeat=beat;
                // 지면과 발 위치 처리에 사용할 windupFoot의 상태를 갱신한다.
                windupFoot=actor.Foot;
                // 'chapter == 7 && beat == count'이 성립할 때 이 분기의 처리를 실행한다.
                if (chapter == 7 && beat == count)
                {
                    IsAimingRay = true;
                    climaxRefuge = stage.Body.position.x;
                    followupWindupStart = Time.time;
                    // 최종 광선 조준 위치가 플레이어를 따라가는 시간이다. 시간이 끝나면 공격 위치가 고정된다.
                    followupWindupEnd = followupWindupStart + RayTrackingSeconds;

                    // 조건이 유지되는 동안 반복하고 조건이 끝나면 다음 단계로 넘어간다.
                    while (Fighting && Time.time < followupWindupEnd)
                    {
                        // 식별과 필터 계산에 쓸 중간값이나 참조를 현재 호출에 보관한다.
                        float playerX = stage.Body.position.x;
                        // 대상 처리에 사용할 rayTargetX의 상태를 갱신한다.
                        rayTargetX = Mathf.Clamp(playerX, Center - RayAimRange, Center + RayAimRange);
                        UpdateRayMarker(origin);
                        // 현재 진행 상태를 유지하고 다음 프레임에 이 지점 이후를 실행한다.
                        yield return null;
                    }

                    IsAimingRay = false;
                    // 'rayMarker'이 성립할 때 이 분기의 처리를 실행한다.
                    if (rayMarker) rayMarker.enabled = false;
                    // 고정된 조준 위치와 제단 중앙의 수평 차이를 뺀 뒤 절댓값으로 범위를 판단한다.
                    rayHitsAltar = Mathf.Abs(rayTargetX - Center) <= AltarHalfWidth;
#if UNITY_EDITOR || CAMPAIGN_PLAYER_QA
                    Debug.Log($"CROWN LOCK offset={rayTargetX-Center:F2} overload={rayHitsAltar}");
#endif
                    // 지면과 발 위치 처리에 사용할 windupFoot의 상태를 갱신한다.
                    windupFoot=actor.Foot;
                }
                // 'chapter<7 && beat==3'이 성립할 때 이 분기의 처리를 실행한다.
                if(chapter<7 && beat==3)
                {
                    // 'chapter<=3'이 성립할 때 이 분기의 처리를 실행한다.
                    if(chapter<=3)yield return EarlyGuardianTrial(chapter,origin,side);
                    else yield return LateGuardianTrial(chapter,origin,side);
                    // '!Fighting || releasing'일 때 이후 단계를 실행하지 않고 코루틴을 끝낸다.
                    if(!Fighting || releasing)yield break;
                    // 지면과 발 위치 처리에 사용할 windupFoot의 상태를 갱신한다.
                    windupFoot=actor.Foot;
                }
                float lead = beat == 1 ? 1.5f : 1f;
                const float live = .5f;
                // 정령이나 속성 계산에 쓸 중간값이나 참조를 현재 호출에 보관한다.
                int soundElement;
                Vector2 impact;
                // 'chapter<=6 && beat==3 && counterSucceeded'이 성립할 때 이 분기의 처리를 실행한다.
                if(chapter<=6 && beat==3 && counterSucceeded)
                    impact=chapter<=3 ? EarlyCounterBeat(origin,side,out soundElement) : LateCounterBeat(origin,side,lead,live,out soundElement);
                else impact=PrepareClimaxBeat(origin, side, beat, lead, live, out soundElement);
                // 정령이나 속성 처리에 사용할 climaxElement의 상태를 갱신한다.
                climaxElement = soundElement;
                followupWindupStart = Time.time;
                followupWindupEnd = Time.time + lead;
                opensAt = followupWindupEnd + live + .08f;
                closesAt = opensAt + ClimaxRecoverySeconds;
                bool countered=chapter==7 ? beat==4 && rayHitsAltar : beat==3 && counterSucceeded;
                // '!countered || chapter==4 || chapter==5 || chapter==7'이 성립할 때 이 분기의 처리를 실행한다.
                if(!countered || chapter==4 || chapter==5 || chapter==7)stage.WarnOfGuardianAttack(lead);
                // 이 대기 단계가 끝나야 코루틴의 다음 처리를 진행한다.
                yield return new WaitForSeconds(lead);
                // '!Fighting || releasing'일 때 이후 단계를 실행하지 않고 코루틴을 끝낸다.
                if (!Fighting || releasing) yield break;
                stage.PlayGuardianClimax(soundElement, beat, impact,countered);
#if UNITY_EDITOR || CAMPAIGN_PLAYER_QA
                Debug.Log($"CLIMAX BEAT chapter={chapter} time={Time.time:F2} beat={beat} element={soundElement} hp={CurrentHealth}");
#endif
                // 피해와 체력 계산에 쓸 중간값이나 참조를 현재 호출에 보관한다.
                float remainingLive=live;
                // 'chapter==7 && beat==4 && rayHitsAltar'이 성립할 때 이 분기의 처리를 실행한다.
                if(chapter==7 && beat==4 && rayHitsAltar)
                {
                    float flight=(1.45f+actor.SocketOffset(KingJaw[(int)GuardianActor.Pose.Strike],true).y-.22f)/14f;
                    // 이 대기 단계가 끝나야 코루틴의 다음 처리를 진행한다.
                    yield return new WaitForSeconds(flight);
                    // '!Fighting || releasing'일 때 이후 단계를 실행하지 않고 코루틴을 끝낸다.
                    if(!Fighting || releasing)yield break;
                    // 피해와 체력 처리에 사용할 remainingLive의 상태를 갱신한다.
                    remainingLive-=flight;
                    // 화면 표현 처리에 사용할 altarCatch.sprite의 상태를 갱신한다.
                    altarCatch.sprite=CatchFaces[2];
                    DealDamage(450,"제단 역류",actor.Heart,environment:true);
#if UNITY_EDITOR || CAMPAIGN_PLAYER_QA
                    Debug.Log($"CROWN OVERLOAD hp={CurrentHealth} recovery={AltarRecoverySeconds:F2}");
#endif
                    // '!Fighting'일 때 이후 단계를 실행하지 않고 코루틴을 끝낸다.
                    if(!Fighting)yield break;
                }
                // 이 대기 단계가 끝나야 코루틴의 다음 처리를 진행한다.
                yield return new WaitForSeconds(remainingLive);
                // '!Fighting || releasing'일 때 이후 단계를 실행하지 않고 코루틴을 끝낸다.
                if (!Fighting || releasing) yield break;
            }
            ClimaxActive = ClimaxJump = false;
            followupWindupStart = followupWindupEnd = 0;
            // 지면과 발 위치 처리에 사용할 landingFoot의 상태를 갱신한다.
            landingFoot=actor.Foot;
            recoveryStarted=opensAt=Time.time;
            closesAt = climaxRecoverUntil = opensAt + (counterSucceeded?counterRecovery:rayHitsAltar?AltarRecoverySeconds:ClimaxRecoverySeconds);
#if UNITY_EDITOR || CAMPAIGN_PLAYER_QA
            Debug.Log($"CLIMAX RECOVER chapter={chapter} time={Time.time:F2} beat={count} hp={CurrentHealth}");
#endif
        }

        // 확정 전까지 현재 조준 위치를 화면에 표현한다.
        private void UpdateRayMarker(Vector2 origin)
        {
            // '!rayMarker'이 성립할 때 이 분기의 처리를 실행한다.
            if(!rayMarker)
            {
                rayMarker=new GameObject("Heart sight").AddComponent<SpriteRenderer>();
                rayMarker.transform.SetParent(transform,false);
                // 화면 표현 처리에 사용할 rayMarker.sprite의 상태를 갱신한다.
                rayMarker.sprite=CampaignHazard.Raster(".......#.......",".......#.......","....+#####+....","..##...#...##..","##.....#.....##",".......#.......");
                rayMarker.sortingOrder=8;
                // 화면 표현 처리에 사용할 rayMarker.transform.localScale의 상태를 갱신한다.
                rayMarker.transform.localScale=Vector3.one*1.35f/rayMarker.sprite.bounds.size.x;
            }
            rayMarker.enabled=true;
            // 고정된 조준 위치와 제단 중앙의 수평 차이를 뺀 뒤 절댓값으로 범위를 판단한다.
            bool aligned = Mathf.Abs(rayTargetX - Center) <= AltarHalfWidth;
            // 화면 표현 처리에 사용할 altarCatch.sprite의 상태를 갱신한다.
            altarCatch.sprite=CatchFaces[aligned?1:0];
            // 화면 표현 처리에 사용할 rayMarker.color의 상태를 갱신한다.
            rayMarker.color=aligned?new Color(1,.91f,.55f):new Color(1,.47f,.38f,.96f);
            // 위치 또는 방향 처리에 사용할 rayMarker.transform.position의 상태를 갱신한다.
            rayMarker.transform.position=new Vector2(rayTargetX,origin.y+.24f);
        }

        // 현재 필살기 단계에 맞는 보스의 포즈와 움직임을 적용한다.
        private void PerformClimax(ref Vector2 foot,ref GuardianActor.Pose pose,ref float height,ref bool right)
        {
            // '!ClimaxActive'이 성립할 때 이 분기의 처리를 실행한다.
            if(!ClimaxActive)
            {
                // 'recoveryStarted>0 && Time.time<recoveryStarted+.42f'이 성립할 때 이 분기의 처리를 실행한다.
                if(recoveryStarted>0 && Time.time<recoveryStarted+.42f)
                    // 지면과 발 위치 처리에 사용할 foot의 상태를 갱신한다.
                    foot=Vector2.Lerp(landingFoot,foot,Mathf.SmoothStep(0,1,(Time.time-recoveryStarted)/.42f));
                return;
            }
            float draw=Mathf.InverseLerp(followupWindupStart,followupWindupEnd,Time.time);
            // 공격 계산에 쓸 중간값이나 참조를 현재 호출에 보관한다.
            float strike=Mathf.Clamp01((Time.time-followupWindupEnd)/.34f);
            float face=windupFoot.x<=Center?1:-1;
            right=face>0;
            float reach=1f, rise=1.15f;
            // 하나의 상태나 종류에 따라 여러 동작 중 현재 경우를 고른다.
            switch(stage.chapter)
            {
                case 1: reach=.32f;rise=1.45f;break;
                case 2: reach=1.10f;rise=.78f;break;
                case 3: reach=1.85f;rise=.65f;break;
                case 4: reach=2.10f;rise=2.15f;break;
                case 5: reach=.48f;rise=1.60f;break;
                case 6: reach=.78f;rise=1.85f;break;
                case 7: reach=climaxBeat==4?.70f:1.35f;rise=climaxBeat==4?1.60f:1.1f;break;
            }
            Vector2 seat=(Vector2)transform.position+Vector2.right*(stage.chapter==7?-.90f:
                Mathf.Clamp(windupFoot.x-Center,-3.2f,3.2f));
            // 'stage.chapter==7'이 성립할 때 이 분기의 처리를 실행한다.
            if(stage.chapter==7)
            {
                // The king moves between the impact sites before the floor responds.
                float flank=windupFoot.x<Center?1:-1;
                // 'climaxBeat==1'이 성립할 때 이 분기의 처리를 실행한다.
                if(climaxBeat==1){seat.x=Center;reach=1.7f;rise=2.5f;}
                else if(climaxBeat==2)
                {
                    right=windupFoot.x<Center;
                    Vector2 jaw=actor.SocketOffset(KingJaw[(int)GuardianActor.Pose.Strike],right);
                    Vector2 castSeat=new Vector2(Center-jaw.x,transform.position.y+.52f);
                    // 지면과 발 위치 처리에 사용할 foot의 상태를 갱신한다.
                    foot=Vector2.Lerp(windupFoot,castSeat,Mathf.SmoothStep(0,1,draw));
                    // 지면과 발 위치 처리에 사용할 foot.y의 상태를 갱신한다.
                    foot.y+=Mathf.Sin(Mathf.PI*draw)*.85f;
                    // 화면 표현 처리에 사용할 pose의 상태를 갱신한다.
                    pose=draw<.45f?GuardianActor.Pose.Windup:draw<1?GuardianActor.Pose.Coil:GuardianActor.Pose.Strike;
                    // 판정 크기 처리에 사용할 height의 상태를 갱신한다.
                    height=1;
                    return;
                }
                else if(climaxBeat==3){seat.x=Center+flank*2.8f;reach=.8f;rise=2.3f;}
                else if(!IsAimingRay)
                {
                    right=rayTargetX>=Center;
                    Vector2 muzzle=actor.SocketOffset(KingJaw[(int)GuardianActor.Pose.Strike],right);
                    Vector2 castSeat=new Vector2(rayTargetX-muzzle.x,transform.position.y+1.45f);
                    // 지면과 발 위치 처리에 사용할 foot의 상태를 갱신한다.
                    foot=Vector2.Lerp(windupFoot,castSeat,Mathf.SmoothStep(0,1,draw));
                    // 화면 표현 처리에 사용할 pose의 상태를 갱신한다.
                    pose=draw<.50f?GuardianActor.Pose.Windup:draw<1?GuardianActor.Pose.Coil:GuardianActor.Pose.Strike;
                    // 판정 크기 처리에 사용할 height의 상태를 갱신한다.
                    height=1;
                    // Hold the firing frame until the heart spear has cleared the jaw.
                    // 'strike>0 && rayHitsAltar'이 성립할 때 이 분기의 처리를 실행한다.
                    if(strike>0 && rayHitsAltar)
                    {
                        float backlash=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.84f,1,strike));
                        // 지면과 발 위치 처리에 사용할 foot의 상태를 갱신한다.
                        foot+=Vector2.right*(right?-1:1)*backlash*1.32f;
                        // 판정 크기 처리에 사용할 height의 상태를 갱신한다.
                        height-=backlash*.33f;
                        // 'backlash>.2f'이 성립할 때 이 분기의 처리를 실행한다.
                        if(backlash>.2f)pose=GuardianActor.Pose.Recover;
                    }
                    return;
                }
                right=seat.x<=Center;
            }
            Vector2 charged=seat+new Vector2((right?-1:1)*reach*.52f,rise);
            Vector2 release=seat+Vector2.right*((right?1:-1)*reach*.48f);
            // 지면과 발 위치 처리에 사용할 foot의 상태를 갱신한다.
            foot=Vector2.Lerp(windupFoot,charged,Mathf.SmoothStep(0,1,draw));
            // 지면과 발 위치 처리에 사용할 foot의 상태를 갱신한다.
            foot=Vector2.Lerp(foot,release,1-Mathf.Pow(1-strike,3));
            // 화면 표현 처리에 사용할 pose의 상태를 갱신한다.
            pose=strike>0?(strike<.58f?GuardianActor.Pose.Strike:GuardianActor.Pose.Follow):
                draw<.42f?GuardianActor.Pose.Windup:GuardianActor.Pose.Coil;
            // 판정 크기 처리에 사용할 height의 상태를 갱신한다.
            height=strike>0?Mathf.Lerp(1.12f,.88f,strike):Mathf.Lerp(.90f,1.12f,draw);
            // 'counterSucceeded && climaxBeat==3'이 성립할 때 이 분기의 처리를 실행한다.
            if(counterSucceeded && climaxBeat==3)
            {
                // The arena mechanism interrupted this swing. Move the real body and its hurtboxes.
                float t=Mathf.SmoothStep(0,1,draw);
                float arc=Mathf.Sin(t*Mathf.PI);
                float away=right?-1:1;
                // 지면과 발 위치 처리에 사용할 foot의 상태를 갱신한다.
                foot=Vector2.Lerp(windupFoot,seat,t);
                // 화면 표현 처리에 사용할 pose의 상태를 갱신한다.
                pose=GuardianActor.Pose.Recover;
                // 하나의 상태나 종류에 따라 여러 동작 중 현재 경우를 고른다.
                switch(stage.chapter)
                {
                    case 1: // The footing shears away under the statue.
                        // 지면과 발 위치 처리에 사용할 foot.x의 상태를 갱신한다.
                        foot.x+=away*.38f*t;
                        // 판정 크기 처리에 사용할 height의 상태를 갱신한다.
                        height=1-.32f*t;
                        break;
                    case 2: // The coil stretches downstream as the bypass empties.
                        // 지면과 발 위치 처리에 사용할 foot.x의 상태를 갱신한다.
                        foot.x-=1.15f*t;
                        // 판정 크기 처리에 사용할 height의 상태를 갱신한다.
                        height=1-.28f*t;
                        // 화면 표현 처리에 사용할 pose의 상태를 갱신한다.
                        pose=t<.60f?GuardianActor.Pose.Follow:pose;
                        break;
                    case 3: // Backpressure bucks the furnace off its heels.
                        // 지면과 발 위치 처리에 사용할 foot의 상태를 갱신한다.
                        foot+=new Vector2(away*1.18f*t,.53f*arc);
                        // 판정 크기 처리에 사용할 height의 상태를 갱신한다.
                        height=1+.17f*arc-.20f*t;
                        break;
                    case 4: // The sail drops as the brake takes the wind.
                        // 지면과 발 위치 처리에 사용할 foot의 상태를 갱신한다.
                        foot+=new Vector2(away*.75f*t,.88f*arc);
                        // 판정 크기 처리에 사용할 height의 상태를 갱신한다.
                        height=1-.26f*t;
                        // 화면 표현 처리에 사용할 pose의 상태를 갱신한다.
                        pose=t<.44f?GuardianActor.Pose.Follow:pose;
                        break;
                    case 5: // The counterweight pins the watcher's shadow to the floor.
                        // 판정 크기 처리에 사용할 height의 상태를 갱신한다.
                        height=1-.40f*t;
                        break;
                    case 6: // The lens recoils from its return ray.
                        // 지면과 발 위치 처리에 사용할 foot의 상태를 갱신한다.
                        foot+=new Vector2(away*.72f*t,.22f*arc);
                        // 판정 크기 처리에 사용할 height의 상태를 갱신한다.
                        height=1+.11f*arc-.18f*t;
                        break;
                }
            }

        }

        // 단계별 위험 구간과 회피할 자리를 준비한다.
        private Vector2 PrepareClimaxBeat(Vector2 origin, float side, int beat,
            float lead, float live, out int soundElement)
        {
            // 정령이나 속성 계산에 쓸 중간값이나 참조를 현재 호출에 보관한다.
            int element = stage.chapter == 7 ? (beat == 1 ? 1 : beat == 2 ? 2 : beat == 3 ? 5 : 6) : stage.chapter;
            // 정령이나 속성 처리에 사용할 soundElement의 상태를 갱신한다.
            soundElement = element;
            // 접촉이나 명중 계산에 쓸 중간값이나 참조를 현재 호출에 보관한다.
            Vector2? firstContact = null;
            // 입력과 점프 처리에 사용할 ClimaxJump의 상태를 갱신한다.
            ClimaxJump = false;
            void Zone(float x, float y, float width, float height, float vx = 0, float vy = 0, int tint = 0)
            {
                Vector2 start = origin + new Vector2(x, y);
                // 접촉이나 명중 처리에 사용할 firstContact의 상태를 갱신한다.
                firstContact = firstContact ?? start;
                int type = tint == 0 ? element : tint;
                var hazard=CampaignHazard.Spawn(this, start, new Vector2(width, height), new Vector2(vx, vy),
                    lead, live, Colors[type], type, true);
#if UNITY_EDITOR || CAMPAIGN_PLAYER_QA
                hazard.ClimaxBeat=beat;
#endif
            }
            void Refuge(float x) => climaxRefuge = origin.x + x;
            void Pillars(float open)
            {
                Refuge(open);
                // 개수나 순서, 인덱스가 필요한 처리이므로 지정한 범위에서 반복한다.
                for (int lane = -2; lane <= 2; lane++)
                    // 'lane * 3 != open'이 성립할 때 이 분기의 처리를 실행한다.
                    if (lane * 3 != open) Zone(lane * 3, 1.7f, 2.32f, 3.4f);
            }
            void Surf()
            {
                Refuge(side * 4.4f);
                // 입력과 점프 처리에 사용할 ClimaxJump의 상태를 갱신한다.
                ClimaxJump = true;
                Zone(-5.8f, .54f, 1.64f, .9f, 10);
                Zone(5.8f, .54f, 1.64f, .9f, -10);
            }
            // 하나의 상태나 종류에 따라 여러 동작 중 현재 경우를 고른다.
            switch (stage.chapter)
            {
                case 1: // The cracked outer ground buckles inward, then the center erupts.
                    Refuge(beat == 2 ? 0 : side * 4.6f);
                    // 'beat == 2'이 성립할 때 이 분기의 처리를 실행한다.
                    if (beat == 2) { Zone(-4.3f, 1.35f, 3.3f, 2.7f); Zone(4.3f, 1.35f, 3.3f, 2.7f); }
                    else { Zone(-1.12f, 1.24f, 2.12f, 2.48f); Zone(1.12f, 1.24f, 2.12f, 2.48f); }
                    break;
                case 2: // Flood the floor, burst through the banks, flood the floor again.
                    // 'beat != 2'이 성립할 때 이 분기의 처리를 실행한다.
                    if (beat != 2) Surf();
                    else { Refuge(0); Zone(-4.4f, .55f, 1.9f, .9f, 0, 5); Zone(4.4f, .55f, 1.9f, .9f, 0, 5); }
                    break;
                case 3:
                    // 'beat==3'이 성립할 때 이 분기의 처리를 실행한다.
                    if(beat==3){ Refuge(side*3.7f); Zone(0,1.35f,2.0f,2.7f); }
                    else { Refuge(0); CastLimbVolley(origin,beat==1,lead,true,beat); }
                    break;
                case 4:
                    Refuge(beat==2?0:side*2.5f);
                    CastLimbVolley(origin,beat==2,lead,true,beat);
                    break;
                case 5: // The last safe column actually travels through the middle of the room.
                    Pillars(beat == 1 ? side * 3 : beat == 2 ? 0 : -side * 3);
                    break;
                case 6: // Low reflections trap the center, rise over the center, then split at ankle height.
                    Refuge(beat == 2 ? 0 : side * 4.7f);
                    // 'beat == 2'이 성립할 때 이 분기의 처리를 실행한다.
                    if (beat == 2)
                    {
                        Zone(-3.7f, 1.9f, 1.48f, .46f, 7);
                        Zone(3.7f, 2.8f, 1.48f, .46f, -7);
                    }
                    else if (beat == 1)
                    {
                        Zone(-2.3f, .62f, 1.1f, .9f, 7);
                        Zone(2.3f, .62f, 1.1f, .9f, -7);
                    }
                    else
                    {
                        Zone(-.35f, 2.8f, .88f, .88f, -4.0f, -4.3f);
                        Zone(.35f, 2.8f, .88f, .88f, 4.0f, -4.3f);
                    }
                    break;
                case 7:
                    // 'beat == 1'이 성립할 때 이 분기의 처리를 실행한다.
                    if (beat == 1)
                    {
                        Refuge(side * 4.4f);
                        Zone(0, 1.25f, 3.3f, 2.5f);
                        Zone(-.95f,.6f,1.25f,.68f,-7,0,4);
                        Zone(.95f,.6f,1.25f,.68f,7,0,4);
                    }
                    // 'beat == 2'이 성립할 때 이 분기의 처리를 실행한다.
                    if (beat == 2)
                    {
                        // A fire breath hits the altar basin and drives its two water crests outwards.
                        Refuge(side*4.4f);
                        // 입력과 점프 처리에 사용할 ClimaxJump의 상태를 갱신한다.
                        ClimaxJump=true;
                        bool right=windupFoot.x<Center;
                        Vector2 offset=actor.SocketOffset(KingJaw[(int)GuardianActor.Pose.Strike],right);
                        Vector2 seat=origin+new Vector2(-offset.x,.52f);
                        // 대상 계산에 쓸 중간값이나 참조를 현재 호출에 보관한다.
                        Vector2 target=origin+Vector2.up*.48f;
                        var fire=AimKingBreath(3,seat,right,target,lead,13f,new Vector2(.93f,.72f),true);
#if UNITY_EDITOR || CAMPAIGN_PLAYER_QA
                        fire.ClimaxBeat=beat;
#endif
                        // 접촉이나 명중 처리에 사용할 firstContact의 상태를 갱신한다.
                        firstContact=target;
                        float flight=(.52f+offset.y-.48f)/13f;
                        // 개수나 순서, 인덱스가 필요한 처리이므로 지정한 범위에서 반복한다.
                        for(int bank=-1;bank<=1;bank+=2)
                        {
                            var crest=CampaignHazard.Spawn(this,target,new Vector2(1.50f,.80f),
                                Vector2.right*bank*12,lead+flight,live,Colors[2],2,true,flight);
#if UNITY_EDITOR || CAMPAIGN_PLAYER_QA
                            crest.ClimaxBeat=beat;
#endif
                        }
                    }
                    // 'beat == 3'이 성립할 때 이 분기의 처리를 실행한다.
                    if (beat == 3) Pillars(side * 3);
                    // 'beat == 4'이 성립할 때 이 분기의 처리를 실행한다.
                    if (beat == 4)
                    {
                        Refuge(rayTargetX<=Center?2.25f:-2.25f);
                        bool right=rayTargetX>=Center;
                        Vector2 offset=actor.SocketOffset(KingJaw[(int)GuardianActor.Pose.Strike],right);
                        // 대상 계산에 쓸 중간값이나 참조를 현재 호출에 보관한다.
                        Vector2 target=new Vector2(rayTargetX,origin.y+.22f);
                        Vector2 seat=new Vector2(rayTargetX-offset.x,origin.y+1.45f);
                        var lance=AimKingBreath(6,seat,right,target,lead,14f,new Vector2(1.2f,1.55f),true);
                        lance.UseHeartLance();
#if UNITY_EDITOR || CAMPAIGN_PLAYER_QA
                        lance.ClimaxBeat=beat;
#endif
                        // 접촉이나 명중 처리에 사용할 firstContact의 상태를 갱신한다.
                        firstContact=target;

                        Zone(-4.7f, 1.15f, 1.4f, 2.3f, 0, 0, 5);
                        Zone(4.7f, 1.15f, 1.4f, 2.3f, 0, 0, 5);
                    }
                    break;
            }
            return firstContact ?? origin;
        }
    }
}
