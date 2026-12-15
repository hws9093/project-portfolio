// 면접 공부 · 일반 적의 FSM이다. Pattern이 공격별 설정을 담고 FixedUpdate가 현재 상태에 따라 다음 행동을 정한다.
// UnityEngine의 타입을 전체 이름 없이 사용한다.
using UnityEngine;

// 프로젝트 타입을 같은 이름의 다른 라이브러리 코드와 구분한다.
namespace SpiritRuins.Campaign
{
    // partial로 나뉜 파일들이 컴파일 시 하나의 클래스로 합쳐진다.
    public sealed partial class CampaignEnemy
    {
        // 가능한 상태나 분류에 이름을 붙여 조건문의 의미를 드러낸다.
        private enum Action { Patrol, Charge, Pounce, Push, Mirror, Ring, Spit, Ignite, Burrow, Beam, Dive, Glide }
        // 가능한 상태나 분류에 이름을 붙여 조건문의 의미를 드러낸다.
        private enum EnemyPhase
        {
            Patrol,
            Windup,
            Attack,
            Recover
        }

        // 같이 전달할 데이터를 하나의 값 형식으로 묶는다.
        private readonly struct Pattern
        {
            public readonly Action action;
            // 타이밍 관련 상태를 필드에 두어 다음 호출과 프레임에서도 읽는다.
            public readonly float range, windupTime, attackTime, recoveryTime;
            public Pattern(Action action, float range, float windupTime, float attackTime, float recoveryTime)
            {
                this.action = action;
                this.range = range;
                // 타이밍 처리에 사용할 this.windupTime의 상태를 갱신한다.
                this.windupTime = windupTime;
                // 타이밍 처리에 사용할 this.attackTime의 상태를 갱신한다.
                this.attackTime = attackTime;
                // 타이밍 처리에 사용할 this.recoveryTime의 상태를 갱신한다.
                this.recoveryTime = recoveryTime;
            }
        }

        private static readonly Pattern[] Dragons={
            default,new Pattern(Action.Charge,3.2f,.55f,.35f,.65f),new Pattern(Action.Pounce,3.4f,.55f,.60f,.55f),
            new Pattern(Action.Charge,3.5f,.55f,.42f,.65f),new Pattern(Action.Push,3.2f,.50f,.25f,.62f),
            new Pattern(Action.Mirror,3,.48f,.55f,.60f),new Pattern(Action.Ring,3,.60f,.32f,.60f)};
        // 초기화한 저장 공간을 재사용한다. readonly는 이 필드에 다른 객체를 다시 대입하는 것을 막는다.
        private static readonly Pattern WaterSlimeSpit = new Pattern(
            Action.Spit, range: 4.5f,
            windupTime: 0.5f, attackTime: 0.5f, recoveryTime: 0.5f);

        // 초기화한 저장 공간을 재사용한다. readonly는 이 필드에 다른 객체를 다시 대입하는 것을 막는다.
        private static readonly Pattern BatDive = new Pattern(
            Action.Dive, range: 3.5f,
            windupTime: 0.5f, attackTime: 0.5f, recoveryTime: 1f);

        private static readonly Pattern[] Slimes={
            default,default,WaterSlimeSpit,new Pattern(Action.Ignite,3,.58f,.28f,.58f),
            new Pattern(Action.Pounce,3.2f,.45f,.65f,.55f),new Pattern(Action.Burrow,3.4f,.60f,.40f,.70f),
            new Pattern(Action.Beam,4,.60f,.30f,.65f)};
        // 초기화한 저장 공간을 재사용한다. readonly는 이 필드에 다른 객체를 다시 대입하는 것을 막는다.
        private static readonly Pattern BirdGlide = new Pattern(Action.Glide, 4f, .46f, .62f, .60f);
        // 초기화한 저장 공간을 재사용한다. readonly는 이 필드에 다른 객체를 다시 대입하는 것을 막는다.
        private static readonly Color[] AttackColors={Color.white,Color.yellow,new Color(.4f,.83f,1),new Color(1,.4f,.22f),
            new Color(.52f,.95f,.71f),new Color(.78f,.58f,1),new Color(1,.88f,.48f)};
        // 진행 단계 관련 상태를 필드에 두어 다음 호출과 프레임에서도 읽는다.
        private EnemyPhase currentPhase;
        private Pattern pattern;
        // 위치 또는 방향 관련 상태를 필드에 두어 다음 호출과 프레임에서도 읽는다.
        private int direction;
        // 타이밍 관련 상태를 필드에 두어 다음 호출과 프레임에서도 읽는다.
        private float phaseStartedAt,waitUntil;
        private Vector2 launch,landing;
        private SpriteRenderer aimMarker;
#if UNITY_EDITOR
        // 호출자가 값을 읽는 시점에 오른쪽 식을 계산해 전달한다.
        internal string BehaviorName => pattern.action.ToString();
        // 호출자가 값을 읽는 시점에 오른쪽 식을 계산해 전달한다.
        internal string BehaviorPhase => currentPhase.ToString();
#endif

