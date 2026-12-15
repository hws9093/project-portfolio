// 면접 공부 · 정령별 기본 공격과 일부 스킬을 시작하고 궤적과 명중을 계산한다. Launch → Step → StrikeTargets 순서로 읽는다.
// System.Collections.Generic의 타입을 전체 이름 없이 사용한다.
using System.Collections.Generic;
// UnityEngine의 타입을 전체 이름 없이 사용한다.
using UnityEngine;

// 프로젝트 타입을 같은 이름의 다른 라이브러리 코드와 구분한다.
namespace SpiritRuins.Campaign
{
    // The visible effect and hit box share world coordinates. Each cast can hit
    // a creature only once, even when a flame lingers across several physics ticks.
    // GameObject에 붙이며 Unity가 정해진 시점에 이 클래스의 메서드를 호출한다.
    public sealed class FieldStrike : MonoBehaviour
    {
        private CampaignStage stage;
        private CampaignEnemy[] enemies;
        private CampaignBoss guardian;
        private bool struckGuardian;
        // 초기화한 저장 공간을 재사용한다. readonly는 이 필드에 다른 객체를 다시 대입하는 것을 막는다.
        private readonly HashSet<CampaignEnemy> struck = new HashSet<CampaignEnemy>();
        // 판정 크기 관련 상태를 필드에 두어 다음 호출과 프레임에서도 읽는다.
        private Vector2 origin, position, size;
        // 타이밍 관련 상태를 필드에 두어 다음 호출과 프레임에서도 읽는다.
        private float age, lifetime;
        // 정령이나 속성 관련 상태를 필드에 두어 다음 호출과 프레임에서도 읽는다.
        private int element, facing, platformMask;
        private float waterLift;
        // 공격 관련 상태를 필드에 두어 다음 호출과 프레임에서도 읽는다.
        private int swingStyle;
        private bool swung, released;
        // 위치 또는 방향 관련 상태를 필드에 두어 다음 호출과 프레임에서도 읽는다.
        private Vector2 releasePoint, turnPoint, previousHead;
        private SpriteRenderer[] chain;
        private static Sprite chainLinks;

        // 같이 전달할 데이터를 하나의 값 형식으로 묶는다.
        private struct Stroke
        {
            // 지면과 발 위치 관련 상태를 필드에 두어 다음 호출과 프레임에서도 읽는다.
            public Vector2 footprint;
            // 타이밍 관련 상태를 필드에 두어 다음 호출과 프레임에서도 읽는다.
            public float recovery, release, activeUntil;
            public Stroke(float width,float height,float recovery,float release,float activeUntil)
            {
                // 지면과 발 위치 처리에 사용할 footprint의 상태를 갱신한다.
                footprint=new Vector2(width,height);
                this.recovery=recovery;
                this.release=release; this.activeUntil=activeUntil;
            }
        }
        private static readonly Stroke[] strokes = {
            new Stroke(1.12f,.97f,.34f,.16f,.79f), // Bone
            new Stroke(.46f,.55f,.40f,.20f,.53f), // Earth
            new Stroke(.34f,.36f,.47f,.33f,.74f), // Water
            new Stroke(.52f,.48f,.38f,.18f,.62f), // Fire
            new Stroke(.66f,.66f,.53f,.20f,.94f), // Wind
            new Stroke(.50f,.59f,.58f,.22f,.93f), // Dark
            new Stroke(.36f,.79f,.43f,.26f,.59f)  // Light
        };
        // 정령별 공격 후 다음 입력을 받을 간격을 제공한다.
        internal static float Recovery(int style) => strokes[style].recovery;
        // 대상 관련 상태를 필드에 두어 다음 호출과 프레임에서도 읽는다.
        private CampaignDevice waterTarget;
        // 지면과 발 위치 관련 상태를 필드에 두어 다음 호출과 프레임에서도 읽는다.
        private bool aimUp,splashing,groundWave;
        private SpriteRenderer ink;
#if UNITY_EDITOR || CAMPAIGN_PLAYER_QA
        // 호출자가 값을 읽는 시점에 오른쪽 식을 계산해 전달한다.
        internal Bounds SkillBounds => new Bounds(position,size);
        // 호출자가 값을 읽는 시점에 오른쪽 식을 계산해 전달한다.
        internal int SkillElement => element;
        // 호출자가 값을 읽는 시점에 오른쪽 식을 계산해 전달한다.
        internal bool Splashing => splashing;
#endif

