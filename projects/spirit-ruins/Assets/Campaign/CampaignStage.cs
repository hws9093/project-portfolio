// 면접 공부 · 씬의 여러 컴포넌트를 조정하는 CampaignStage의 중심 파일이다. 이동 물리는 CampaignMotor, 저장은 CampaignSaves와 CampaignRecord가 맡는다.
// UnityEngine의 타입을 전체 이름 없이 사용한다.
using UnityEngine;
// UnityEngine.SceneManagement의 타입을 전체 이름 없이 사용한다.
using UnityEngine.SceneManagement;
// UnityEngine.UI의 타입을 전체 이름 없이 사용한다.
using UnityEngine.UI;
// SpiritRuins.Title의 타입을 전체 이름 없이 사용한다.
using SpiritRuins.Title;

// 프로젝트 타입을 같은 이름의 다른 라이브러리 코드와 구분한다.
namespace SpiritRuins.Campaign
{
    // partial로 나뉜 파일들이 컴파일 시 하나의 클래스로 합쳐진다.
    public partial class CampaignStage : MonoBehaviour
    {
        // 게임 진행 위치 관련 상태를 필드에 두어 다음 호출과 프레임에서도 읽는다.
        public int chapter, length;
        // 게임 진행 위치 관련 상태를 필드에 두어 다음 호출과 프레임에서도 읽는다.
        public int[] checkpoints;
        public GameObject[] forms, spirits;
        public GameObject hero;
        public Text status;
        public Camera follow;
        public SpriteRenderer distantRuins;
        // 화면 표현 관련 상태를 필드에 두어 다음 호출과 프레임에서도 읽는다.
        private Color backdropRestColor;
        private float climaxFraming;
        public int unlockX;
        // 호출자가 값을 읽는 시점에 오른쪽 식을 계산해 전달한다.
        public int ActiveElement => equippedSpirit;
        // 확정된 체크포인트 상태를 복원하고 현장의 플레이어와 관련 객체 상태를 초기화한다.
        public void RestartCheckpoint()
        {
            // 화면 표현 처리에 사용할 respawnFrame의 상태를 갱신한다.
            respawnFrame=Time.frameCount;
            // 타이밍 처리에 사용할 hitKickUntil의 상태를 갱신한다.
            hitKickUntil=impulseDuration=cameraImpactUntil=0;
            // 타이밍 처리에 사용할 basicAttackReadyAt의 상태를 갱신한다.
            basicAttackReadyAt=0; swingBegan=float.NegativeInfinity;
            memoryAwaitingLanding=false;
            // 'Record.ending'일 때 뒤쪽 갱신을 건너뛰고 현재 호출을 끝낸다.
            if(Record.ending){ReturnToSiblingPath();return;}
#if UNITY_EDITOR
            // 'CampaignInput.Replay'이 성립할 때 이 분기의 처리를 실행한다.
            if(CampaignInput.Replay) Debug.Log("PLAYTHROUGH RETRY "+chapter+" "+body.position+" CP "+checkpoint);
#endif
            // 현재 후보와 결과를 구분해서 처리하기 위해 컬렉션을 하나씩 순회한다.
            foreach (var strike in GetComponentsInChildren<FieldStrike>()) strike.Cancel();
            // 현재 후보와 결과를 구분해서 처리하기 위해 컬렉션을 하나씩 순회한다.
            foreach (var volley in GetComponentsInChildren<CinderVolley>()) volley.Cancel();
            System.Array.Clear(skillReadyAt,0,skillReadyAt.Length);
            motor.RefillGust();
            traversingGust=false;
            // 타이밍 처리에 사용할 shadowEvadeUntil의 상태를 갱신한다.
            shadowEvadeUntil=gustGuardUntil=0;
            RestoreInventory();
            // 소지와 구매 처리에 사용할 Items의 상태를 갱신한다.
            Items=new System.Collections.Generic.List<string>(Record.itemsAtCheckpoint);
            // 현재 후보와 결과를 구분해서 처리하기 위해 컬렉션을 하나씩 순회한다.
            foreach(var pickup in GetComponentsInChildren<CampaignPickup>(true))pickup.Restore();
            // 현재 후보와 결과를 구분해서 처리하기 위해 컬렉션을 하나씩 순회한다.
            foreach(var hazard in GetComponentsInChildren<CampaignHazard>())Destroy(hazard.gameObject);
            // 현재 후보와 결과를 구분해서 처리하기 위해 컬렉션을 하나씩 순회한다.
            foreach(var device in devices)device.ResetDevice();
            // 현재 후보와 결과를 구분해서 처리하기 위해 컬렉션을 하나씩 순회한다.
            foreach(var gate in routeGates)gate.ResetAttempt();
            // 'arena'이 성립할 때 이 분기의 처리를 실행한다.
            if(arena)arena.ResetFight();
            PrepareKingAltar();
            ownedSpiritCount=Record.SpiritCount;equippedSpirit=Record.equipped;ApplySpiritForm();
            // 타이밍 처리에 사용할 safeUntil의 상태를 갱신한다.
            safeUntil=Time.time+.4f;
            Respawn();
            // 현재 후보와 결과를 구분해서 처리하기 위해 컬렉션을 하나씩 순회한다.
            foreach (var enemy in GetComponentsInChildren<CampaignEnemy>(true)) enemy.ResetEnemy();
        }
        public void RestoreTrainingTarget(CampaignEnemy enemy) => StartCoroutine(RestoreAfterDelay(enemy));
        // 여러 프레임에 걸쳐 단계를 진행할 수 있도록 코루틴으로 처리한다.
        private System.Collections.IEnumerator RestoreAfterDelay(CampaignEnemy enemy)
        {
            // 이 대기 단계가 끝나야 코루틴의 다음 처리를 진행한다.
            yield return new WaitForSeconds(1.2f);
            // 'enemy && !enemy.gameObject.activeSelf'이 성립할 때 이 분기의 처리를 실행한다.
            if (enemy && !enemy.gameObject.activeSelf) enemy.ResetEnemy();
        }
        // 게임 진행 위치 관련 상태를 필드에 두어 다음 호출과 프레임에서도 읽는다.
        private int checkpoint, equippedSpirit, ownedSpiritCount;
        // 화면 표현 관련 상태를 필드에 두어 다음 호출과 프레임에서도 읽는다.
        private GameObject visual, companion;
        private Rigidbody2D body;
        private CampaignMotor motor;
        // 시각 효과 관련 상태를 필드에 두어 다음 호출과 프레임에서도 읽는다.
        public GameObject landingEffect, stompEffect, vesselBreakEffect;
        // 정령이나 속성 관련 상태를 필드에 두어 다음 호출과 프레임에서도 읽는다.
        public GameObject[] spellEffects;
        private CampaignEnemy[] fieldEnemies;
        private CampaignBeacon[] beacons;
        // 외부에서는 읽을 수 있고 쓰기는 내부에서만 하도록 상태 변경 위치를 제한한다.
        internal CampaignSpikes[] FieldSpikes {get;private set;}
        // 통로와 장치 관련 상태를 필드에 두어 다음 호출과 프레임에서도 읽는다.
        private CampaignGate[] routeGates;
        // 타이밍 관련 상태를 필드에 두어 다음 호출과 프레임에서도 읽는다.
        private float basicAttackReadyAt, swingBegan=float.NegativeInfinity;
        // 공격 관련 상태를 필드에 두어 다음 호출과 프레임에서도 읽는다.
        private int swingDirection;
        // 대상 관련 상태를 필드에 두어 다음 호출과 프레임에서도 읽는다.
        private float resolvedEnemyTick=float.NegativeInfinity;
        // 초기화한 저장 공간을 재사용한다. readonly는 이 필드에 다른 객체를 다시 대입하는 것을 막는다.
        private readonly float[] skillReadyAt=new float[7];
        // 여러 곳에서 기준을 일관되게 적용하도록 고정값에 이름을 붙인다.
        private const float SkillCooldown = 1.5f;
        // 호출자가 값을 읽는 시점에 오른쪽 식을 계산해 전달한다.
        public bool SkillReady => equippedSpirit>0 && Time.time>=skillReadyAt[equippedSpirit] && motor && !motor.ControlsLocked && (equippedSpirit!=4 || motor.GustReady);
        private bool traversingGust;
        // 타이밍 관련 상태를 필드에 두어 다음 호출과 프레임에서도 읽는다.
        private float shadowEvadeUntil,gustGuardUntil;
        // 위치 또는 방향 관련 상태를 필드에 두어 다음 호출과 프레임에서도 읽는다.
        private int gustGuardDirection;
        private bool gustGuardAbove;
        // 호출자가 값을 읽는 시점에 오른쪽 식을 계산해 전달한다.
        internal bool EvadingAttack => Time.time<shadowEvadeUntil;
        // 돌진 방어 시간과 판정 범위를 사용해 투사체를 막을 수 있는지 확인한다.
        internal bool CutsProjectile(Bounds projectile) => Time.time<gustGuardUntil &&
            new Bounds(body.position+(gustGuardAbove?Vector2.up*1.05f:new Vector2(.55f*gustGuardDirection,.55f)),
                gustGuardAbove?new Vector2(1.55f,2f):new Vector2(2f,1.55f)).Intersects(projectile);
        private float gustLaunchX,gustDeadline;
        private Animator landingDust, stompBurst;
        // 타이밍 관련 상태를 필드에 두어 다음 호출과 프레임에서도 읽는다.
        private float companionSide, summonTime;
        // 카메라 관련 상태를 필드에 두어 다음 호출과 프레임에서도 읽는다.
        private float fieldCameraHeight;
        // 카메라 관련 상태를 필드에 두어 다음 호출과 프레임에서도 읽는다.
        private Vector2 cameraCenter;
        // 여러 곳에서 기준을 일관되게 적용하도록 고정값에 이름을 붙인다.
        private const float FieldAdvance = .8f;
        // 여러 곳에서 기준을 일관되게 적용하도록 고정값에 이름을 붙인다.
        private const float FieldWidthMargin = 1.1f;
        // 여러 곳에서 기준을 일관되게 적용하도록 고정값에 이름을 붙인다.
        private const float CameraFollowRate = 16f;
#if UNITY_EDITOR || CAMPAIGN_PLAYER_QA
        // 카메라 관련 상태를 필드에 두어 다음 호출과 프레임에서도 읽는다.
        private readonly bool legacyFieldCamera = System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-legacyFieldCamera") >= 0;
#endif
        public GameObject earthPlatform;
        private GameObject raisedPlatform;
        private int facing = 1;
        // 호출자가 값을 읽는 시점에 오른쪽 식을 계산해 전달한다.
        internal int FacingDirection => facing;