        // 현재 순찰의 기준과 상태를 초기 상태로 맞춘다.
        private void ResetPatrol()
        {
            // 'flyer'이 성립할 때 이 분기의 처리를 실행한다.
            if (flyer)
                pattern = bat ? BatDive : BirdGlide;
            else
                pattern = soldier ? Dragons[element] : Slimes[element];
            // 진행 단계 처리에 사용할 currentPhase의 상태를 갱신한다.
            currentPhase=EnemyPhase.Patrol;
            // 위치 또는 방향 처리에 사용할 direction의 상태를 갱신한다.
            direction=-1;
            // 타이밍 처리에 사용할 waitUntil의 상태를 갱신한다.
            waitUntil=Time.fixedTime+.25f;
            // 'aimMarker'이 성립할 때 이 분기의 처리를 실행한다.
            if(aimMarker)aimMarker.enabled=false;
            SetVisible(pattern.action!=Action.Burrow);
            Pose(flyer?"Flight":"Patrol");
        }

        private void SetVisible(bool visible)
        {
            // 접촉이나 명중 처리에 사용할 hitbox.enabled의 상태를 갱신한다.
            hitbox.enabled=visible;
            // 화면 표현 처리에 사용할 skin.color의 상태를 갱신한다.
            skin.color=visible?Color.white:new Color(.6f,.4f,.8f,.35f);
        }

        // 지형 위의 발 높이를 찾는 보조 조회다.
        private bool GroundAt(float x,float centerY,out float footY)
        {
            // 판정 크기 계산에 쓸 중간값이나 참조를 현재 호출에 보관한다.
            float half=hitbox.size.y*.5f;
            // 현재 위치와 판정 모양을 바탕으로 공간을 검사한 결과를 보관한다.
            var hit=Physics2D.Raycast(new Vector2(x,centerY-half+.46f),Vector2.down,.96f,solidMask);
            // 지면과 발 위치 처리에 사용할 footY의 상태를 갱신한다.
            footY=hit.point.y;
            return hit.collider && hit.normal.y>=.65f && !hit.collider.isTrigger;
        }

        // 후보 이동 지점에 지지면이 있는지 확인해 보폭이나 낙하 조건을 검사한다.
        private bool HasSafeFooting(float x,float centerY,out float floor)
        {
            // '!GroundAt(x,centerY,out floor)'에 해당하면 기능이 성립할 조건이 아니므로 곧바로 실패로 끝낸다.
            if(!GroundAt(x,centerY,out floor))return false;
            // 현재 후보와 결과를 구분해서 처리하기 위해 컬렉션을 하나씩 순회한다.
            foreach(var trap in stage.FieldSpikes)
            {
                Vector2 tip=trap.transform.position;
                // 'Mathf.Abs(tip.x-x)<1f && Mathf.Abs(tip.y-.5f-floor)<.4f'에 해당하면 기능이 성립할 조건이 아니므로 곧바로 실패로 끝낸다.
                if(Mathf.Abs(tip.x-x)<1f && Mathf.Abs(tip.y-.5f-floor)<.4f)return false;
            }
            return true;
        }