        // 사용한 정령과 방향, 공격 대상과 시각 효과를 가지고 이번 공격 객체를 시작한다.
        public static void Launch(CampaignStage stage, CampaignEnemy[] enemies, CampaignBoss guardian, GameObject effect, int element, int facing,CampaignDevice waterTarget=null)
        {
            var art = new GameObject(effect ? effect.name : "Bone slash", typeof(SpriteRenderer));
            art.transform.SetParent(stage.transform, false);
            // 공격 계산에 쓸 중간값이나 참조를 현재 호출에 보관한다.
            var strike = art.AddComponent<FieldStrike>();
            // 공격 처리에 사용할 strike.stage의 상태를 갱신한다.
            strike.stage=stage;
            // 공격 처리에 사용할 strike.enemies의 상태를 갱신한다.
            strike.enemies=enemies;
            // 공격 처리에 사용할 strike.guardian의 상태를 갱신한다.
            strike.guardian=guardian;
            // 정령이나 속성 처리에 사용할 strike.element의 상태를 갱신한다.
            strike.element=element;
            // 공격 처리에 사용할 strike.facing의 상태를 갱신한다.
            strike.facing=facing;
            // 공격 처리에 사용할 strike.waterTarget의 상태를 갱신한다.
            strike.waterTarget=waterTarget;
            // 공격 처리에 사용할 strike.aimUp의 상태를 갱신한다.
            strike.aimUp=CampaignInput.Hold(CampaignAction.AimUp);
            // 공격 처리에 사용할 strike.platformMask의 상태를 갱신한다.
            strike.platformMask=LayerMask.GetMask("Platform");
            // 공격 처리에 사용할 strike.origin의 상태를 갱신한다.
            strike.origin=stage.Body.position+Vector2.up*.5f;
            // 공격 처리에 사용할 strike.position의 상태를 갱신한다.
            strike.position=strike.origin;
            // 타이밍 처리에 사용할 strike.lifetime의 상태를 갱신한다.
            strike.lifetime=.38f;
            // 공격 처리에 사용할 strike.size의 상태를 갱신한다.
            strike.size=Vector2.one;
            // 하나의 상태나 종류에 따라 여러 동작 중 현재 경우를 고른다.
            switch(element)
            {
                case 0:
                    // 공격 처리에 사용할 strike.swingStyle의 상태를 갱신한다.
                    strike.swingStyle=stage.ActiveElement;
                    // 공격 처리에 사용할 strike.size의 상태를 갱신한다.
                    strike.size=strokes[strike.swingStyle].footprint;
                    // 타이밍 처리에 사용할 strike.lifetime의 상태를 갱신한다.
                    strike.lifetime=strokes[strike.swingStyle].recovery*.94f;
                    break;
                case 1:
                    // 공격 처리에 사용할 strike.size의 상태를 갱신한다.
                    strike.size=new Vector2(1.15f,1.05f);
                    // 지면과 발 위치 처리에 사용할 strike.groundWave의 상태를 갱신한다.
                    strike.groundWave=stage.Motor.IsGrounded;
                    break;
                case 2:
                    // 공격 처리에 사용할 strike.size의 상태를 갱신한다.
                    strike.size=new Vector2(.70f,.72f);
                    // 타이밍 처리에 사용할 strike.lifetime의 상태를 갱신한다.
                    strike.lifetime=.62f;
                    // 공격 처리에 사용할 strike.waterLift의 상태를 갱신한다.
                    strike.waterLift=CampaignInput.Hold(CampaignAction.AimDown) ? -4.5f
                        : CampaignInput.Hold(CampaignAction.AimUp) ? 6f : 2f;
                    break;
                case 3:
                    // 공격 처리에 사용할 strike.swingStyle의 상태를 갱신한다.
                    strike.swingStyle=3;
                    // 타이밍 처리에 사용할 strike.lifetime의 상태를 갱신한다.
                    strike.lifetime=Recovery(3)*.94f;
                    break;
                case 4: strike.size=new Vector2(1.65f,1f);strike.lifetime=.23f;break;
                case 5: strike.size=new Vector2(2.1f,2.1f);break;
                case 6: strike.lifetime=.15f;break;
            }
            // 공격 처리에 사용할 strike.ink의 상태를 갱신한다.
            strike.ink=art.GetComponent<SpriteRenderer>();
            // 공격 처리에 사용할 strike.ink.sortingOrder의 상태를 갱신한다.
            strike.ink.sortingOrder=5;
            strike.Step(0);
        }

