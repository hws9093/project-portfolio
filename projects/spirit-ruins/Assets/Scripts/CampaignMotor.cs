// 면접 공부 · 플레이어의 이동 규칙을 한곳에서 결정한다. 입력 읽기(Update), 상태와 속도 계산(FixedUpdate), 접지 조회(HasFloor) 순서로 공부하면 된다.
// UnityEngine의 타입을 전체 이름 없이 사용한다.
using UnityEngine;

// 프로젝트 타입을 같은 이름의 다른 라이브러리 코드와 구분한다.
namespace SpiritRuins.Campaign
{
    [RequireComponent(typeof(Rigidbody2D), typeof(CapsuleCollider2D))]
    public sealed class CampaignMotor : MonoBehaviour
    {
        // Inspector에서 접지할 레이어를 지정한다. 플랫폼만 검사하도록 범위를 좁힐 수 있다.
        [SerializeField] private LayerMask groundLayers;
        // 한 캠페인 모터가 같은 8칸 배열을 계속 쓴다. readonly는 참조 변경을 막고 Cast가 원소를 채우는 것은 허용한다.
        private readonly RaycastHit2D[] groundHits = new RaycastHit2D[8];
        private Rigidbody2D body;
        private CapsuleCollider2D capsule;
        // 지면과 발 위치 관련 상태를 필드에 두어 다음 호출과 프레임에서도 읽는다.
        private ContactFilter2D groundFilter;
        // 점프 입력을 미리 눌렀거나 발판을 막 벗어난 경우에 허용할 시간이다.
        private const float JumpGraceSeconds = 0.1f;
        // 점프 시작 시 수직 속도에 넣는 값이다. 중력과 함께 점프 높이와 체공 시간을 결정한다.
        private const float JumpSpeed = 10.8f;
        // 점프 입력의 만료 시각이다. 착지 직전 입력을 다음 물리 틱에서 사용할 수 있게 한다.
        private float jumpBufferUntil;
        // 마지막으로 지면을 확인한 뒤 점프 자격을 유지할 때까지의 시각이다.
        private float groundJumpUntil;
        // 공중에 들어간 시각이다. 즉시 찍기가 시작되는 것을 막는 시간 조건에 사용한다.
        private float airborneSince;
        // 찍기 예고의 시작 시각이다. 음수면 준비 중인 찍기가 없다는 뜻이다.
        private float stompSince;
        // 누르고 있는 상태를 보관한다. 한 번 눌렀는지와 구분해 공중에서 찍기 시도를 감지한다.
        private bool jumpHeld;
        // 키를 뗐을 때 다음 물리 계산에서 상승 속도를 줄일 요청이다.
        private bool shortenJump;
        // 버퍼에 남은 점프가 실행되기도 전에 키를 뗐는지 기억한다. 착지 즉시 짧게 점프할 수 있다.
        private bool releasedBeforeJump;
        // 직전 물리 단계에 적용한 수직 속도다. 착지 강도와 적 밟기 판정이 이 값을 읽는다.
        private float previousVerticalSpeed;
        // 현재 상승이 일반 점프에서 시작했는지 추적한다. 다른 반동에는 짧은 점프 처리를 적용하지 않는다.
        private bool risingFromJump;
        // 현재 접지 상태를 물리 틱 간에 보관한다.
        private bool grounded;
        // 좌우 입력을 −1·0·1로 저장해 물리 단계에서 쓴다.
        private float horizontal;
        private float travelSpeed=7.2f;
        // 타이밍 관련 상태를 필드에 두어 다음 호출과 프레임에서도 읽는다.
        private float gustUntil;
        // 위치 또는 방향 관련 상태를 필드에 두어 다음 호출과 프레임에서도 읽는다.
        private int gustDirection;
        private bool upwardGust;
        // 여러 곳에서 기준을 일관되게 적용하도록 고정값에 이름을 붙인다.
        public const int MaxGustCharges = 3;
        // 여러 곳에서 기준을 일관되게 적용하도록 고정값에 이름을 붙인다.
        public const float GustRechargeSeconds = 3f;
        // 충전이 모두 회복될 게임 시각을 저장한다. 틱마다 별도 충전 수를 감소시킬 필요가 없다.
        private float gustFullAt;
        // 완충까지 남은 시간이다. 완충 뒤에는 0으로 제한한다.
        private float GustDebt => Mathf.Max(0f, gustFullAt - Time.time);
        // 남은 회복 시간을 한 칸의 충전 시간으로 나누어 아직 부족한 칸 수를 올림한다.
        public int GustCharges => Mathf.Clamp(MaxGustCharges - Mathf.CeilToInt(GustDebt / GustRechargeSeconds), 0, MaxGustCharges);
        // 완충까지의 시간에서 이후 칸들의 충전 시간을 빼서 바로 다음 칸까지의 시간만 구한다.
        public float NextGustChargeIn => GustCharges == MaxGustCharges ? 0f :
            GustDebt - (MaxGustCharges - GustCharges - 1) * GustRechargeSeconds;
        // 완충 시각을 과거로 보내 남은 충전 시간을 0으로 만든다.
        internal void RefillGust() => gustFullAt = 0f;
        // 타이밍 관련 상태를 필드에 두어 다음 호출과 프레임에서도 읽는다.
        private float knockbackUntil;
        private float knockbackSpeed;
        // 타이밍 관련 상태를 필드에 두어 다음 호출과 프레임에서도 읽는다.
        private float pushedUntil;
        // 위치 또는 방향 관련 상태를 필드에 두어 다음 호출과 프레임에서도 읽는다.
        private int pushDirection;
        // 진행 단계 관련 상태를 필드에 두어 다음 호출과 프레임에서도 읽는다.
        private Collider2D phaseWall;
        // 진행 단계 관련 상태를 필드에 두어 다음 호출과 프레임에서도 읽는다.
        private Vector2 phaseStart,phaseEnd;
        // 진행 단계 관련 상태를 필드에 두어 다음 호출과 프레임에서도 읽는다.
        private float phaseStarted;
        // Unity 객체의 bool 변환으로 유효한 통과 대상이 남아 있는지 읽는다.
        public bool Phasing => phaseWall;
        // 통과 중이거나 넉백 지속 중이면 입력 자유도를 제한한다.
        public bool ControlsLocked => phaseWall || Time.fixedTime<knockbackUntil;
        // 조작 잠금 해제, 이전 돌진 종료, 충전 보유의 세 조건을 모두 확인한다.
        public bool GustReady => !ControlsLocked && Time.fixedTime >= gustUntil && GustCharges > 0;
        // 다른 컴포넌트가 이전 발 기준을 읽게 하되 쓰기는 모터가 관리한다.
        public Vector2 PreviousFoot { get; private set; }
        // 호출자가 값을 읽는 시점에 오른쪽 식을 계산해 전달한다.
        public float StepVerticalSpeed => previousVerticalSpeed;