        // 비행 동작에 사용할 수 있는 구간인지 장애물을 확인한다.
        private Vector2 OpenFlight(Vector2 start,Vector2 delta)
        {
            // 'delta.sqrMagnitude<.001f'이 성립할 때 이 분기의 처리를 실행한다.
            if(delta.sqrMagnitude<.001f)return start;
            float distance=delta.magnitude;
            Vector2 heading=delta/distance;
            // 현재 위치와 판정 모양을 바탕으로 공간을 검사한 결과를 보관한다.
            var obstacle=Physics2D.BoxCast(start,hitbox.size*.94f,0,heading,distance,solidMask);
            // 'obstacle.collider'이 성립할 때 이 분기의 처리를 실행한다.
            if(obstacle.collider)distance=Mathf.Max(0,obstacle.distance-.06f);
            return start+heading*distance;
        }

        // 공격이 끝날 후보 지점의 지면 조건을 확인한다.
        private Vector2 SupportedEnd(Vector2 start,float dx)
        {
            // 진행 단계 계산에 쓸 중간값이나 참조를 현재 호출에 보관한다.
            int steps=Mathf.CeilToInt(Mathf.Abs(dx)/.20f);
            Vector2 end=start;
            // 개수나 순서, 인덱스가 필요한 처리이므로 지정한 범위에서 반복한다.
            for(int i=1;i<=steps;i++)
            {
                float x=start.x+dx*i/steps;
                // 'Mathf.Abs(x-origin.x)>3f || !HasSafeFooting(x,end.y,out var floor) || !HasSafeFooting(x+Mathf.Sign(dx)*hitbox.si...'이 성립할 때 이 분기의 처리를 실행한다.
                if(Mathf.Abs(x-origin.x)>3f || !HasSafeFooting(x,end.y,out var floor) ||
                   !HasSafeFooting(x+Mathf.Sign(dx)*hitbox.size.x*.42f,end.y,out _))break;
                end=new Vector2(x,floor+hitbox.size.y*.5f);
            }
            return end;
        }

        // 순찰·공격 준비·공격·회복 중 현재 상태에 해당하는 로직만 실행하고 시간이나 감지 조건으로 전환한다.
        private void FixedUpdate()
        {
            // '!hitbox || !stage.Body'일 때 뒤쪽 갱신을 건너뛰고 현재 호출을 끝낸다.
            if(!hitbox || !stage.Body)return;
            previousTop=transform.position.y+hitbox.offset.y+hitbox.size.y*.5f;
            // 'remaining<=0'이 성립할 때 이 분기의 처리를 실행한다.
            if(remaining<=0)
            {
                // 'Time.time>=defeatAt'이 성립할 때 이 분기의 처리를 실행한다.
                if(Time.time>=defeatAt)
                {
                    // GameObject의 활성 상태를 바꿔 표시와 컴포넌트 동작을 갱신한다.
                    gameObject.SetActive(false);
                    // 'training && !encounter'이 성립할 때 이 분기의 처리를 실행한다.
                    if(training && !encounter)stage.RestoreTrainingTarget(this);
                }
                return;
            }
            // 'training && encounter'일 때 뒤쪽 갱신을 건너뛰고 현재 호출을 끝낸다.
            if(training && encounter)return;
            // 타이밍 계산에 쓸 중간값이나 참조를 현재 호출에 보관한다.
            float timeInPhase = Time.fixedTime - phaseStartedAt;
            // 하나의 상태나 종류에 따라 여러 동작 중 현재 경우를 고른다.
            switch (currentPhase)
            {
                case EnemyPhase.Patrol:
                    Patrol();
                    break;
                case EnemyPhase.Windup:
                    // 'timeInPhase >= pattern.windupTime'이 성립할 때 이 분기의 처리를 실행한다.
                    if (timeInPhase >= pattern.windupTime)
                        BeginAttack();
                    break;

                case EnemyPhase.Attack:
                    // 진행 단계 계산에 쓸 중간값이나 참조를 현재 호출에 보관한다.
                    float attackProgress = Mathf.Clamp01(timeInPhase / pattern.attackTime);
                    MoveDuringAttack(attackProgress);
                    // 'attackProgress >= 1f'이 성립할 때 이 분기의 처리를 실행한다.
                    if (attackProgress >= 1f)
                        BeginRecovery();
                    break;

                case EnemyPhase.Recover:
                    // 'pattern.action==Action.Dive || pattern.action==Action.Glide'이 성립할 때 이 분기의 처리를 실행한다.
                    if(pattern.action==Action.Dive || pattern.action==Action.Glide)
                        // 위치 또는 방향 처리에 사용할 transform.position의 상태를 갱신한다.
                        transform.position=Vector2.Lerp(landing,launch,Mathf.SmoothStep(0,1,timeInPhase/pattern.recoveryTime));
                    // 'timeInPhase>=pattern.recoveryTime'이 성립할 때 이 분기의 처리를 실행한다.
                    if(timeInPhase>=pattern.recoveryTime)
                    {
                        // 진행 단계 처리에 사용할 currentPhase의 상태를 갱신한다.
                        currentPhase=EnemyPhase.Patrol;
                        // 'pattern.action==Action.Burrow'이 성립할 때 이 분기의 처리를 실행한다.
                        if(pattern.action==Action.Burrow)SetVisible(false);
                        // 타이밍 처리에 사용할 waitUntil의 상태를 갱신한다.
                        waitUntil=Time.fixedTime+.18f;
                        Pose(flyer?"Flight":"Patrol");
                    }
                    break;
            }
        }