        public void Cancel()
        {
            enabled=false;
            // GameObject의 활성 상태를 바꿔 표시와 컴포넌트 동작을 갱신한다.
            gameObject.SetActive(false);
            // 역할이 끝난 객체를 이후 갱신과 판정에서 정리한다.
            Destroy(gameObject);
        }

        // 고정된 물리 간격에 맞춰 갱신하는 진입점이다.
        private void FixedUpdate() { Step(Time.fixedDeltaTime); }

        // 공격을 시작한 순간부터의 경과 시간으로 동작을 진행하고 필요한 순간에 판정한다.
        private void Step(float delta)
        {
            age+=delta;
            // 'age>=lifetime || stage.Record.ending || (element==0 && swingStyle!=stage.ActiveElement)'일 때 뒤쪽 갱신을 건너뛰고 현재 호출을 끝낸다.
            if(age>=lifetime || stage.Record.ending || (element==0 && swingStyle!=stage.ActiveElement)){Cancel();return;}
            // 'element==3'이 성립할 때 이 분기의 처리를 실행한다.
            if(element==3)
            {
                // 위치 또는 방향 처리에 사용할 position의 상태를 갱신한다.
                position=PoseWeapon();
                // '!released && age>=lifetime*.40f'이 성립할 때 이 분기의 처리를 실행한다.
                if(!released && age>=lifetime*.40f)
                {
                    released=true;
                    CinderVolley.Launch(stage,enemies,guardian,position,facing);
                }
                return;
            }
            // 위치 또는 방향 계산에 쓸 중간값이나 참조를 현재 호출에 보관한다.
            var direction=Vector2.right*facing;
            Vector2 destination=origin;
            // 하나의 상태나 종류에 따라 여러 동작 중 현재 경우를 고른다.
            switch(element)
            {
                case 0:
                    destination=PoseWeapon();
                    break;
                case 1:
                    // 'aimUp'이 성립할 때 이 분기의 처리를 실행한다.
                    if(aimUp)
                    {
                        // 판정 크기 계산에 쓸 중간값이나 참조를 현재 호출에 보관한다.
                        float height=OpenReach(origin,Vector2.up,.85f+Mathf.Min(2.3f,14*age));
                        // 판정 크기 처리에 사용할 size의 상태를 갱신한다.
                        size=new Vector2(1.05f,height);
                        destination+=Vector2.up*(height*.5f);
                    }
                    else
                    {
                        destination+=direction*(.45f+7*age);
                        // 'groundWave'이 성립할 때 이 분기의 처리를 실행한다.
                        if(groundWave)
                        {
                            // 현재 위치와 판정 모양을 바탕으로 공간을 검사한 결과를 보관한다.
                            var floor=Physics2D.Raycast(new Vector2(destination.x,position.y+.72f),Vector2.down,1.65f,platformMask);
                            // '!floor.collider'일 때 뒤쪽 갱신을 건너뛰고 현재 호출을 끝낸다.
                            if(!floor.collider){Cancel();return;}
                            destination.y=floor.point.y+.53f;
                        }
                    }
                    break;
                case 2:
                    // 'splashing'이 성립할 때 이 분기의 처리를 실행한다.
                    if(splashing)
                    {
                        destination=origin;
                        float spread=Mathf.Lerp(1.2f,2.9f,Mathf.Clamp01(age/.12f));
                        // 판정 크기 처리에 사용할 size의 상태를 갱신한다.
                        size=new Vector2(spread,spread*.75f);
                    }
                    else if(waterTarget)destination=Vector2.MoveTowards(position,waterTarget.transform.position,12*delta);
                    else destination+=direction*8*age+Vector2.up*(waterLift*age-4*age*age);
                    break;
                case 4:
                    destination=stage.Body.position+Vector2.up*.5f+(aimUp?Vector2.up:direction)*.65f;
                    // 'aimUp'이 성립할 때 이 분기의 처리를 실행한다.
                    if(aimUp)size=new Vector2(1f,1.65f);
                    break;
                case 5: destination=stage.Body.position+Vector2.up*.45f;break;
                case 6:
                    Vector2 ray=aimUp?Vector2.up:direction;
                    float reach=OpenReach(origin,ray,5.8f);
                    // 판정 크기 처리에 사용할 size의 상태를 갱신한다.
                    size=aimUp?new Vector2(.58f,reach):new Vector2(reach,.58f);
                    destination+=ray*reach*.5f;
                    break;
            }
            // 현재 위치와 판정 모양을 바탕으로 공간을 검사한 결과를 보관한다.
            var obstruction=(element==6 || element==0)?null:Physics2D.Linecast(position,destination,platformMask).collider;
            // 'obstruction'이 성립할 때 이 분기의 처리를 실행한다.
            if(obstruction)
            {
                Cancel();return;
            }
            Vector2 previous=position;
            // 위치 또는 방향 처리에 사용할 position의 상태를 갱신한다.
            position=destination;
            // 'element!=0'이 성립할 때 이 분기의 처리를 실행한다.
            if(element!=0)
            {
                // 위치 또는 방향 처리에 사용할 transform.position의 상태를 갱신한다.
                transform.position=position;
                int form = element;
                // 하나의 상태나 종류에 따라 여러 동작 중 현재 경우를 고른다.
                switch (element)
                {
                    case 2: form = splashing ? CombatEffectArt.Ripple : CombatEffectArt.WaterBolt; break;
                    case 5: form = CombatEffectArt.ShadowCloak; break;
                }
                // 화면 표현 계산에 쓸 중간값이나 참조를 현재 호출에 보관한다.
                int frame=(int)(age*22);
                // 화면 표현 처리에 사용할 ink.sprite의 상태를 갱신한다.
                ink.sprite = CombatEffectArt.Frame(form, frame);
                bool verticalRay = (element == 4 || element == 6) && aimUp;
                // 'verticalRay'이 성립할 때 이 분기의 처리를 실행한다.
                if (verticalRay) transform.rotation = Quaternion.Euler(0,0,90);
                ink.flipX = !verticalRay && facing < 0;
                CombatEffectArt.Fit(transform, verticalRay ? new Vector2(size.y,size.x) : size);
            }
            // 'element==0'이 성립할 때 이 분기의 처리를 실행한다.
            if(element==0)
            {
                // 진행 단계 계산에 쓸 중간값이나 참조를 현재 호출에 보관한다.
                float phase=age/lifetime;
                var stroke=strokes[swingStyle];
                // 'phase<stroke.release || phase>stroke.activeUntil'일 때 뒤쪽 갱신을 건너뛰고 현재 호출을 끝낸다.
                if(phase<stroke.release || phase>stroke.activeUntil)return;
                bool first=!swung;
                // 'first'이 성립할 때 이 분기의 처리를 실행한다.
                if(first){stage.PlaySwing(swingStyle);swung=true;}
                // 'swingStyle==2'이 성립할 때 이 분기의 처리를 실행한다.
                if(swingStyle==2)
                {
                    // 'phase<WaterLashArt.FirstContact'일 때 뒤쪽 갱신을 건너뛰고 현재 호출을 끝낸다.
                    if(phase<WaterLashArt.FirstContact)return;
                    // The rearward loop is a wind-up. Only the outward-moving
                    // tip can strike, starting at the wrist as that loop opens.
                    // '(age-delta)/lifetime<WaterLashArt.FirstContact'이 성립할 때 이 분기의 처리를 실행한다.
                    if((age-delta)/lifetime<WaterLashArt.FirstContact)
                    {
                        previous=transform.position;
                        first=false;
                    }
                }
                // Sweep the moving edge, including the returning blade. A thin enemy
                // between consecutive physics positions must still meet the weapon.
                // When a moving wrist crosses a ledge, the two visible endpoints
                // lie on different sides: the space through the ledge is not a hit.
                // 현재 위치와 판정 모양을 바탕으로 공간을 검사한 결과를 보관한다.
                bool acrossTerrain=!first && Physics2D.Linecast(previous,position,platformMask).collider;
                // 진행 단계 계산에 쓸 중간값이나 참조를 현재 호출에 보관한다.
                int steps=first || acrossTerrain?1:Mathf.Max(1,Mathf.CeilToInt(Vector2.Distance(previous,position)/.22f));
                // 개수나 순서, 인덱스가 필요한 처리이므로 지정한 범위에서 반복한다.
                for(int i=1;i<=steps;i++)
                    StrikeTargets(Vector2.Lerp(previous,position,i/(float)steps));
                return;
            }
            StrikeTargets(position);
        }