        // 게임 진행 위치 관련 상태를 필드에 두어 다음 호출과 프레임에서도 읽는다.
        public static readonly string[] Scenes = {"Chapter00_Prologue","Chapter01_Earth","Chapter02_Water","Chapter03_Fire","Chapter04_Wind","Chapter05_Dark","Chapter06_Light","Chapter07_Altar"};
        private static readonly string[] Places={"무너진 다리","초원 유적","침수 수로","잿빛 온실","절벽 다리","지하 회랑","천문대","중앙 제단"};
        private static readonly string[] Names = {"무속성","땅","물","불","바람","어둠","빛"};

        // 호출자가 값을 읽는 시점에 오른쪽 식을 계산해 전달한다.
        public static bool HasSave => CampaignRecord.Exists;
        // 호출자가 값을 읽는 시점에 오른쪽 식을 계산해 전달한다.
        public static string ResumeScene => Scenes[CampaignRecord.Read().chapter];
        public static void StartFresh() => new CampaignRecord().Write();

        // 씬에 있는 참조와 진행 기록을 연결하고 캠페인 시작 상태를 준비한다.
        private void Awake()
        {
            // 'distantRuins'이 성립할 때 이 분기의 처리를 실행한다.
            if(distantRuins)backdropRestColor=distantRuins.color;
            // 카메라 처리에 사용할 fieldCameraHeight의 상태를 갱신한다.
            fieldCameraHeight = follow.orthographicSize;
            body = hero.GetComponent<Rigidbody2D>();
            HeroCollider = hero.GetComponent<CapsuleCollider2D>();
            motor = hero.GetComponent<CampaignMotor>();
            SetupFlow();
            PrepareKingAltar();
            // 통로와 장치 처리에 사용할 routeGates의 상태를 갱신한다.
            routeGates=GetComponentsInChildren<CampaignGate>(true);
            fieldEnemies=GetComponentsInChildren<CampaignEnemy>(true);
            beacons=GetComponentsInChildren<CampaignBeacon>();
            FieldSpikes=GetComponentsInChildren<CampaignSpikes>();
            // 게임 진행 위치 처리에 사용할 checkpoint의 상태를 갱신한다.
            checkpoint=Record.checkpoint;
            ownedSpiritCount=Record.SpiritCount;
            equippedSpirit=Record.equipped;
            motor.Impact += PlayImpactEffects;
            Physics2D.SyncTransforms();
            Respawn();
            ApplySpiritForm();
            SetUpExitSpirit();
            SetUpShrineSpirit();
            // 'Record.ending && chapter==7'이 성립할 때 이 분기의 처리를 실행한다.
            if(Record.ending && chapter==7) BeginEnding();
            UpdateHud();
        }