        // 공격이 끝난 뒤 회복 상태와 다음 행동까지의 기준을 기록한다.
        private void BeginRecovery()
        {
            // 진행 단계 처리에 사용할 currentPhase의 상태를 갱신한다.
            currentPhase = EnemyPhase.Recover;
            // 진행 단계 처리에 사용할 phaseStartedAt의 상태를 갱신한다.
            phaseStartedAt = Time.fixedTime;
            SetVisible(true);
            // 'echo'이 성립할 때 이 분기의 처리를 실행한다.
            if (echo)
                echo.enabled = false;
            Pose("Recover");
        }

        // 이동 방향과 안전한 발판을 고려해 기본 이동을 계산한다.
        private void Patrol()
        {
            // 'Time.fixedTime<waitUntil'일 때 뒤쪽 갱신을 건너뛰고 현재 호출을 끝낸다.
            if(Time.fixedTime<waitUntil)return;
            // 식별과 필터 계산에 쓸 중간값이나 참조를 현재 호출에 보관한다.
            Vector2 p=transform.position, toPlayer=stage.Body.position+Vector2.up*.44f-p;
            // 'pattern.action!=Action.Patrol && toPlayer.x*direction>=0 && Mathf.Abs(toPlayer.x)<=pattern.range && Mathf.Abs(to...'이 성립할 때 이 분기의 처리를 실행한다.
            if(pattern.action!=Action.Patrol && toPlayer.x*direction>=0 && Mathf.Abs(toPlayer.x)<=pattern.range &&
                Mathf.Abs(toPlayer.y)<(flyer?4:2.8f) && !Physics2D.Linecast(p,stage.Body.position+Vector2.up*.44f,solidMask).collider)
            {
                BeginWindup(p);
                return;
            }
            float speed=flyer?(bat?2.1f:2.8f):Shell?1f:1.8f;
            float next=p.x+direction*speed*Time.fixedDeltaTime;
            // 지면과 발 위치 계산에 쓸 중간값이나 참조를 현재 호출에 보관한다.
            float floor=0;
            bool leavingRange=Mathf.Abs(next-origin.x)>(flyer?1.3f:.85f) && (next-origin.x)*direction>0;
            // 'leavingRange || (!flyer && (!HasSafeFooting(next+direction*.3f,p.y,out floor) || Mathf.Abs(floor-(p.y-hitbox.siz...'이 성립할 때 이 분기의 처리를 실행한다.
            if(leavingRange || (!flyer && (!HasSafeFooting(next+direction*.3f,p.y,out floor) || Mathf.Abs(floor-(p.y-hitbox.size.y*.5f))>.31f)))
            {
                // 위치 또는 방향 처리에 사용할 direction의 상태를 갱신한다.
                direction=-direction;
                // 타이밍 처리에 사용할 waitUntil의 상태를 갱신한다.
                waitUntil=Time.fixedTime+.18f;
            }
            else transform.position=new Vector2(next,flyer?origin.y:floor+hitbox.size.y*.5f);
            skin.flipX=direction>0;
            // 'pattern.action==Action.Burrow'이 성립할 때 이 분기의 처리를 실행한다.
            if(pattern.action==Action.Burrow)SetVisible(false);
        }