        // 공격 범위에 닿은 후보를 검사하고 중복 타격을 방지한다.
        private void StrikeTargets(Vector2 contact)
        {
            // 판정 크기 계산에 쓸 중간값이나 참조를 현재 호출에 보관한다.
            var bounds=new Bounds(contact,size);
            // 피해와 체력 계산에 쓸 중간값이나 참조를 현재 호출에 보관한다.
            float strength=splashing?.65f:1f;
            // '!struckGuardian && guardian && guardian.ReceiveFieldStrike(element,bounds,contact,strength,swingStyle)'이 성립할 때 이 분기의 처리를 실행한다.
            if(!struckGuardian && guardian && guardian.ReceiveFieldStrike(element,bounds,contact,strength,swingStyle))
            {
                struckGuardian=true;
                // 'element==2 && !splashing'일 때 뒤쪽 갱신을 건너뛰고 현재 호출을 끝낸다.
                if(element==2 && !splashing){StartRipple();return;}
            }
            // 현재 후보와 결과를 구분해서 처리하기 위해 컬렉션을 하나씩 순회한다.
            foreach(var enemy in enemies)
            {
                // 한 공격 객체의 수명이 여러 물리 틱에 걸쳐도 이미 맞힌 적은 중복 판정하지 않는다.
                if(!enemy || !enemy.isActiveAndEnabled || struck.Contains(enemy))continue;
                // 'Mathf.Abs(enemy.transform.position.x-contact.x)>bounds.extents.x+2f'에 해당하는 후보를 제외하고 다음 후보로 간다.
                if(Mathf.Abs(enemy.transform.position.x-contact.x)>bounds.extents.x+2f)continue;
                // 접촉이나 명중 계산에 쓸 중간값이나 참조를 현재 호출에 보관한다.
                var hit=enemy.GetComponent<Collider2D>();
                // '!hit || !hit.enabled || !bounds.Intersects(hit.bounds)'에 해당하는 후보를 제외하고 다음 후보로 간다.
                if(!hit || !hit.enabled || !bounds.Intersects(hit.bounds))continue;
                // 현재 위치와 판정 모양을 바탕으로 공간을 검사한 결과를 보관한다.
                Vector2 visible=hit.ClosestPoint(contact);
                // '(visible-contact).sqrMagnitude>.00001f && Physics2D.Linecast(contact,visible,platformMask).collider'에 해당하는 후보를 제외하고 다음 후보로 간다.
                if((visible-contact).sqrMagnitude>.00001f && Physics2D.Linecast(contact,visible,platformMask).collider)continue;
                // 'element==0 ? enemy.ReceiveMelee(swingStyle) : enemy.ReceiveSpell(element,strength)'이 성립할 때 이 분기의 처리를 실행한다.
                if(element==0 ? enemy.ReceiveMelee(swingStyle) : enemy.ReceiveSpell(element,strength))
                {
                    struck.Add(enemy);
#if UNITY_EDITOR
                    // 'CampaignInput.Replay'이 성립할 때 이 분기의 처리를 실행한다.
                    if(CampaignInput.Replay)Debug.Log("FIELD STRIKE "+stage.chapter+" element "+element+" target "+enemy.mapColumn);
#endif
                    // 'element==2 && !splashing'일 때 뒤쪽 갱신을 건너뛰고 현재 호출을 끝낸다.
                    if(element==2 && !splashing){StartRipple();return;}
                }
            }
            // 'waterTarget && Vector2.Distance(position,waterTarget.transform.position)<.06f'이 성립할 때 이 분기의 처리를 실행한다.
            if(waterTarget && Vector2.Distance(position,waterTarget.transform.position)<.06f)
            {
                waterTarget.Cool();
                Cancel();
            }
        }