        // 피격이 입력·벽 통과보다 우선이다. 진행 중인 통과와 입력을 지우고 잠시 강제 속도를 준다.
        public void Knockback(int direction)
        {
            InterruptPhase();
            ClearInputs();
            // 지면과 발 위치 처리에 사용할 grounded의 상태를 갱신한다.
            grounded=false;
            knockbackSpeed=4.2f*direction;
            // 타이밍 처리에 사용할 knockbackUntil의 상태를 갱신한다.
            knockbackUntil=Time.fixedTime+.15f;
            // 속도 처리에 사용할 body.velocity의 상태를 갱신한다.
            body.velocity=new Vector2(knockbackSpeed,5f);
        }

        // 외부에서 받은 밀림 방향과 만료 시각을 기록한다. FixedUpdate에서 현재 이동 속도에 우선 적용한다.
        public void Push(int direction)
        {
            // 위치 또는 방향 처리에 사용할 pushDirection의 상태를 갱신한다.
            pushDirection=direction;
            // 타이밍 처리에 사용할 pushedUntil의 상태를 갱신한다.
            pushedUntil=Time.fixedTime+.15f;
        }

        // 벽 하나만 예외로 통과시킬 수 있는지 먼저 확인한다. 경로에 다른 벽이 있거나 안전한 착지면이 없으면 시작하지 않는다.
        public bool BeginPhase(Collider2D wall,Vector2 destination)
        {
            // '!grounded || phaseWall || !wall || Time.fixedTime<knockbackUntil'에 해당하면 기능이 성립할 조건이 아니므로 곧바로 실패로 끝낸다.
            if(!grounded || phaseWall || !wall || Time.fixedTime<knockbackUntil)return false;
            Vector2 start=body.position;
            Vector2 delta=destination-start;
            // 현재 위치와 판정 모양을 바탕으로 공간을 검사한 결과를 보관한다.
            var hits=Physics2D.CapsuleCastAll(start+capsule.offset,capsule.size-new Vector2(.05f,.12f),
                CapsuleDirection2D.Vertical,0,delta.normalized,delta.magnitude,groundLayers);
            // 현재 후보와 결과를 구분해서 처리하기 위해 컬렉션을 하나씩 순회한다.
            foreach(var hit in hits)
                // 'hit.collider!=wall && !hit.collider.usedByEffector && !hit.collider.isTrigger'에 해당하면 기능이 성립할 조건이 아니므로 곧바로 실패로 끝낸다.
                if(hit.collider!=wall && !hit.collider.usedByEffector && !hit.collider.isTrigger)return false;
            // 현재 위치와 판정 모양을 바탕으로 공간을 검사한 결과를 보관한다.
            var floor=Physics2D.Raycast(destination+Vector2.up*.14f,Vector2.down,.45f,groundLayers);
            // 표면 법선이 충분히 위로 향해야 도착할 때 설 수 있는 지면으로 본다.
            if(!floor.collider || floor.collider==wall || floor.normal.y<.65f)return false;
            // 진행 단계 처리에 사용할 phaseWall의 상태를 갱신한다.
            phaseWall=wall;
            // 진행 단계 처리에 사용할 phaseStart의 상태를 갱신한다.
            phaseStart=start;
            // 진행 단계 처리에 사용할 phaseEnd의 상태를 갱신한다.
            phaseEnd=new Vector2(destination.x,floor.point.y+.02f);
            // 진행 단계 처리에 사용할 phaseStarted의 상태를 갱신한다.
            phaseStarted=Time.fixedTime;
            // 통과 대상으로 선택된 한 벽과 플레이어의 충돌만 잠깐 끈다.
            Physics2D.IgnoreCollision(capsule,wall,true);
            ClearInputs();
            return true;
        }