        // 공격을 시작하기 전에 상태, 시간, 조준·예고 정보를 잡는다.
        private void BeginWindup(Vector2 start)
        {
            // 진행 단계 처리에 사용할 currentPhase의 상태를 갱신한다.
            currentPhase=EnemyPhase.Windup;
            // 진행 단계 처리에 사용할 phaseStartedAt의 상태를 갱신한다.
            phaseStartedAt=Time.fixedTime;
            launch=landing=start;
            // 하나의 상태나 종류에 따라 여러 동작 중 현재 경우를 고른다.
            switch(pattern.action)
            {
                case Action.Charge:
                    landing=SupportedEnd(start,direction*(element==1?5.2f:6.5f)*pattern.attackTime);break;
                case Action.Pounce:
                    float distance=soldier?Mathf.Min(2.3f,Mathf.Abs(stage.Body.position.x-start.x)):2.5f;
                    landing=SupportedEnd(start,direction*distance);break;
                case Action.Burrow:
                    landing=SupportedEnd(start,Mathf.Clamp(stage.Body.position.x-start.x,-2.2f,2.2f));break;
                case Action.Dive:
                    landing=OpenFlight(start,new Vector2(direction*Mathf.Min(1.8f,Mathf.Abs(stage.Body.position.x-start.x)),-2.25f));break;
                case Action.Glide: landing=OpenFlight(start,Vector2.right*direction*2.8f*pattern.attackTime);break;
            }
            // 'pattern.action==Action.Pounce || pattern.action==Action.Dive || pattern.action==Action.Burrow || pattern.action=...'이 성립할 때 이 분기의 처리를 실행한다.
            if(pattern.action==Action.Pounce || pattern.action==Action.Dive || pattern.action==Action.Burrow || pattern.action==Action.Push)
            {
                // '!aimMarker'이 성립할 때 이 분기의 처리를 실행한다.
                if(!aimMarker)
                {
                    aimMarker=new GameObject("Attack target").AddComponent<SpriteRenderer>();
                    aimMarker.transform.SetParent(stage.transform,false);
                    // 화면 표현 처리에 사용할 aimMarker.sprite의 상태를 갱신한다.
                    aimMarker.sprite=CampaignHazard.Pixel;aimMarker.sortingOrder=3;
                }
                bool gust=pattern.action==Action.Push;
                aimMarker.enabled=true;aimMarker.color=AttackColors[element];
                // 위치 또는 방향 처리에 사용할 aimMarker.transform.position의 상태를 갱신한다.
                aimMarker.transform.position=gust?start+Vector2.right*direction*1.1f:landing-Vector2.up*hitbox.size.y*.45f;
                // 화면 표현 처리에 사용할 aimMarker.transform.localScale의 상태를 갱신한다.
                aimMarker.transform.localScale=gust?new Vector3(2.2f,.09f,1):new Vector3(.7f,.08f,1);
            }
            // 화면 표현 처리에 사용할 skin.color의 상태를 갱신한다.
            skin.color=Color.Lerp(Color.white,AttackColors[element],.65f);
            Pose("Telegraph");
            // 'encounter && encounter.trap'이 성립할 때 이 분기의 처리를 실행한다.
            if(encounter && encounter.trap)encounter.trap.Telegraph();
        }