        // 무기 종류와 공격 진행도에 맞게 무기의 위치와 자세를 갱신한다.
        private Vector2 PoseWeapon()
        {
            float p=age/lifetime;
            // 화면 표현 계산에 쓸 중간값이나 참조를 현재 호출에 보관한다.
            int frame=p<.23f?0:p<.46f?1:p<.70f?2:3;
            // 하나의 상태나 종류에 따라 여러 동작 중 현재 경우를 고른다.
            switch(swingStyle)
            {
                case 4:
                case 5:
                    return ThrowWeapon(p,frame);
                case 1:
                {
                    float load=Ease(0,.20f,p);
                    float punch=Ease(.20f,.42f,p)*(1-Ease(.51f,.94f,p));
                    var grip=Hand(.13f-.12f*load+.43f*punch,.60f+.025f*punch);
                    return Mount(grip,-3+4*punch,.66f+.12f*punch,.79f,new Vector2(24f/23,0),frame);
                }
                case 2:return PoseWaterWhip(p);
                case 3:
                {
                    float rake=Ease(.18f,.43f,p);
                    float tuck=Ease(.56f,.94f,p);
                    var grip=Hand(.18f+.23f*rake*(1-tuck),.64f+.04f*(1-rake));
                    return Mount(grip,Mathf.Lerp(48,-12,rake)+15*tuck,.82f,.84f,new Vector2(25f/23,0),frame);
                }
                case 6:
                {
                    float brace=Ease(0,.25f,p);
                    float bash=Ease(.26f,.48f,p)*(1-Ease(.59f,.95f,p));
                    var grip=Hand(.19f-.08f*brace+.51f*bash,.61f);
                    return Mount(grip,-8+10*bash,.88f,.90f,new Vector2(15f/23,0),frame);
                }
                default:
                {
                    float slash=Ease(.16f,.72f,p);
                    float settle=Ease(.73f,1,p);
                    float load=Mathf.Sin(Mathf.PI*Mathf.Clamp01(p/.22f));
                    float drive=Mathf.Sin(slash*Mathf.PI*.55f)*(1-settle);
                    Vector2 wrist=new Vector2(.20f+.21f*drive-.09f*load,.52f);
                    Vector2 midway=new Vector2(.98f,1.02f);
                    Vector2 blade=Vector2.Lerp(Vector2.Lerp(new Vector2(.32f,.82f),midway,slash),
                        Vector2.Lerp(midway,new Vector2(.77f,.34f),slash),slash)-wrist;
                    // 화면 표현 계산에 쓸 중간값이나 참조를 현재 호출에 보관한다.
                    float angle=Mathf.Atan2(blade.y,Mathf.Max(.08f,blade.x))*Mathf.Rad2Deg;
                    return Mount(Hand(wrist.x,wrist.y),angle,Mathf.Clamp(blade.magnitude,.48f,1.2f)/.87f,1,new Vector2(.87f,0),frame);
                }
            }
        }