        // 통과할 때 무시했던 해당 벽과의 충돌을 다시 켠 후 통과 상태를 비운다.
        private void InterruptPhase()
        {
            // 통과가 끝나거나 취소됐을 때 그 벽의 물리 충돌을 복원한다.
            if(phaseWall)Physics2D.IgnoreCollision(capsule,phaseWall,false);
            // 진행 단계 처리에 사용할 phaseWall의 상태를 갱신한다.
            phaseWall=null;
        }

        // 통과가 취소되면 지지면이 있던 진입점에 되돌리고 기존 속도를 제거한다.
        internal void UndoPassage(Vector2 entry)
        {
            InterruptPhase();
            // 위치 또는 방향 처리에 사용할 body.position의 상태를 갱신한다.
            body.position=entry;
            // 속도 처리에 사용할 body.velocity의 상태를 갱신한다.
            body.velocity=Vector2.zero;
            // 지면과 발 위치 처리에 사용할 grounded의 상태를 갱신한다.
            grounded=true; // The passage can only start on a supported tile.
        }
        // 충전·조작 잠금·기존 돌진 시간을 검사해 돌진 가능 여부를 결정한다. 소비할 때마다 완충 시각을 3초 연장한다.
        public bool TryGust(int direction, bool upward = false)
        {
            // '!GustReady'에 해당하면 기능이 성립할 조건이 아니므로 곧바로 실패로 끝낸다.
            if (!GustReady) return false;
            // 이전 충전 대기열이 있다면 뒤에 3초를 추가한다. 완충 상태였다면 현재 시각부터 시작한다.
            gustFullAt = Mathf.Max(Time.time, gustFullAt) + GustRechargeSeconds;
            upwardGust = upward;
            // 'upward'이 성립할 때 이 분기의 처리를 실행한다.
            if(upward)
            {
                // 지면과 발 위치 처리에 사용할 grounded의 상태를 갱신한다.
                grounded = false;
                IsStomping = risingFromJump = false;
                // 점프한 직후에는 직전 지면 유예로 연달아 떠오를 수 없도록 자격을 소비한다.
                stompSince = jumpBufferUntil = groundJumpUntil = -1f;
            }
            // 위치 또는 방향 처리에 사용할 gustDirection의 상태를 갱신한다.
            gustDirection = direction;
            // 타이밍 처리에 사용할 gustUntil의 상태를 갱신한다.
            gustUntil = Time.fixedTime + 0.24f;
            return true;
        }