        // 외부에서는 읽을 수 있고 쓰기는 내부에서만 하도록 상태 변경 위치를 제한한다.
        internal CapsuleCollider2D HeroCollider { get; private set; }

        private void OnDestroy()
        {
            FlushOnExit();
            // 'motor'이 성립할 때 이 분기의 처리를 실행한다.
            if (motor) motor.Impact -= PlayImpactEffects;
        }

        // 착지 종류에 따라 사용할 시각·소리 등의 피드백을 결정한다.
        private void PlayImpactEffects(bool isStomp)
        {
            // '!hittingEnemy'이 성립할 때 이 분기의 처리를 실행한다.
            if (!hittingEnemy) Signal(isStomp ? FieldSound.MissedStomp : FieldSound.Land);
            var prefab = isStomp ? stompEffect : landingEffect;
            // '!prefab || !body'일 때 뒤쪽 갱신을 건너뛰고 현재 호출을 끝낸다.
            if (!prefab || !body) return;
            // 시각 효과 계산에 쓸 중간값이나 참조를 현재 호출에 보관한다.
            Animator effect = isStomp ? stompBurst : landingDust;
            // '!effect'이 성립할 때 이 분기의 처리를 실행한다.
            if (!effect)
            {
                var instance = Instantiate(prefab, transform);
                // 시각 효과 처리에 사용할 effect의 상태를 갱신한다.
                effect = instance.GetComponent<Animator>();
                instance.GetComponent<SpriteRenderer>().sortingOrder = 4;
                // 'isStomp'이 성립할 때 이 분기의 처리를 실행한다.
                if (isStomp) stompBurst = effect;
                else landingDust = effect;
            }
            // 시각 효과 처리에 사용할 effect.transform.position의 상태를 갱신한다.
            effect.transform.position = body.position + Vector2.up * .48f;
            // 시각 효과 처리에 사용할 effect.transform.localScale의 상태를 갱신한다.
            effect.transform.localScale = new Vector3(isStomp ? 1.5f : facing, 1, 1);
            effect.Play("Base Layer.Burst", 0, 0f);
        }

        // 현재 정령에 맞춰 플레이어의 외형·동행자 표시 등을 갱신한다.
        private void ApplySpiritForm(bool playSummonEffect = false)
        {
            // 공격 처리에 사용할 swingBegan의 상태를 갱신한다.
            swingBegan=float.NegativeInfinity;
            // 'visual'이 성립할 때 이 분기의 처리를 실행한다.
            if (visual) { visual.SetActive(false); Destroy(visual); }
            // 'companion'이 성립할 때 이 분기의 처리를 실행한다.
            if (companion) { companion.SetActive(false); Destroy(companion); }
            // 화면 표현 처리에 사용할 visual의 상태를 갱신한다.
            visual = Instantiate(forms[equippedSpirit], hero.transform);
            // 화면 표현 처리에 사용할 visual.transform.localPosition의 상태를 갱신한다.
            visual.transform.localPosition = Vector3.up * 0.45f;
            // Keep the body, armor and aura together above contact flashes and landing dust.
            visual.AddComponent<UnityEngine.Rendering.SortingGroup>().sortingOrder = 5;
            heroAnimator=visual.GetComponent<Animator>();
            boneArmor=visual.transform.Find("Armor")?.GetComponent<SpriteRenderer>();
            animationName="";
            SyncArmor();
            // 'playSummonEffect'이 성립할 때 이 분기의 처리를 실행한다.
            if(playSummonEffect)Signal(FieldSound.ChangeSpirit);
            // 'equippedSpirit > 0'이 성립할 때 이 분기의 처리를 실행한다.
            if (equippedSpirit > 0)
            {
                // Campaign gameplay positions its own companion independently of the body's facing.
                var embeddedSpirit = visual.transform.Find("Spirit");
                // 'embeddedSpirit'이 성립할 때 이 분기의 처리를 실행한다.
                if (embeddedSpirit) embeddedSpirit.gameObject.SetActive(false);
                companion = Instantiate(spirits[equippedSpirit-1],hero.transform);
                companionSide = -facing * .7f;
                // 타이밍 처리에 사용할 summonTime의 상태를 갱신한다.
                summonTime = playSummonEffect ? Time.time : Time.time - 1f;
                PositionCompanion();
            }
            // 'chapter==0 && !playSummonEffect && checkpoint<=2'이 성립할 때 이 분기의 처리를 실행한다.
            if (chapter==0 && !playSummonEffect && checkpoint<=2)
            {
                ShowFieldHint($"{CampaignBindings.Label(CampaignAction.Left)} {CampaignBindings.Label(CampaignAction.Right)}  이동     {CampaignBindings.Label(CampaignAction.Jump)}  점프     {CampaignBindings.Label(CampaignAction.Attack)}  베기");
                // 타이밍 처리에 사용할 fieldHintUntil의 상태를 갱신한다.
                fieldHintUntil = Time.time + 5;
            }
        }