        // 채찍 중간 지점을 포함한 궤적과 화면 표현을 갱신한다.
        private Vector2 PoseWaterWhip(float phase)
        {
            // 화면 표현 계산에 쓸 중간값이나 참조를 현재 호출에 보관한다.
            int frame=WaterLashArt.FrameAt(phase);
            float cock=Ease(0,.18f,phase)*(1-Ease(.24f,.45f,phase));
            float snap=Ease(.25f,.45f,phase)*(1-Ease(.69f,.96f,phase));
            Vector2 grip=Hand(.22f-.07f*cock+.08f*snap,.65f+.19f*cock-.02f*snap);

            // Scale stays at its native size in open space. Near terrain the
            // loop has to fit too: a wrist-to-tip ray alone can miss the crest.
            float clearance=1f;
            var knots=WaterLashArt.Knots(frame);
            // 개수나 순서, 인덱스가 필요한 처리이므로 지정한 범위에서 반복한다.
            for(int i=1;i<knots.Length-1;i++)
            {
                Vector2 ray=new Vector2(knots[i].x*facing,knots[i].y)*WaterLashArt.PixelSize;
                float extent=ray.magnitude;
                float distance=OpenReach(grip,ray/extent,extent);
                // 'distance<extent'이 성립할 때 이 분기의 처리를 실행한다.
                if(distance<extent)clearance=Mathf.Min(clearance,Mathf.Max(0,distance-.025f)/extent);
            }
            return Mount(grip,0,clearance,clearance,WaterLashArt.Tip(frame),frame);
        }

        private static float Ease(float start,float end,float phase)
            => Mathf.SmoothStep(0,1,Mathf.InverseLerp(start,end,phase));

        private Vector2 Hand(float x,float y)
        {
            Vector2 wrist=stage.Body.position+new Vector2(0,y);
            float reach=OpenReach(wrist,Vector2.right*facing,x);
            // 'reach<x'이 성립할 때 이 분기의 처리를 실행한다.
            if(reach<x)reach=Mathf.Max(0,reach-.025f);
            return wrist+Vector2.right*(facing*reach);
        }