        // 호출자가 값을 읽는 시점에 오른쪽 식을 계산해 전달한다.
        public bool IsGrounded => grounded;
        // 이 상태를 읽고 쓸 수 있는 자동 구현 속성이다.
        public bool FeatherReady { get; set; }
        // 타이밍 관련 상태를 필드에 두어 다음 호출과 프레임에서도 읽는다.
        private float glideUntil;
        // 호출자가 값을 읽는 시점에 오른쪽 식을 계산해 전달한다.
        public bool IsFeatherGliding=>Time.fixedTime<glideUntil;
        // 외부에서는 읽을 수 있고 쓰기는 내부에서만 하도록 상태 변경 위치를 제한한다.
        public bool IsBraking { get; private set; }
        // 외부에서는 읽을 수 있고 쓰기는 내부에서만 하도록 상태 변경 위치를 제한한다.
        public bool IsStomping { get; private set; }
        // 호출자가 값을 읽는 시점에 오른쪽 식을 계산해 전달한다.
        public bool IsPreparingStomp => stompSince >= 0f && !IsStomping;
        // 사건이 발생하면 구독한 다른 코드에서 필요한 후속 처리를 할 수 있게 연결한다.
        public event System.Action<bool> Impact;
        internal void SetHomewardPace() => travelSpeed=2.4f;

        // 같은 GameObject의 물리 컴포넌트를 찾아 보관하고 이동·접지에 필요한 초기 설정을 한다.
        private void Awake()
        {
            // 매번 검색하는 대신 물리 몸체 참조를 초기화 때 가져온다.
            body = GetComponent<Rigidbody2D>();
            // 고정 물리 틱 사이의 화면 위치를 보간해 렌더링이 부드럽게 보이도록 한다.
            body.interpolation = RigidbodyInterpolation2D.Interpolate;
            // 접지 검사와 벽 통과에 실제 몸의 캡슐 모양을 사용한다.
            capsule = GetComponent<CapsuleCollider2D>();
            // 벽·바닥 충돌로 플레이어 몸이 회전하며 조작 축이 뒤집히는 상황을 막는다.
            body.freezeRotation = true;
            // 기본 마찰과 반발을 0으로 두어 스크립트가 정한 감속과 튕김 속도가 조작감의 기준이 되게 한다.
            capsule.sharedMaterial = new PhysicsMaterial2D("Campaign movement") {friction=0f,bounciness=0f};
            // 빠른 이동에서 틱 사이에 얇은 면을 지나치는 문제를 줄이기 위해 연속 충돌 검사를 쓴다.
            body.collisionDetectionMode=CollisionDetectionMode2D.Continuous;
            // 기본 y 중력에 배율을 곱해 약 27의 하향 가속도를 맞춘다. 분모 하한은 0으로 나누는 것을 막는다.
            body.gravityScale = 27f / Mathf.Max(0.01f, -Physics2D.gravity.y);
            // 별도 레이어가 지정되지 않은 경우 기본 Platform 레이어를 쓴다.
            if (groundLayers.value == 0)
                // 지면과 발 위치 처리에 사용할 groundLayers의 상태를 갱신한다.
                groundLayers = LayerMask.GetMask("Platform");
            groundFilter.SetLayerMask(groundLayers);
            // 통과 가능한 트리거를 지지면으로 세지 않는다.
            groundFilter.useTriggers = false;
            ClearInputs();
        }

