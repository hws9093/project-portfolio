// 면접 공부 · 일반 적의 체력과 접촉 판정이다. 이동 AI는 CampaignEnemyBrain의 상태 전환에서 처리한다.
// UnityEngine의 타입을 전체 이름 없이 사용한다.
using UnityEngine;

// 프로젝트 타입을 같은 이름의 다른 라이브러리 코드와 구분한다.
namespace SpiritRuins.Campaign
{
    // partial로 나뉜 파일들이 컴파일 시 하나의 클래스로 합쳐진다.
    public sealed partial class CampaignEnemy : MonoBehaviour
    {
        public CampaignStage stage;
        // 정령이나 속성 관련 상태를 필드에 두어 다음 호출과 프레임에서도 읽는다.
        public int health=50, element, mapColumn;
        public bool training;
        public CampaignEncounter encounter;
        // Indexed by defender: neutral, earth, water, fire, wind, dark, light.
        // 공격 관련 상태를 필드에 두어 다음 호출과 프레임에서도 읽는다.
        private static readonly int[] StrongAttacker = { 0, 4, 1, 2, 3, 6, 5 };
        // 방어 속성을 받아 약점을 찌르는 공격 속성을 돌려준다.
        public static int WeaknessOf(int defense) => StrongAttacker[defense];
        // 피해와 체력 관련 상태를 필드에 두어 다음 호출과 프레임에서도 읽는다.
        private int remaining;
        // 접촉이나 명중 관련 상태를 필드에 두어 다음 호출과 프레임에서도 읽는다.
        private float lastHit, previousTop, defeatAt,contactGrace;
        private Vector2 origin;
        private Animator animator;
        private SpriteRenderer skin, echo;
        private static Material fieldPalette;
        // 접촉이나 명중 관련 상태를 필드에 두어 다음 호출과 프레임에서도 읽는다.
        private BoxCollider2D hitbox;
        private bool flyer, soldier, bat;
        // 식별과 필터 관련 상태를 필드에 두어 다음 호출과 프레임에서도 읽는다.
        private int solidMask;
        // 호출자가 값을 읽는 시점에 오른쪽 식을 계산해 전달한다.
        private bool Shell => !soldier && !flyer && element==1;

        // 무속성·약점·저항·일반 조합을 순서대로 분기해 기본 피해를 계산한다.
        public static int Damage(int attackElement, int targetElement)
        {
            // 'attackElement == 0 || targetElement == 0'이 성립할 때 이 분기의 처리를 실행한다.
            if (attackElement == 0 || targetElement == 0) return 100;
            // 'attackElement == WeaknessOf(targetElement)'이 성립할 때 이 분기의 처리를 실행한다.
            if (attackElement == WeaknessOf(targetElement)) return 150;
            // 'attackElement == targetElement || targetElement == WeaknessOf(attackElement)'이 성립할 때 이 분기의 처리를 실행한다.
            if (attackElement == targetElement || targetElement == WeaknessOf(attackElement)) return 75;
            return 100;
        }

        // 처음 실행할 때 이 객체에 필요한 상태와 참조를 준비한다.
        private void Start()
        {
            origin=transform.position;
            animator=GetComponent<Animator>();
            // Flying prefabs animate their Visual and Aura children independently.
            var visible=transform.Find("Visual");
            skin=visible?visible.GetComponent<SpriteRenderer>():GetComponent<SpriteRenderer>();
            // 접촉이나 명중 처리에 사용할 hitbox의 상태를 갱신한다.
            hitbox=GetComponent<BoxCollider2D>();
            bat=name.Contains("Bat");
            flyer=bat || name.Contains("Bird");
            soldier=element>0 && name.Contains("Dragon");
            // '!flyer && !soldier && (element == 3 || element == 6)'이 성립할 때 이 분기의 처리를 실행한다.
            if (!flyer && !soldier && (element == 3 || element == 6))
            {
                // '!fieldPalette'이 성립할 때 이 분기의 처리를 실행한다.
                if (!fieldPalette)
                    fieldPalette = new Material(Resources.Load<Shader>("FieldCreaturePalette"));
                skin.sharedMaterial = fieldPalette;
                var palette = new MaterialPropertyBlock();
                skin.GetPropertyBlock(palette);
                palette.SetFloat("_Ember", element == 3 ? 1f : 0f);
                skin.SetPropertyBlock(palette);
            }
            // 식별과 필터 처리에 사용할 solidMask의 상태를 갱신한다.
            solidMask=LayerMask.GetMask("Platform");
            // 'soldier && element==5'이 성립할 때 이 분기의 처리를 실행한다.
            if(soldier && element==5)
            {
                echo=new GameObject("False shadow").AddComponent<SpriteRenderer>();
                echo.transform.SetParent(transform,false);
                // 화면 표현 처리에 사용할 echo.color의 상태를 갱신한다.
                echo.color=new Color(.55f,.37f,.75f,.60f);
            }
            ResetEnemy();
        }