        // 플레이어를 기준으로 동료 정령의 화면 위치를 맞춘다.
        private void PositionCompanion()
        {
            // '!companion'일 때 뒤쪽 갱신을 건너뛰고 현재 호출을 끝낸다.
            if (!companion) return;
            float t = Mathf.Clamp01((Time.time - summonTime) / .32f);
            companionSide = Mathf.MoveTowards(companionSide, -facing * .7f, 5f * Time.deltaTime);
            float x = Mathf.SmoothStep(-companionSide, companionSide, t);
            float y = .85f + Mathf.Sin(Time.time * 3.5f) * .08f + Mathf.Sin(t * Mathf.PI) * .4f;
            // The companion and form sprites use a 16-pixel world unit.
            // 위치 또는 방향 처리에 사용할 companion.transform.localPosition의 상태를 갱신한다.
            companion.transform.localPosition = new Vector3(Mathf.Round(x * 16) / 16, Mathf.Round(y * 16) / 16, 0);
        }

        // 외부에서는 읽을 수 있고 쓰기는 내부에서만 하도록 상태 변경 위치를 제한한다.
        internal static int PlayerDamageMultiplier { get; private set; } = 1;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetAdminMode() => PlayerDamageMultiplier = 1;

        // 입력이 가능한지 먼저 확인한 뒤 추락·정령 교대·기본 공격·스킬·체크포인트·출구를 처리한다.
        private void Update()
        {
            // 'Input.GetKeyDown(KeyCode.F12)'이 성립할 때 이 분기의 처리를 실행한다.
            if (Input.GetKeyDown(KeyCode.F12))
            {
                // 피해와 체력 처리에 사용할 PlayerDamageMultiplier의 상태를 갱신한다.
                PlayerDamageMultiplier = PlayerDamageMultiplier == 1 ? 10 : 1;
                Debug.Log($"Admin mode: player damage x{PlayerDamageMultiplier}");
            }
            // '!body || TickFlow()'일 때 뒤쪽 갱신을 건너뛰고 현재 호출을 끝낸다.
            if (!body || TickFlow()) return;
            // 'body.position.y < -5'이 성립할 때 이 분기의 처리를 실행한다.
            if (body.position.y < -5)
            {
                // 'Record.ending'이 성립할 때 이 분기의 처리를 실행한다.
                if (Record.ending) ReturnToSiblingPath(); else Die();
                return;
            }
            float x = body.position.x;
            CheckGustCrossing(x);
            float axis = CampaignInput.Axis();
            // 'axis != 0'이 성립할 때 이 분기의 처리를 실행한다.
            if (axis != 0) facing = axis < 0 ? -1 : 1;
            // 'visual'이 성립할 때 이 분기의 처리를 실행한다.
            if (visual)
            {
                // 공격 계산에 쓸 중간값이나 참조를 현재 호출에 보관한다.
                bool finishingSwing=Time.time-swingBegan<FieldStrike.Recovery(equippedSpirit)*.94f;
                // 화면 표현 처리에 사용할 visual.transform.localScale의 상태를 갱신한다.
                visual.transform.localScale=new Vector3(finishingSwing?swingDirection:facing,1,1);
            }
            // 'Record.ending'이 성립할 때 이 분기의 처리를 실행한다.
            if(Record.ending)
            {
                // 'WalkingHome && x>=ReunionX'이 성립할 때 이 분기의 처리를 실행한다.
                if(WalkingHome && x>=ReunionX)ExitChapter();
                return;
            }
            // 'MeetExitSpirit() || motor.ControlsLocked'일 때 뒤쪽 갱신을 건너뛰고 현재 호출을 끝낸다.
            if(MeetExitSpirit() || motor.ControlsLocked)return;
            TryRescueSpirit();
            // 'panel.Length!=0'일 때 뒤쪽 갱신을 건너뛰고 현재 호출을 끝낸다.
            if (panel.Length!=0) return;
            // 'ownedSpiritCount > 1 && motor.IsGrounded'이 성립할 때 이 분기의 처리를 실행한다.
            if (ownedSpiritCount > 1 && motor.IsGrounded)
            {
                bool nextPressed = CampaignInput.Down(CampaignAction.NextSpirit);
                bool previousPressed = CampaignInput.Down(CampaignAction.PreviousSpirit);
                // 'nextPressed != previousPressed'이 성립할 때 이 분기의 처리를 실행한다.
                if (nextPressed != previousPressed)
                {
                    // 위치 또는 방향 계산에 쓸 중간값이나 참조를 현재 호출에 보관한다.
                    int direction = nextPressed ? 1 : -1;
                    equippedSpirit = Record.NextSpirit(equippedSpirit, direction);
                    ApplySpiritForm(playSummonEffect: true);
                }
            }

            // 'CampaignInput.Down(CampaignAction.Attack) && Time.time >= basicAttackReadyAt'이 성립할 때 이 분기의 처리를 실행한다.
            if (CampaignInput.Down(CampaignAction.Attack) && Time.time >= basicAttackReadyAt)
            {
                StartBasicAttack();
            }
            // 대상 계산에 쓸 중간값이나 참조를 현재 호출에 보관한다.
            var target=ClosestDevice();
            // 통로와 장치 처리에 사용할 nearbySkillDevice의 상태를 갱신한다.
            nearbySkillDevice=target;
            ShowResonancePrompt(target);
            // 'CampaignInput.Down(CampaignAction.Skill)'이 성립할 때 이 분기의 처리를 실행한다.
            if(CampaignInput.Down(CampaignAction.Skill))CastAt(target);
            // 현재 후보와 결과를 구분해서 처리하기 위해 컬렉션을 하나씩 순회한다.
            foreach (int marker in checkpoints)
                // 'x >= marker && checkpoint < marker && motor.IsGrounded'이 성립할 때 이 분기의 처리를 실행한다.
                if (x >= marker && checkpoint < marker && motor.IsGrounded) Save(marker);
            // 'x >= length-1'이 성립할 때 이 분기의 처리를 실행한다.
            if (x >= length-1)
            {
                ExitChapter();
            }
        }