        // 버퍼 입력, 방향 입력, 찍기 상태를 없앤다. 일시 정지나 피격 뒤 이전 입력으로 움직이는 것을 막는다.
        private void ClearInputs()
        {
            // 점프한 직후에는 직전 지면 유예로 연달아 떠오를 수 없도록 자격을 소비한다.
            jumpBufferUntil = groundJumpUntil = -1f;
            stompSince = -1f;
            horizontal = 0f;
            // 입력과 점프 처리에 사용할 jumpHeld의 상태를 갱신한다.
            jumpHeld = shortenJump = releasedBeforeJump = risingFromJump = IsStomping = IsBraking = false;
        }

        // 컴포넌트가 꺼질 때 벽과의 충돌을 복구하고 누적된 입력을 비운다.
        private void OnDisable(){InterruptPhase();ClearInputs();}

        // 체크포인트 복귀 시 이동 상태와 관련 시각을 초기화한다. 충전량을 나타내는 완충 시각은 여기서 유지된다.
        public void ResetAtCheckpoint()
        {
            ClearInputs();
            InterruptPhase();
            // 지면과 발 위치 처리에 사용할 grounded의 상태를 갱신한다.
            grounded = false;
            // 타이밍 처리에 사용할 glideUntil의 상태를 갱신한다.
            glideUntil=0;
            // 타이밍 처리에 사용할 gustUntil의 상태를 갱신한다.
            gustUntil = previousVerticalSpeed = knockbackUntil = pushedUntil = 0f;
            // Stage.Awake positions the hero before Unity necessarily calls this component's Awake.
            // 지면과 발 위치 처리에 사용할 PreviousFoot의 상태를 갱신한다.
            PreviousFoot=body ? body.position : (Vector2)transform.position;
            airborneSince = Time.fixedTime;
        }

        // 렌더 프레임에 발생하는 눌림·뗌 이벤트를 기록한다. 다음 물리 틱에서 사용할 입력도 함께 저장한다.
        private void Update()
        {
            // | ControlsLocked)|일시 정지 중이나 조작이 잠긴 동안에는 방금 누른 입력을 모아 두지 않도록 빠져나간다.
            if (Time.timeScale == 0f || ControlsLocked)
            {
                ClearInputs();
                return;
            }
            // 현재 화면 프레임의 좌우 입력을 저장해 다음 고정 물리 갱신이 읽을 수 있게 한다.
            horizontal = CampaignInput.Axis();
            // 한 번 눌린 순간과 계속 누른 상태를 분리한다. 찍기는 후자를 읽는다.
            jumpHeld = CampaignInput.Hold(CampaignAction.Jump);
            // 'CampaignInput.Down(CampaignAction.Jump)'이 성립할 때 이 분기의 처리를 실행한다.
            if (CampaignInput.Down(CampaignAction.Jump))
            {
                // 키를 누른 프레임부터 0.1초간 점프 요청을 사용하도록 마감 시각을 저장한다.
                jumpBufferUntil = Time.time + JumpGraceSeconds;
                // 입력과 점프 처리에 사용할 releasedBeforeJump의 상태를 갱신한다.
                releasedBeforeJump = false;
                // 현재 표시를 지운다. Update에서는 새 입력이 이전 해제 요청을 물려받지 않게 하고, FixedUpdate에서는 처리한 요청을 한 번만 사용한다.
                shortenJump = false;
            }
            // 'CampaignInput.Up(CampaignAction.Jump)'이 성립할 때 이 분기의 처리를 실행한다.
            if (CampaignInput.Up(CampaignAction.Jump))
            {
                // 키를 떼면 상승 속도를 줄일 수 있도록 다음 물리 틱에 요청 표시를 남긴다.
                shortenJump = true;
                // 키를 뗀 순간에도 버퍼가 살아 있다면 이후 실제 점프가 짧아지도록 기록한다.
                releasedBeforeJump = jumpBufferUntil >= Time.time;
            }
        }