        private Vector2 Mount(Vector2 grip,float angle,float length,float thickness,Vector2 tip,int frame)
        {
            var rotation=Quaternion.Euler(0,0,angle*facing);
            Vector2 offset=rotation*new Vector3(tip.x*facing*length,tip.y*thickness);
            float extent=offset.magnitude;
            // 'extent>.001f'이 성립할 때 이 분기의 처리를 실행한다.
            if(extent>.001f)
            {
                float clear=OpenReach(grip,offset/extent,extent);
                // 'clear<extent'이 성립할 때 이 분기의 처리를 실행한다.
                if(clear<extent)
                {
                    float trim=Mathf.Max(0,clear-.025f)/extent;
                    // 판정 크기 처리에 사용할 length의 상태를 갱신한다.
                    length*=trim;
                    thickness*=trim;
                    offset*=trim;
                }
            }
            transform.SetPositionAndRotation(grip,rotation);
            // 화면 표현 처리에 사용할 transform.localScale의 상태를 갱신한다.
            transform.localScale=new Vector3(facing*length,thickness,1);
            ink.sortingOrder=6;
            // 화면 표현 처리에 사용할 ink.sprite의 상태를 갱신한다.
            ink.sprite=CombatEffectArt.MeleeWeapon(swingStyle,frame);
            return grip+offset;
        }

        // 무기가 떨어져 나가 움직이는 공격 표현을 진행한다.
        private Vector2 ThrowWeapon(float p,int frame)
        {
            bool hooked=swingStyle==5;
            float launch=strokes[swingStyle].release;
            float apex=hooked?.62f:.57f;
            float outward=Ease(launch,apex,p);
            float inward=Ease(apex,.96f,p);
            Vector2 hand=Hand(.22f+.12f*outward*(1-inward),hooked?.44f:.70f);
            // '!released && p>=launch'이 성립할 때 이 분기의 처리를 실행한다.
            if(!released && p>=launch)
            {
                released=true;
                previousHead=releasePoint=hand;
                float ray=OpenReach(hand,Vector2.right*facing,hooked?2.80f:2.67f);
                float margin=hooked?.86f:.43f;
                // 위치 또는 방향 처리에 사용할 turnPoint의 상태를 갱신한다.
                turnPoint=hand+Vector2.right*(facing*Mathf.Max(0,ray-margin));
            }
            Vector2 head=hand;
            // 'released'이 성립할 때 이 분기의 처리를 실행한다.
            if(released)
            {
                head=p<apex?Vector2.Lerp(releasePoint,turnPoint,outward):Vector2.Lerp(turnPoint,hand,inward);
                float flight=p<apex?outward:inward;
                head.y+=Mathf.Sin(flight*Mathf.PI)*(p<apex?(hooked?.26f:.16f):(hooked?-.12f:-.14f));
                // 'hooked'이 성립할 때 이 분기의 처리를 실행한다.
                if(hooked)
                {
                    Vector2 tether=head-hand;
                    // 'tether.sqrMagnitude>.00001f'이 성립할 때 이 분기의 처리를 실행한다.
                    if(tether.sqrMagnitude>.00001f)
                        head=hand+tether.normalized*OpenReach(hand,tether.normalized,tether.magnitude);
                }
                // A loose shuriken keeps its release point while the owner runs.
                // Test its actual path, including the trip back to the moving hand.
                // 진행 단계 계산에 쓸 중간값이나 참조를 현재 호출에 보관한다.
                Vector2 step=head-previousHead;
                // 'step.sqrMagnitude>.00001f'이 성립할 때 이 분기의 처리를 실행한다.
                if(step.sqrMagnitude>.00001f)
                {
                    float distance=step.magnitude;
                    float clear=OpenReach(previousHead,step/distance,distance);
                    // 'clear<distance'이 성립할 때 이 분기의 처리를 실행한다.
                    if(clear<distance)head=previousHead+step*(Mathf.Max(0,clear-.025f)/distance);
                }
                previousHead=head;
            }
            // 화면 표현 계산에 쓸 중간값이나 참조를 현재 호출에 보관한다.
            float angle=hooked?Mathf.Lerp(24,-18,outward)+52*inward:Mathf.Lerp(12,-690,Mathf.InverseLerp(launch,.96f,p));
            // Contact rides the forward hook, including the low point as it
            // turns back. The spine above it should not be the only way to hit.
            Vector2 tip=hooked?new Vector2(21f/23,3f/23):Vector2.zero;
            // 접촉이나 명중 계산에 쓸 중간값이나 참조를 현재 호출에 보관한다.
            Vector2 contact=Mount(head,angle,hooked?.83f:.84f,hooked?.83f:.84f,tip,frame);
            // 'hooked'이 성립할 때 이 분기의 처리를 실행한다.
            if(hooked)DrawChain(hand,head,Mathf.Sin(Mathf.PI*(p<apex?outward:inward))*.10f);
            return contact;
        }