        // 휘두름을 시작한 시간·방향과 다음 공격 가능 시각을 기록한 뒤 공격 판정을 시작한다.
        private void StartBasicAttack()
        {
            // 공격 처리에 사용할 swingBegan의 상태를 갱신한다.
            swingBegan = Time.time;
            // 공격 처리에 사용할 swingDirection의 상태를 갱신한다.
            swingDirection = facing;
            // 타이밍 처리에 사용할 basicAttackReadyAt의 상태를 갱신한다.
            basicAttackReadyAt = swingBegan + FieldStrike.Recovery(equippedSpirit);
            FieldStrike.Launch(this, fieldEnemies, arena, null, 0, facing);

            // 현재 후보와 결과를 구분해서 처리하기 위해 컬렉션을 하나씩 순회한다.
            foreach (var device in devices)
            {
                // 'device.StrikeSeed(facing)'이 성립할 때 이 분기의 처리를 실행한다.
                if (device.StrikeSeed(facing))
                    break;
            }
        }

        // 선택 정령과 대상 장치, 재사용 가능 여부를 확인하고 기술에 맞는 이동·장치·공격 처리를 시작한다.
        private void CastAt(CampaignDevice target)
        {
            bool upward=CampaignInput.Hold(CampaignAction.AimUp);
            // 'equippedSpirit==4 && upward'이 성립할 때 이 분기의 처리를 실행한다.
            if(equippedSpirit==4 && upward)target=null;
            bool borrowed=target && target.element!=equippedSpirit;
            // 정령이나 속성 계산에 쓸 중간값이나 참조를 현재 호출에 보관한다.
            int spell=borrowed?target.element:equippedSpirit;
            // 'spell!=0 && Time.time<skillReadyAt[spell]'일 때 뒤쪽 갱신을 건너뛰고 현재 호출을 끝낸다.
            if(spell!=0 && Time.time<skillReadyAt[spell])return;
            // 'spell==0 || (spell==4 && !motor.TryGust(facing,upward))'이 성립할 때 이 분기의 처리를 실행한다.
            if(spell==0 || (spell==4 && !motor.TryGust(facing,upward)))
            {
                Signal(FieldSound.Unavailable);
                return;
            }
            // 'spell==4 && facing>0 && !upward'이 성립할 때 이 분기의 처리를 실행한다.
            if(spell==4 && facing>0 && !upward)
            {
                traversingGust=true;
                gustLaunchX=body.position.x;
                gustDeadline=Time.time+.28f;
            }
            // 'target && spell!=2 && spell!=3'이 성립할 때 이 분기의 처리를 실행한다.
            if(target && spell!=2 && spell!=3)target.Cast(facing);
            // 'spell==4 && !borrowed'이 성립할 때 이 분기의 처리를 실행한다.
            if(spell==4 && !borrowed){gustGuardUntil=Time.time+.24f;gustGuardDirection=facing;gustGuardAbove=upward;}
            // 'spell==5 && !target'이 성립할 때 이 분기의 처리를 실행한다.
            if(spell==5 && !target)shadowEvadeUntil=Time.time+.23f;
            // 'spell==3 && !borrowed'이 성립할 때 이 분기의 처리를 실행한다.
            if(spell==3 && !borrowed)
            {
                // 공격 처리에 사용할 swingBegan의 상태를 갱신한다.
                swingBegan=Time.time;
                // 공격 처리에 사용할 swingDirection의 상태를 갱신한다.
                swingDirection=facing;
            }
            FieldStrike.Launch(this,borrowed?System.Array.Empty<CampaignEnemy>():fieldEnemies,borrowed?null:arena,
                spellEffects[spell-1],spell,facing,spell==2?target:null);
            // 'spell != 4'이 성립할 때 이 분기의 처리를 실행한다.
            if (spell != 4) skillReadyAt[spell] = Time.time + SkillCooldown;
            Cue(spiritCasts[spell-1]);
        }