        // 접지·점프·가속·특수 이동 순서로 속도를 계산한 후 물리 몸체에 적용한다.
        private void FixedUpdate()
        {
            float now = Time.fixedTime;
            // 지면과 발 위치 처리에 사용할 PreviousFoot의 상태를 갱신한다.
            PreviousFoot=body.position;
            // 'phaseWall'이 성립할 때 이 분기의 처리를 실행한다.
            if(phaseWall)
            {
                // 진행 단계 계산에 쓸 중간값이나 참조를 현재 호출에 보관한다.
                float progress=(now-phaseStarted)/.18f;
                // 'progress>=1'이 성립할 때 이 분기의 처리를 실행한다.
                if(progress>=1){body.position=phaseEnd;body.velocity=Vector2.zero;InterruptPhase();}
                else {body.MovePosition(Vector2.Lerp(phaseStart,phaseEnd,progress));return;}
            }
            // 이미 적용되어 있던 수평·수직 속도를 벡터로 읽고, 이 물리 틱의 변경을 그 복사 값에 계산한다.
            Vector2 velocity = body.velocity;
            // 'now<knockbackUntil'일 때 뒤쪽 갱신을 건너뛰고 현재 호출을 끝낸다.
            if(now<knockbackUntil){body.velocity=new Vector2(knockbackSpeed,velocity.y);return;}
            // 직전 접지를 보관해야 이번 틱이 착지인지, 발판에서 떨어진 순간인지 구별할 수 있다.
            bool wasGrounded = grounded;
            // 상승 중 발밑 플랫폼을 검출했다고 곧바로 착지로 판정하지 않기 위해 속도도 확인한다.
            grounded = velocity.y <= 0.1f && HasFloor();
            // 'grounded'이 성립할 때 이 분기의 처리를 실행한다.
            if (grounded)
            {
                // 이전 틱에서 충분히 빠르게 내려오다가 이번 틱에 착지했을 때만 강한 충격을 알린다.
                if (!wasGrounded && previousVerticalSpeed < -4f)
                    // 등록된 이벤트 수신자에게 현재 착지가 찍기였는지 전달한다. 구독자가 없어도 안전하다.
                    Impact?.Invoke(IsStomping);
                // 지면에 있는 틱마다 점프 자격의 종료 시각을 갱신한다. 발판을 벗어난 뒤에는 마지막 값이 남는다.
                groundJumpUntil = now + JumpGraceSeconds;
                stompSince = -1f;
                IsStomping = false;
            }
            else if (wasGrounded)
                airborneSince = now;

            // 물리 틱 현재 시각이 입력 마감 시각 이내인지 확인한다.
            bool hasBufferedJump = now <= jumpBufferUntil;
            // 지금 접지했거나 발판을 막 벗어난 경우인지 마감 시각으로 확인한다.
            bool canJumpFromGround = now <= groundJumpUntil;
            // 유효한 입력과 지면 점프 자격을 함께 확인한다. 각각 다른 시각에 기록됐어도 두 유효 구간이 겹치면 점프할 수 있다.
            if (hasBufferedJump && canJumpFromGround)
            {
                // 기존 낙하·상승 속도를 점프 초기 속도로 덮는다. 수평 속도는 아래 이동 계산에서 따로 다룬다.
                velocity.y = JumpSpeed;
                // 지면과 발 위치 처리에 사용할 grounded의 상태를 갱신한다.
                grounded = false;
                // 입력과 점프 처리에 사용할 risingFromJump의 상태를 갱신한다.
                risingFromJump = true;
                airborneSince = now;

                // | releasedBeforeJump;|입력 버퍼가 소비되기 전에 키를 뗀 경우도 이번 점프의 높이 제한에 반영한다.
                shortenJump = shortenJump || releasedBeforeJump;
                // 입력과 점프 처리에 사용할 releasedBeforeJump의 상태를 갱신한다.
                releasedBeforeJump = false;
                // 이미 쓴 점프 입력을 다시 사용하지 못하도록 과거 시각으로 만든다.
                jumpBufferUntil = -1f;
                // 점프한 직후에는 직전 지면 유예로 연달아 떠오를 수 없도록 자격을 소비한다.
                groundJumpUntil = -1f;
            }
            // 아직 일반 점프로 상승하고 있고 현재 속도가 제한보다 높을 때만 높이를 줄인다.
            if (shortenJump && risingFromJump && velocity.y > 4.6f)
                // 상승 속도를 낮춰 더 일찍 최고점에 닿도록 만든다.
                velocity.y = 4.6f;
            // 현재 표시를 지운다. Update에서는 새 입력이 이전 해제 요청을 물려받지 않게 하고, FixedUpdate에서는 처리한 요청을 한 번만 사용한다.
            shortenJump = false;
            // 'velocity.y <= 0f'이 성립할 때 이 분기의 처리를 실행한다.
            if (velocity.y <= 0f)
                // 입력과 점프 처리에 사용할 risingFromJump의 상태를 갱신한다.
                risingFromJump = false;

            // 공중에서 키를 유지하고 충분히 떨어진 경우에만 찍기 준비를 시작한다. 공중에 있었던 시간과 준비 상태도 확인한다.
            if (!grounded && jumpHeld && velocity.y <= -2.4f && now - airborneSince >= 0.20f && stompSince < 0f)
                stompSince = now;
            // 짧은 준비 시간이 지난 뒤부터 실제 찍기 상태를 적용한다.
            if (stompSince >= 0f && now - stompSince >= 0.04f)
                IsStomping = true;
            // 입력 방향으로 목표 수평 속도를 구한다. 찍기 중에는 최고 수평 속도를 낮춘다.
            float target = horizontal * (IsStomping ? Mathf.Min(5.8f,travelSpeed) : travelSpeed);
            // 지상에서 일정 속도로 이동하면서 입력이 없거나 속도와 반대 방향일 때 제동 상태로 본다.
            IsBraking = grounded && Mathf.Abs(velocity.x) > .85f && velocity.x * horizontal <= 0f;
            // 지상보다 공중에서 속도를 천천히 바꿔 공중 조작을 약하게 만든다.
            float acceleration = grounded ? 44f : 27f;
            // 'horizontal == 0f'이 성립할 때 이 분기의 처리를 실행한다.
            if (horizontal == 0f)
                // 방향키를 뗐을 때 지상에서는 빨리 멈추고 공중에서는 기존 속도를 더 유지한다.
                acceleration = grounded ? 60f : 6f;
            // 수평 속도와 방향 입력의 부호가 반대이면 방향을 전환하려는 입력이다.
            else if (grounded && velocity.x * horizontal < 0f)
                // 지상에서 뒤로 입력하면 일반 가속보다 큰 값으로 반대 방향 반응을 빠르게 만든다.
                acceleration = 72f;
            // 한 틱에 가속도 곱하기 시간 간격만큼 목표 속도에 다가가며 목표 값을 넘기지 않는다.
            velocity.x = Mathf.MoveTowards(velocity.x, target, acceleration * Time.fixedDeltaTime);
            // 'now < gustUntil'이 성립할 때 이 분기의 처리를 실행한다.
            if (now < gustUntil)
            {
                // 'upwardGust'이 성립할 때 이 분기의 처리를 실행한다.
                if(upwardGust)
                {
                    // 속도 처리에 사용할 velocity.x의 상태를 갱신한다.
                    velocity.x = horizontal * 3f;
                    // 속도 처리에 사용할 velocity.y의 상태를 갱신한다.
                    velocity.y = 10.5f;
                    IsStomping = false;
                    stompSince = -1f;
                }
                else velocity.x = gustDirection * 15f;
            }
            else if(gustUntil>0){velocity.x=Mathf.Clamp(velocity.x,-7.2f,7.2f);gustUntil=0;}
            // 'now<pushedUntil'이 성립할 때 이 분기의 처리를 실행한다.
            if(now<pushedUntil)velocity.x=8*pushDirection;
            // Physics2D applies one gravity step after FixedUpdate. Set the
            // pre-simulation value so actual motion respects the terminal speed.
            // 다음 시뮬레이션 단계에서 Unity가 한 번 더 더할 수직 속도 변화량을 구한다.
            float gravityStep=Physics2D.gravity.y*body.gravityScale*Time.fixedDeltaTime;
            // 'grounded || IsStomping'이 성립할 때 이 분기의 처리를 실행한다.
            if(grounded || IsStomping)glideUntil=0;
            else if(FeatherReady && velocity.y<-.2f && !IsFeatherGliding)
            {
                // 타이밍 처리에 사용할 FeatherReady의 상태를 갱신한다.
                FeatherReady=false;
                // 타이밍 처리에 사용할 glideUntil의 상태를 갱신한다.
                glideUntil=now+.70f;
            }
            // 깃털 활공 중에는 낙하 속도의 크기를 더 작게 제한한다.
            float fallLimit=IsFeatherGliding?3f:15f;
            // 시뮬레이션에서 더해질 중력분을 먼저 상쇄해 적용 이후의 찍기·낙하 속도가 제한에 맞게 한다.
            velocity.y = IsStomping ? -18f-gravityStep : Mathf.Max(velocity.y, -fallLimit-gravityStep);
            // 지역 벡터에서 계산을 끝낸 뒤 물리 몸체에 최종 속도를 한 번 반영한다.
            body.velocity = velocity;
            // 다음 물리 틱과 접촉 판정이 참조할 수직 속도를 기록한다.
            previousVerticalSpeed = velocity.y;
        }