        // 예고가 끝난 시점에 공격 유형에 맞는 이동과 공격 판정을 시작한다.
        private void BeginAttack()
        {
            // 진행 단계 처리에 사용할 currentPhase의 상태를 갱신한다.
            currentPhase=EnemyPhase.Attack;phaseStartedAt=Time.fixedTime;
            // 'aimMarker'이 성립할 때 이 분기의 처리를 실행한다.
            if(aimMarker)aimMarker.enabled=false;
            SetVisible(true);
            // 'soldier'이 성립할 때 이 분기의 처리를 실행한다.
            if(soldier)Pose("Attack");
            // 하나의 상태나 종류에 따라 여러 동작 중 현재 경우를 고른다.
            switch(pattern.action)
            {
                case Action.Spit:
                    Pose("Spit");
                    var muzzle=launch+Vector2.right*direction*.36f;
                    // 현재 위치와 판정 모양을 바탕으로 공간을 검사한 결과를 보관한다.
                    var obstacle=Physics2D.Raycast(muzzle,Vector2.right*direction,4,solidMask);
                    float distance=obstacle.collider?Mathf.Max(0,obstacle.distance-.2f):4;
                    // 'distance>.01f'이 성립할 때 이 분기의 처리를 실행한다.
                    if(distance>.01f)CampaignHazard.Spawn(stage,muzzle,new Vector2(.42f,.40f),Vector2.right*direction*6,0,distance/6,AttackColors[element],element,true);
                    break;
                case Action.Ignite:
                    Pose("Ignite");GroundStrip(2,.42f,.90f);break;
                case Action.Beam:
                    Pose("Beam");GroundStrip(4,.28f,pattern.attackTime);break;
                case Action.Ring:
                    // 개수나 순서, 인덱스가 필요한 처리이므로 지정한 범위에서 반복한다.
                    for(int side=-1;side<=1;side+=2)
                        CampaignHazard.Spawn(stage,launch-Vector2.up*.14f,new Vector2(.22f,.45f),Vector2.right*side*6.25f,0,.32f,AttackColors[element],element,true);
                    break;
                case Action.Mirror:
                    echo.enabled=true;echo.sprite=skin.sprite;echo.flipX=skin.flipX;
                    // 위치 또는 방향 처리에 사용할 echo.transform.localPosition의 상태를 갱신한다.
                    echo.transform.localPosition=Vector2.right*direction*1.2f;break;
                case Action.Push:
                    var delta=stage.Body.position+Vector2.up*.44f-launch;
                    // 'delta.x*direction>=0 && delta.x*direction<=2.2f && Mathf.Abs(delta.y)<.75f && !Physics2D.Linecast(launch,stage.B...'이 성립할 때 이 분기의 처리를 실행한다.
                    if(delta.x*direction>=0 && delta.x*direction<=2.2f && Mathf.Abs(delta.y)<.75f &&
                       !Physics2D.Linecast(launch,stage.Body.position+Vector2.up*.44f,solidMask).collider)
                        stage.Motor.Push(direction);
                    break;
                case Action.Burrow:transform.position=landing;Pose("Emerge");break;
                case Action.Pounce:if(!soldier)Pose("Leap");break;
                case Action.Dive:Pose("Dive");break;
                case Action.Glide:Pose("Glide");break;
            }
        }

        // 바닥 공격의 판정 폭·높이·지속 시간을 지정한다.
        private void GroundStrip(float length,float height,float duration)
        {
            Vector2 source=launch+Vector2.up*(.35f-hitbox.size.y*.5f);
            // 현재 위치와 판정 모양을 바탕으로 공간을 검사한 결과를 보관한다.
            var wall=Physics2D.Raycast(source,Vector2.right*direction,length,solidMask);
            float reach=wall.collider?wall.distance:length;
            // 'reach>.05f'이 성립할 때 이 분기의 처리를 실행한다.
            if(reach>.05f)CampaignHazard.Spawn(stage,source+Vector2.right*direction*reach*.5f,
                new Vector2(reach,height),Vector2.zero,0,duration,AttackColors[element],element);
        }

        // 공격의 진행 비율을 이용해서 해당 동작의 위치를 갱신한다.
        private void MoveDuringAttack(float progress)
        {
            // 'pattern.action==Action.Charge || pattern.action==Action.Glide || pattern.action==Action.Dive'이 성립할 때 이 분기의 처리를 실행한다.
            if(pattern.action==Action.Charge || pattern.action==Action.Glide || pattern.action==Action.Dive)
                // 위치 또는 방향 처리에 사용할 transform.position의 상태를 갱신한다.
                transform.position=Vector2.Lerp(launch,landing,progress);
            else if(pattern.action==Action.Pounce)
                // 위치 또는 방향 처리에 사용할 transform.position의 상태를 갱신한다.
                transform.position=Vector2.Lerp(launch,landing,progress)+Vector2.up*(4*progress*(1-progress)*(soldier?1:1.25f));
        }

        private void OnDisable(){if(aimMarker)aimMarker.enabled=false;}
        private void OnDestroy(){if(aimMarker)Destroy(aimMarker.gameObject);}
    }
}