        // 돌진을 시작한 자리와 현재 위치를 비교해 지정 구간 통과를 판정한다.
        private void CheckGustCrossing(float x)
        {
            // '!traversingGust'일 때 뒤쪽 갱신을 건너뛰고 현재 호출을 끝낸다.
            if(!traversingGust)return;
            // 'Time.time>gustDeadline'일 때 뒤쪽 갱신을 건너뛰고 현재 호출을 끝낸다.
            if(Time.time>gustDeadline){traversingGust=false;return;}
            // 'x<gustLaunchX+.45f'일 때 뒤쪽 갱신을 건너뛰고 현재 호출을 끝낸다.
            if(x<gustLaunchX+.45f)return;
            bool practice=chapter==4 && gustLaunchX>=63 && gustLaunchX<=72.5f && x>=66;
            bool route=chapter==4 && gustLaunchX<=91 && x>=84 || chapter==7 && gustLaunchX<=80 && x>=73;
            // '!practice && !route'일 때 뒤쪽 갱신을 건너뛰고 현재 호출을 끝낸다.
            if(!practice && !route)return;
            // 'route'이 성립할 때 이 분기의 처리를 실행한다.
            if(route)foreach(var gate in routeGates)if(gate.needsGust && gate.AllowsSecondDevice)gate.RegisterGust();
            // 식별과 필터 계산에 쓸 중간값이나 참조를 현재 호출에 보관한다.
            string flag=practice?"4.practiceGust":chapter+".gust";
            // '!Record.flags.Contains(flag)'이 성립할 때 이 분기의 처리를 실행한다.
            if(!Record.flags.Contains(flag))CommitProgress(()=>Record.Flag(flag));
            traversingGust=false;
        }

        // 현재 상황에서 상호작용할 장치를 고른다. 같은 프레임의 안내 표시와 기술 입력에 그 대상을 사용한다.
        private CampaignDevice ClosestDevice()
        {
            CampaignDevice nearest=null;
            float closest=float.PositiveInfinity;
            // 현재 후보와 결과를 구분해서 처리하기 위해 컬렉션을 하나씩 순회한다.
            foreach(var candidate in devices)
            {
                // 'candidate.element==1'에 해당하는 후보를 제외하고 다음 후보로 간다.
                if(candidate.element==1)continue;
                bool sluiceWater=candidate.routeGate && candidate.routeGate.LocalSluice && Record.HasSpirit(candidate.element);
                // 'candidate.element!=equippedSpirit && !CanBorrow(candidate.element) && !sluiceWater'에 해당하는 후보를 제외하고 다음 후보로 간다.
                if(candidate.element!=equippedSpirit && !CanBorrow(candidate.element) && !sluiceWater)continue;
                // '!candidate.InRange(facing)'에 해당하는 후보를 제외하고 다음 후보로 간다.
                if(!candidate.InRange(facing))continue;
                float distance=((Vector2)candidate.transform.position-body.position).sqrMagnitude;
                // 'distance<closest'이 성립할 때 이 분기의 처리를 실행한다.
                if(distance<closest){nearest=candidate;closest=distance;}
            }
            return nearest;
        }

        internal void IgniteVine(Collider2D hit)
        {
            // 현재 후보와 결과를 구분해서 처리하기 위해 컬렉션을 하나씩 순회한다.
            foreach(var device in devices)
                // 'device.element==3 && device.surface==hit.gameObject'일 때 뒤쪽 갱신을 건너뛰고 현재 호출을 끝낸다.
                if(device.element==3 && device.surface==hit.gameObject){device.Ignite();return;}
        }

        // 현재 소유하지 않았지만 구출 기록이 있는 정령을 장치에서 빌릴 수 있는지 확인한다.
        internal bool CanBorrow(int element) => !Record.HasSpirit(element) && Record.HasRescued(element);
        // 스킬 시간과 이동 상태를 함께 확인해 장치를 쓸 수 있는지 판정한다.
        internal bool DeviceReady(int element) => Time.time>=skillReadyAt[element] && !motor.ControlsLocked && (element!=4 || motor.GustReady);

        // 같은 물리 틱의 트리거 호출을 한 번만 처리하고, 겹친 적 중 밟을 대상과 옆면 접촉을 구분한다.
        internal void ResolveEnemyContact(Collider2D player)
        {
            // 여러 적의 트리거가 같은 물리 틱에 호출해도 Stage의 전체 접촉 판단을 한 번만 실행한다.
            if(resolvedEnemyTick==Time.fixedTime || body.position.y < -5 || Time.timeScale==0)return;
            // 대상 처리에 사용할 resolvedEnemyTick의 상태를 갱신한다.
            resolvedEnemyTick=Time.fixedTime;
            CampaignEnemy top=null,side=null;
            float nearest=float.PositiveInfinity;
            // 현재 후보와 결과를 구분해서 처리하기 위해 컬렉션을 하나씩 순회한다.
            foreach(var enemy in fieldEnemies)
            {
                // '!enemy || !enemy.Overlaps(player)'에 해당하는 후보를 제외하고 다음 후보로 간다.
                if(!enemy || !enemy.Overlaps(player))continue;
                // '!enemy.CrossedTop(motor,body.position)'에 해당하는 후보를 제외하고 다음 후보로 간다.
                if(!enemy.CrossedTop(motor,body.position)){if(!side)side=enemy;continue;}
                float dx=Mathf.Abs(enemy.transform.position.x-body.position.x);
                // '!top || enemy.Top>top.Top+.001f || Mathf.Abs(enemy.Top-top.Top)<=.001f && (dx<nearest || Mathf.Approximately(dx,...'이 성립할 때 이 분기의 처리를 실행한다.
                if(!top || enemy.Top>top.Top+.001f || Mathf.Abs(enemy.Top-top.Top)<=.001f &&
                    (dx<nearest || Mathf.Approximately(dx,nearest) && enemy.mapColumn<top.mapColumn))
                {top=enemy;nearest=dx;}
            }
            // 'top'이 성립할 때 이 분기의 처리를 실행한다.
            if(top)top.LandOn();
            // 'side && !EvadingAttack'이 성립할 때 이 분기의 처리를 실행한다.
            if(side && !EvadingAttack)Hurt(side.transform.position.x);
        }