        // 캡슐 모양을 바로 아래로 이동시켜 닿을 면을 찾고, 법선이 충분히 위쪽을 향할 때 지면으로 인정한다.
        private bool HasFloor()
        {
            // 밑으로 0.08 유닛 검사한다. 필터를 통과한 결과를 기존 배열에 쓰며 실제 개수를 받는다.
            int count = capsule.Cast(Vector2.down, groundFilter, groundHits, 0.08f);
            // 개수나 순서, 인덱스가 필요한 처리이므로 지정한 범위에서 반복한다.
            for (int i = 0; i < count; i++)
                // 충돌 면의 법선이 충분히 위를 향해야 바닥으로 인정한다. 벽과 매우 가파른 면을 거르는 기준이다.
                if (groundHits[i].normal.y >= 0.65f)
                    return true;
            return false;
        }

        // 적을 밟고 다시 뜰 때 공격 종류에 맞는 상승 속도를 주고 이전 점프 상태를 소비한다.
        public void Rebound(bool enhanced)
        {
            // 피해와 체력 계산에 쓸 중간값이나 참조를 현재 호출에 보관한다.
            float strength = enhanced ? 14.5f : IsStomping ? 12.8f : 7.6f;
            // 'IsStomping'이 성립할 때 이 분기의 처리를 실행한다.
            if (IsStomping) Impact?.Invoke(true);
            // 속도 처리에 사용할 body.velocity의 상태를 갱신한다.
            body.velocity = new Vector2(body.velocity.x, strength);
            previousVerticalSpeed = strength;
            // 지면과 발 위치 처리에 사용할 grounded의 상태를 갱신한다.
            grounded = risingFromJump = IsStomping = false;
            airborneSince = Time.fixedTime;
            // 지면과 발 위치 처리에 사용할 groundJumpUntil의 상태를 갱신한다.
            groundJumpUntil = jumpBufferUntil = stompSince = -1f;
        }

        // 껍질이 있는 적과 튕길 때 공통 반동 처리를 사용하고 위쪽 속도는 별도로 고정한다.
        public void ReboundFromShell()
        {
            Rebound(false);
            // 속도 처리에 사용할 body.velocity의 상태를 갱신한다.
            body.velocity=new Vector2(body.velocity.x,6);
        }
    }
}