        private void Pose(string state)
        {
            // '!animator'일 때 뒤쪽 갱신을 건너뛰고 현재 호출을 끝낸다.
            if(!animator)return;
            // 식별과 필터 계산에 쓸 중간값이나 참조를 현재 호출에 보관한다.
            int key=Animator.StringToHash("Base Layer."+state);
            // 'animator.HasState(0,key)'이 성립할 때 이 분기의 처리를 실행한다.
            if(animator.HasState(0,key))animator.Play(key,0,0);
        }

        // 재시도할 때 적의 체력·접촉 상태·시작 위치를 회복한다.
        public void ResetEnemy()
        {
            // 'encounter && encounter.Cleared'일 때 뒤쪽 갱신을 건너뛰고 현재 호출을 끝낸다.
            if(encounter && encounter.Cleared){gameObject.SetActive(false);return;}
            // '!hitbox'일 때 뒤쪽 갱신을 건너뛰고 현재 호출을 끝낸다.
            if(!hitbox)return;
            // GameObject의 활성 상태를 바꿔 표시와 컴포넌트 동작을 갱신한다.
            gameObject.SetActive(true);
            // 'encounter && encounter.trap'이 성립할 때 이 분기의 처리를 실행한다.
            if(encounter && encounter.trap)encounter.trap.StopDischarge();
            // 피해와 체력 처리에 사용할 remaining의 상태를 갱신한다.
            remaining=Shell?75:health;
            // 접촉이나 명중 처리에 사용할 lastHit의 상태를 갱신한다.
            lastHit=float.NegativeInfinity;
            // 접촉이나 명중 처리에 사용할 contactGrace의 상태를 갱신한다.
            contactGrace=0;
            defeatAt=0;
            // 위치 또는 방향 처리에 사용할 transform.position의 상태를 갱신한다.
            transform.position=origin;
            skin.enabled=true;
            // 화면 표현 처리에 사용할 skin.color의 상태를 갱신한다.
            skin.color=Color.white;
            // 'echo'이 성립할 때 이 분기의 처리를 실행한다.
            if(echo)echo.enabled=false;
            // 접촉이나 명중 처리에 사용할 hitbox.enabled의 상태를 갱신한다.
            hitbox.enabled=true;
            previousTop=hitbox.bounds.max.y;
            ResetPatrol();
        }

        // 대상 상태와 스킬 피해 조건을 검사하고 실제 적용 여부를 호출자에게 알려준다.
        public bool ReceiveSpell(int attackElement,float multiplier=1)
        {
            // '!isActiveAndEnabled || remaining<=0 || !hitbox || !hitbox.enabled || Time.time<lastHit+.25f || attackElement<1 |...'이 성립할 때 이 분기의 처리를 실행한다.
            if(!isActiveAndEnabled || remaining<=0 || !hitbox || !hitbox.enabled ||
                Time.time<lastHit+.25f || attackElement<1 || attackElement>6)return false;
            // The intact shell resists ordinary ranged spells. Wind breaks it in one hit.
            // 피해와 체력 계산에 쓸 중간값이나 참조를 현재 호출에 보관한다.
            int damage=Shell && attackElement!=4?38:Damage(attackElement,element);
            ApplyDamage(Mathf.Max(1,Mathf.RoundToInt(damage*multiplier)),attackElement);
            return true;
        }

        // 대상 상태와 연속 타격 간격을 확인한 뒤 근접 피해를 적용한다.
        internal bool ReceiveMelee(int style=0)
        {
            // '!isActiveAndEnabled || remaining<=0 || !hitbox || !hitbox.enabled || Time.time<lastHit+.25f'에 해당하면 기능이 성립할 조건이 아니므로 곧바로 실패로 끝낸다.
            if(!isActiveAndEnabled || remaining<=0 || !hitbox || !hitbox.enabled || Time.time<lastHit+.25f)return false;
            ApplyDamage(Shell?30:65,style);
            return true;
        }