        // 체크포인트의 위치·정령·인벤토리 스냅샷을 한 진행 변경으로 넘긴다. 성공 콜백에서 체크포인트 값을 확정한다.
        private void Save(int marker)
        {
            CommitProgress(()=>{Record.chapter=chapter;Record.checkpoint=marker;Record.equipped=equippedSpirit;Snapshot();},
                ()=>checkpoint=marker,"checkpoint:"+marker);
        }

        // 체크포인트 위에서 레이를 내려 지면을 찾고, 위치와 남은 속도를 정리한 뒤 화면을 맞춘다.
        private void Respawn()
        {
            float x=checkpoint+.5f;
            var beacon=System.Array.Find(beacons, candidate=>candidate.checkpoint==checkpoint);
            // Each standard sits on permanent ground. An optional treasure ledge may
            // overhang it, so sample the floor immediately underneath the standard.
            float fromY=beacon ? beacon.lamp.bounds.min.y+.25f : 10f;
            // 현재 위치와 판정 모양을 바탕으로 공간을 검사한 결과를 보관한다.
            var hit=Physics2D.Raycast(new Vector2(x,fromY),Vector2.down,20,LayerMask.GetMask("Platform"));
            // 지면과 발 위치 계산에 쓸 중간값이나 참조를 현재 호출에 보관한다.
            float floor=hit.collider ? hit.point.y : beacon ? beacon.lamp.bounds.min.y : .9f;
            // 위치 또는 방향 처리에 사용할 body.position의 상태를 갱신한다.
            body.position=new Vector2(x,floor+.1f);
            // 속도 처리에 사용할 body.velocity의 상태를 갱신한다.
            body.velocity = Vector2.zero;
            motor.ResetAtCheckpoint();
            FramePlayerAndGuardian(true);
        }

        // 저장 작업의 결과를 확인하고, 그 프레임의 이동 이후 카메라와 게임 화면 표시를 갱신한다.
        private void LateUpdate()
        {
            PumpSaves();
            UpdateWarningMix();
            // 'panel == "result" && departureDetails'이 성립할 때 이 분기의 처리를 실행한다.
            if (panel == "result" && departureDetails) AnimateDeparture();
            // 'Time.timeScale > 0f'이 성립할 때 이 분기의 처리를 실행한다.
            if (Time.timeScale > 0f) PositionCompanion();
            // 'exitSpirit'이 성립할 때 이 분기의 처리를 실행한다.
            if (exitSpirit) PositionExitSpirit();
            RefreshShrineSpirit();
            FramePlayerAndGuardian();
            RefreshSkillSlot();
            RefreshWorldPrompt();
            RefreshPouchHud();
        }