        // Three tiled strips make one sagging run of small iron links. Their two
        // endpoints remain attached to the wrist and the eye of the moving sickle.
        // 사슬의 점들을 연결해 길이와 굴곡을 보여준다.
        private void DrawChain(Vector2 hand,Vector2 eye,float slack)
        {
            // 'chain==null'이 성립할 때 이 분기의 처리를 실행한다.
            if(chain==null)
            {
                // '!chainLinks'이 성립할 때 이 분기의 처리를 실행한다.
                if(!chainLinks)chainLinks=MakeChainLinks();
                chain=new SpriteRenderer[3];
                // 개수나 순서, 인덱스가 필요한 처리이므로 지정한 범위에서 반복한다.
                for(int i=0;i<chain.Length;i++)
                {
                    var strip=new GameObject("Chain links").AddComponent<SpriteRenderer>();
                    strip.transform.SetParent(transform,false);
                    // 화면 표현 처리에 사용할 strip.sprite의 상태를 갱신한다.
                    strip.sprite=chainLinks;
                    strip.drawMode=SpriteDrawMode.Tiled;
                    strip.sortingOrder=5;
                    chain[i]=strip;
                }
            }
            Vector2 from=hand;
            // 개수나 순서, 인덱스가 필요한 처리이므로 지정한 범위에서 반복한다.
            for(int i=0;i<chain.Length;i++)
            {
                float t=(i+1f)/chain.Length;
                Vector2 to=Vector2.Lerp(hand,eye,t)+Vector2.down*(4*t*(1-t)*slack);
                var strip=chain[i];
                strip.enabled=(eye-hand).sqrMagnitude>.0225f && Mathf.Abs(transform.localScale.x)>.02f;
                // 'strip.enabled'이 성립할 때 이 분기의 처리를 실행한다.
                if(strip.enabled)
                {
                    Vector2 a=transform.InverseTransformPoint(from), b=transform.InverseTransformPoint(to);
                    Vector2 span=b-a;
                    // 위치 또는 방향 처리에 사용할 strip.transform.localPosition의 상태를 갱신한다.
                    strip.transform.localPosition=a;
                    strip.transform.localRotation=Quaternion.Euler(0,0,Mathf.Atan2(span.y,span.x)*Mathf.Rad2Deg);
                    // 판정 크기 처리에 사용할 strip.size의 상태를 갱신한다.
                    strip.size=new Vector2(span.magnitude,4f/23);
                }
                from=to;
            }
        }

        private static Sprite MakeChainLinks()
        {
            var rim=new Color32(41,32,54,255);
            var steel=new Color32(123,105,148,255);
            var shine=new Color32(201,183,210,255);
            var clear=new Color32(0,0,0,0);
            var texture=new Texture2D(6,4,TextureFormat.RGBA32,false){filterMode=FilterMode.Point,wrapMode=TextureWrapMode.Repeat};
            texture.SetPixels32(new[]{
                clear,rim,rim,rim,clear,clear, rim,steel,clear,steel,rim,rim,
                rim,shine,steel,steel,rim,steel, clear,rim,rim,rim,clear,clear
            });
            texture.Apply(false,true);
            return Sprite.Create(texture,new Rect(0,0,6,4),new Vector2(0,.5f),23,0,SpriteMeshType.FullRect);
        }

        // 공격 진행도에 따라 어느 범위까지 도달하는지 계산한다.
        private float OpenReach(Vector2 start,Vector2 direction,float reach)
        {
            // 현재 위치와 판정 모양을 바탕으로 공간을 검사한 결과를 보관한다.
            var hit=Physics2D.Raycast(start,direction,reach,platformMask);
            return hit.collider?hit.distance:reach;
        }

        private void StartRipple()
        {
            splashing=true;waterTarget=null;origin=position;age=0;lifetime=.18f;
            // 화면 표현 처리에 사용할 ink.sprite의 상태를 갱신한다.
            ink.sprite = CombatEffectArt.Frame(CombatEffectArt.Ripple, 0);
        }
    }
}