        // 체력을 줄이고 타격 피드백을 표시한다. 쓰러진 적의 추가 충돌과 진행 처리를 연결한다.
        private void ApplyDamage(int amount,int style=-1)
        {
            // 접촉이나 명중 처리에 사용할 lastHit의 상태를 갱신한다.
            lastHit=Time.time;
            int applied = Mathf.Min(remaining, amount * CampaignStage.PlayerDamageMultiplier);
            // 피해와 체력 처리에 사용할 remaining의 상태를 갱신한다.
            remaining -= applied;
            Bounds body = hitbox.bounds;
            stage.ShowDamage(this, applied, body.center, new Vector2(body.center.x, body.max.y + .12f));
            stage.PlayWeaponContact(false,style);
            // 'remaining>0'일 때 뒤쪽 갱신을 건너뛰고 현재 호출을 끝낸다.
            if(remaining>0)return;
            // 접촉이나 명중 처리에 사용할 hitbox.enabled의 상태를 갱신한다.
            hitbox.enabled=false;
            // 'echo'이 성립할 때 이 분기의 처리를 실행한다.
            if(echo)echo.enabled=false;
            // 'encounter'이 성립할 때 이 분기의 처리를 실행한다.
            if(encounter)encounter.GuardDefeated(this);
            Pose("Defeat");
            defeatAt=Time.time+.18f;
        }

        // 현 시점의 적 콜라이더가 플레이어와 겹치는지 검사한다. 이미 죽었거나 접촉 유예 중인 대상을 제외한다.
        internal bool Overlaps(Collider2D player) => isActiveAndEnabled && Time.time>=contactGrace && remaining>0 && hitbox && hitbox.enabled && hitbox.Distance(player).isOverlapped;

        // 하강 방향과 이전·현재 발 위치를 함께 검사해 적 위로 내려온 경우만 밟기 후보로 고른다.
        internal bool CrossedTop(CampaignMotor motor,Vector2 foot)
        {
            Bounds body=hitbox.bounds;
            return motor.StepVerticalSpeed<-.5f && motor.PreviousFoot.y>=previousTop-.08f &&
                foot.y<=body.max.y+.04f && foot.y>=body.max.y-.55f &&
                foot.x+.22f>=body.min.x && foot.x-.22f<=body.max.x;
        }

        // 호출자가 값을 읽는 시점에 오른쪽 식을 계산해 전달한다.
        internal float Top => hitbox.bounds.max.y;

        // 껍질, 찍기, 연속 타격 제한을 확인해 피해와 반동을 결정한다.
        internal void LandOn()
        {
            bool stomp=stage.Motor.IsStomping;
            // 접촉이나 명중 처리에 사용할 contactGrace의 상태를 갱신한다.
            contactGrace=Time.time+.22f;
            // 'Shell && !stomp'일 때 뒤쪽 갱신을 건너뛰고 현재 호출을 끝낸다.
            if(Shell && !stomp){stage.Motor.ReboundFromShell();return;}
            // 'Time.time<lastHit+.25f'일 때 뒤쪽 갱신을 건너뛰고 현재 호출을 끝낸다.
            if(Time.time<lastHit+.25f){stage.Motor.Rebound(false);return;}
            // 피해와 체력 계산에 쓸 중간값이나 참조를 현재 호출에 보관한다.
            int damage=stomp?Damage(stage.ActiveElement,element):50;
            stage.Bounce();
            ApplyDamage(damage);
        }

        // 첫 접촉에 캠페인 쪽의 공통 접촉 판정으로 넘긴다.
        private void OnTriggerEnter2D(Collider2D other)
        {
            // 'other.gameObject==stage.hero && hitbox && hitbox.enabled'이 성립할 때 이 분기의 처리를 실행한다.
            if(other.gameObject==stage.hero && hitbox && hitbox.enabled)
                stage.ResolveEnemyContact(other);
        }
        // 겹침이 이어지는 상황에서도 판단할 기회를 준다. Stage 쪽에서 물리 틱당 중복을 제한한다.
        private void OnTriggerStay2D(Collider2D other)
        {
            // 'other.gameObject==stage.hero && hitbox && hitbox.enabled'이 성립할 때 이 분기의 처리를 실행한다.
            if(other.gameObject==stage.hero && hitbox && hitbox.enabled)
                stage.ResolveEnemyContact(other);
        }
    }
}