        // 필드에서는 데드존으로 잔움직임을 거르고 보스전에서는 경기장 구도를 유지한다. 프레임 간격을 고려해 목표 위치에 접근한다.
        internal void FramePlayerAndGuardian(bool immediate = false)
        {
            // A paused frame keeps its composition even if an impact was in progress.
            // '!immediate && Time.timeScale <= 0'일 때 뒤쪽 갱신을 건너뛰고 현재 호출을 끝낸다.
            if (!immediate && Time.timeScale <= 0) return;

            // 식별과 필터 계산에 쓸 중간값이나 참조를 현재 호출에 보관한다.
            Vector2 player = immediate ? body.position : (Vector2)body.transform.position;
            bool fighting = arena && arena.Fighting;
            float aspect = Mathf.Max(.1f, follow.aspect);
            // The extra field margin keeps landing surfaces visible through the dead zone.
            // 판정 크기 계산에 쓸 중간값이나 참조를 현재 호출에 보관한다.
            float height = fighting ? Mathf.Max(fieldCameraHeight, 9.15f / aspect) : fieldCameraHeight * FieldWidthMargin;
            // 프레임 시간이 길수록 이번 틱에 더 큰 비율을 적용하는 지수 접근이다. 시간 기준으로 부드럽게 추적한다.
            float easing = 1f - Mathf.Exp(-CameraFollowRate * Time.deltaTime);
            // 판정 크기 처리에 사용할 follow.orthographicSize의 상태를 갱신한다.
            follow.orthographicSize = immediate ? height : ApproachCameraValue(follow.orthographicSize, height, easing);
            // 판정 크기 계산에 쓸 중간값이나 참조를 현재 호출에 보관한다.
            float halfHeight = follow.orthographicSize;
            // 판정 크기 계산에 쓸 중간값이나 참조를 현재 호출에 보관한다.
            float halfWidth = Mathf.Min(halfHeight * aspect, length * .5f);

            // 대상 계산에 쓸 중간값이나 참조를 현재 호출에 보관한다.
            Vector2 target = cameraCenter;
            // 'fighting'이 성립할 때 이 분기의 처리를 실행한다.
            if (fighting)
            {
                // Frame the room once. The guardian's animation and the player's jumps
                // never change the scale or pull the camera away from the arena floor.
                // 대상 처리에 사용할 target의 상태를 갱신한다.
                target = (Vector2)arena.transform.position + Vector2.up * 2.75f;
            }
            else if (immediate)
            {
                // 대상 처리에 사용할 target의 상태를 갱신한다.
                target = player + new Vector2(FieldAdvance, 1);
            }
            else
            {
                // Direction changes and ordinary jumps stay inside the same frame.
                // Follow only the part of a move that crosses the dead zone.
                float horizontalBand = Mathf.Min(2.1f, halfWidth * .24f);
                float advance = player.x + FieldAdvance;
                // 대상 처리에 사용할 target.x의 상태를 갱신한다.
                target.x = Mathf.Clamp(cameraCenter.x, advance - horizontalBand, advance + horizontalBand);
                // 대상 처리에 사용할 target.y의 상태를 갱신한다.
                target.y = Mathf.Clamp(cameraCenter.y, player.y - 2.25f, player.y + 2.5f);
            }
#if UNITY_EDITOR || CAMPAIGN_PLAYER_QA
            // 'legacyFieldCamera && !fighting'이 성립할 때 이 분기의 처리를 실행한다.
            if (legacyFieldCamera && !fighting)
            {
                // 판정 크기 처리에 사용할 follow.orthographicSize의 상태를 갱신한다.
                follow.orthographicSize = fieldCameraHeight;
                // 판정 크기 처리에 사용할 halfHeight의 상태를 갱신한다.
                halfHeight = fieldCameraHeight;
                // 판정 크기 처리에 사용할 halfWidth의 상태를 갱신한다.
                halfWidth = Mathf.Min(halfHeight * aspect, length * .5f);
                // 대상 처리에 사용할 target의 상태를 갱신한다.
                target = player + new Vector2(2f, 1f);
            }
#endif
            // 대상 처리에 사용할 target.x의 상태를 갱신한다.
            target.x = Mathf.Clamp(target.x, halfWidth, length - halfWidth);
            // '!fighting'이 성립할 때 이 분기의 처리를 실행한다.
            if (!fighting) target.y = Mathf.Max(2, target.y);
            // 카메라 처리에 사용할 cameraCenter의 상태를 갱신한다.
            cameraCenter = immediate ? target : new Vector2(
                ApproachCameraValue(cameraCenter.x, target.x, easing),
                ApproachCameraValue(cameraCenter.y, target.y, easing));

            float climax = fighting && arena.ClimaxActive ? 1f : 0f;
            climaxFraming = Mathf.MoveTowards(climaxFraming, climax, Time.deltaTime * (climax > 0 ? 1.9f : 1.35f));
            // 'distantRuins'이 성립할 때 이 분기의 처리를 실행한다.
            if (distantRuins)
            {
                // 화면 표현 처리에 사용할 distantRuins.color의 상태를 갱신한다.
                distantRuins.color = Color.Lerp(backdropRestColor, backdropRestColor * new Color(.69f, .71f, .78f, 1), climaxFraming);
                Vector2 artwork = distantRuins.sprite.bounds.size;
                // 화면 표현 계산에 쓸 중간값이나 참조를 현재 호출에 보관한다.
                float backdropScale = Mathf.Max(Mathf.Max(22f, halfWidth * 2f) / artwork.x, halfHeight * 2f / artwork.y) * 1.12f;
                // 화면 표현 처리에 사용할 distantRuins.transform.localScale의 상태를 갱신한다.
                distantRuins.transform.localScale = Vector3.one * backdropScale;
                // 판정 크기 계산에 쓸 중간값이나 참조를 현재 호출에 보관한다.
                float spareWidth = artwork.x * backdropScale * .5f - halfWidth;
                var local = distantRuins.transform.localPosition;
                local.x = Mathf.Lerp(spareWidth, -spareWidth, Mathf.InverseLerp(0, length, cameraCenter.x));
                // 위치 또는 방향 처리에 사용할 distantRuins.transform.localPosition의 상태를 갱신한다.
                distantRuins.transform.localPosition = local;
            }

            // 카메라 처리에 사용할 previousCameraOffset의 상태를 갱신한다.
            previousCameraOffset = ImpactOffset;
#if UNITY_EDITOR || CAMPAIGN_PLAYER_QA
            // 'checkClimaxCamera && climax > 0 && previousCameraOffset.sqrMagnitude > .0001f'이 성립할 때 이 분기의 처리를 실행한다.
            if (checkClimaxCamera && climax > 0 && previousCameraOffset.sqrMagnitude > .0001f)
                CheckClimaxCamera();
#endif
            // 화면 표현 계산에 쓸 중간값이나 참조를 현재 호출에 보관한다.
            Vector2 framed = cameraCenter + previousCameraOffset;
            // 위치 또는 방향 처리에 사용할 follow.transform.position의 상태를 갱신한다.
            follow.transform.position = new Vector3(framed.x, framed.y, -10);
        }

#if UNITY_EDITOR || CAMPAIGN_PLAYER_QA
        // 카메라 관련 상태를 필드에 두어 다음 호출과 프레임에서도 읽는다.
        private bool checkClimaxCamera=System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"-climaxCameraAudit")>=0;
        private void CheckClimaxCamera()
        {
            bool prior=TitleSession.ScreenShake;
            Vector2 off;
            // 실패할 수 있는 작업과 오류·정리 처리를 연결한다.
            try
            {
                TitleSession.ScreenShake=false;
                off=ImpactOffset;
            }
            // 성공하거나 예외가 나도 이 구간을 실행해 임시 상태나 리소스를 정리한다.
            finally {TitleSession.ScreenShake=prior;}
            // 'off!=Vector2.zero'이 성립할 때 이 분기의 처리를 실행한다.
            if(off!=Vector2.zero)throw new System.InvalidOperationException("Camera kick persisted with screen shake disabled");
            Debug.Log($"CLIMAX CAMERA chapter={chapter} enabled={previousCameraOffset.magnitude:F3} disabled={off.magnitude:F3} framing={climaxFraming:F3}");
            // 카메라 처리에 사용할 checkClimaxCamera의 상태를 갱신한다.
            checkClimaxCamera=false;
        }
#endif

        // 카메라 값의 현재값을 목표에 가까이 이동시킨다.
        private static float ApproachCameraValue(float current, float target, float easing)
        {
            return Mathf.Abs(current - target) < .025f ? target : Mathf.Lerp(current, target, easing);
        }
    }
}
