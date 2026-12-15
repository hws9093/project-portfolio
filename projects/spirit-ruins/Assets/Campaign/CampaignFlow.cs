// 면접 공부 · 진행·피해·아이템·결과 화면의 처리다. 피격은 TryHurt, 구매는 Buy, 엔딩은 BeginEnding을 먼저 보면 된다.
// System.Collections.Generic의 타입을 전체 이름 없이 사용한다.
using System.Collections.Generic;
// UnityEngine의 타입을 전체 이름 없이 사용한다.
using UnityEngine;
// UnityEngine.UI의 타입을 전체 이름 없이 사용한다.
using UnityEngine.UI;
// UnityEngine.SceneManagement의 타입을 전체 이름 없이 사용한다.
using UnityEngine.SceneManagement;

// 프로젝트 타입을 같은 이름의 다른 라이브러리 코드와 구분한다.
namespace SpiritRuins.Campaign
{
    // partial로 나뉜 파일들이 컴파일 시 하나의 클래스로 합쳐진다.
    public partial class CampaignStage
    {
        // 외부에서는 읽을 수 있고 쓰기는 내부에서만 하도록 상태 변경 위치를 제한한다.
        public CampaignRecord Record {get;private set;}
        // 호출자가 값을 읽는 시점에 오른쪽 식을 계산해 전달한다.
        public CampaignMotor Motor => motor;
        // 호출자가 값을 읽는 시점에 오른쪽 식을 계산해 전달한다.
        public Rigidbody2D Body => body;
        // 외부에서는 읽을 수 있고 쓰기는 내부에서만 하도록 상태 변경 위치를 제한한다.
        public float Magnet {get;private set;}
        // 외부에서는 읽을 수 있고 쓰기는 내부에서만 하도록 상태 변경 위치를 제한한다.
        public List<string> Items {get;private set;}
        public Sprite humanForm, sibling, siblingGreeting, keeperForm, keeperClaim;
        public Sprite homecomingSky;
        // 게임 진행 위치 관련 상태를 필드에 두어 다음 호출과 프레임에서도 읽는다.
        public UnityEngine.Tilemaps.Tilemap chapterMasonry;
        // 벽과 장애물 관련 상태를 필드에 두어 다음 호출과 프레임에서도 읽는다.
        public UnityEngine.Tilemaps.TileBase altarCap, altarWall, bridgeCap, bridgeWall;
        // 호출자가 값을 읽는 시점에 오른쪽 식을 계산해 전달한다.
        private float ReunionX => length-5.5f;
        // 외부에서는 읽을 수 있고 쓰기는 내부에서만 하도록 상태 변경 위치를 제한한다.
        internal bool WalkingHome {get;private set;}
        public Sprite vesselIcon;
        // 소리 관련 상태를 필드에 두어 다음 호출과 프레임에서도 읽는다.
        public AudioClip musicLoop, impactSound;
        // 시각 효과 관련 상태를 필드에 두어 다음 호출과 프레임에서도 읽는다.
        private AudioSource effects;
        private Animator heroAnimator;
        private SpriteRenderer boneArmor;
        private SpriteRenderer humanRenderer;
        private SpriteRenderer siblingRenderer;
        // 화면 표현 관련 상태를 필드에 두어 다음 호출과 프레임에서도 읽는다.
        private Sprite[] walkingFrames;
        // 화면 표현 관련 상태를 필드에 두어 다음 호출과 프레임에서도 읽는다.
        private float walkingFrame;
        private string animationName;
        // 지면과 발 위치 관련 상태를 필드에 두어 다음 호출과 프레임에서도 읽는다.
        private bool wasGrounded;
        public void Cue(AudioClip sound) => Cue(sound,1f);

        internal void Cue(AudioClip sound,float gain)
        {
            // '!sound || !effects'일 때 뒤쪽 갱신을 건너뛰고 현재 호출을 끝낸다.
            if(!sound || !effects)return;
            // 시각 효과 처리에 사용할 effects.volume의 상태를 갱신한다.
            effects.volume=SpiritRuins.Title.TitleSession.EffectsVolume * ActionGain;
            // 'effects.volume>0'이 성립할 때 이 분기의 처리를 실행한다.
            if(effects.volume>0)effects.PlayOneShot(sound, gain * (sound==impactSound ? .30f : 1f));
        }
        private void SyncArmor(){if(boneArmor)boneArmor.enabled=vessel && !Record.ending;}
        private void AnimatePlayer()
        {
            // '!visual || !motor'일 때 뒤쪽 갱신을 건너뛰고 현재 호출을 끝낸다.
            if(!visual || !motor)return;
            // 'wasGrounded && !motor.IsGrounded && body.velocity.y>2'이 성립할 때 이 분기의 처리를 실행한다.
            if(wasGrounded && !motor.IsGrounded && body.velocity.y>2)Signal(FieldSound.Jump);
            // 지면과 발 위치 처리에 사용할 wasGrounded의 상태를 갱신한다.
            wasGrounded=motor.IsGrounded;
            // 'humanRenderer'이 성립할 때 이 분기의 처리를 실행한다.
            if(humanRenderer)
            {
                AnimateHomewardWalk();
                return;
            }
            // 화면 표현 계산에 쓸 중간값이나 참조를 현재 호출에 보관한다.
            string pose=motor.IsGrounded?(motor.IsBraking?"Skid":Mathf.Abs(body.velocity.x)>.3f?"Run":"Idle"):
                motor.IsStomping?"Stomp":motor.IsPreparingStomp?"StompPrep":body.velocity.y>11?"Rebound":"Jump";
            // 진행 단계 계산에 쓸 중간값이나 참조를 현재 호출에 보관한다.
            float swingPhase=(Time.time-swingBegan)/(FieldStrike.Recovery(equippedSpirit)*.94f);
            // 화면 표현 계산에 쓸 중간값이나 참조를 현재 호출에 보관한다.
            Vector3 poseOffset=Vector3.zero;
            // 'swingPhase<1'이 성립할 때 이 분기의 처리를 실행한다.
            if(swingPhase<1)
            {
                var motion=weaponStances[equippedSpirit];
                // 화면 표현 처리에 사용할 poseOffset의 상태를 갱신한다.
                poseOffset=motion.Sample(swingPhase);
                // 'motor.IsGrounded'이 성립할 때 이 분기의 처리를 실행한다.
                if(motor.IsGrounded)pose=swingPhase<motion.start?"Skid":motion.pose;
            }
            else if(motor.IsBraking && pose=="Skid" && animationName!="Skid")PlayImpactEffects(false);
            // 화면 표현 처리에 사용할 visual.transform.localPosition의 상태를 갱신한다.
            visual.transform.localPosition=new Vector3(poseOffset.x*swingDirection,.45f+poseOffset.y,0);
            // 화면 표현 처리에 사용할 visual.transform.localRotation의 상태를 갱신한다.
            visual.transform.localRotation=Quaternion.Euler(0,0,poseOffset.z*swingDirection);
            // 'heroAnimator && pose!=animationName && heroAnimator.HasState(0,Animator.StringToHash("Base Layer."+pose))'이 성립할 때 이 분기의 처리를 실행한다.
            if(heroAnimator && pose!=animationName && heroAnimator.HasState(0,Animator.StringToHash("Base Layer."+pose)))
            {heroAnimator.Play(pose);animationName=pose;}
        }

        // Offsets move the rendered skeleton only. The feet, jump and hurtbox keep their physics position.
        // 같이 전달할 데이터를 하나의 값 형식으로 묶는다.
        private struct WeaponStance
        {
            // 화면 표현 관련 상태를 필드에 두어 다음 호출과 프레임에서도 읽는다.
            public readonly string pose;
            public readonly float start;
            // 접촉이나 명중 관련 상태를 필드에 두어 다음 호출과 프레임에서도 읽는다.
            private readonly float contact,hold;
            // 타이밍 관련 상태를 필드에 두어 다음 호출과 프레임에서도 읽는다.
            private readonly Vector3 ready,extension;

            public WeaponStance(string pose,float start,float contact,float hold,Vector3 ready,Vector3 extension)
            {
                // 화면 표현 처리에 사용할 this.pose의 상태를 갱신한다.
                this.pose=pose; this.start=start; this.contact=contact; this.hold=hold;
                // 타이밍 처리에 사용할 this.ready의 상태를 갱신한다.
                this.ready=ready; this.extension=extension;
            }

            public Vector3 Sample(float phase)
            {
                // 'phase<start'이 성립할 때 이 분기의 처리를 실행한다.
                if(phase<start)return Vector3.Lerp(Vector3.zero,ready,Mathf.SmoothStep(0,1,phase/start));
                // 'phase<contact'이 성립할 때 이 분기의 처리를 실행한다.
                if(phase<contact)return Vector3.Lerp(ready,extension,Mathf.SmoothStep(0,1,Mathf.InverseLerp(start,contact,phase)));
                return Vector3.Lerp(extension,Vector3.zero,Mathf.SmoothStep(0,1,Mathf.InverseLerp(hold,1,phase)));
            }
        }

        // Each pair is the wind-up and extension (forward, up, rotation in degrees).
        private static readonly WeaponStance[] weaponStances={
            new WeaponStance("Run", .16f,.48f,.54f,new Vector3(-.05f,0,5),new Vector3(.13f,0,-10)),
            new WeaponStance("Skid",.20f,.42f,.51f,new Vector3(-.08f,-.02f,6),new Vector3(.20f,-.02f,-9)),
            // The shoulder leads the wrist. The lash is still unrolling as the body settles.
            new WeaponStance("Skid",.19f,.39f,.45f,new Vector3(-.06f,.035f,13),new Vector3(.075f,-.015f,-11)),
            new WeaponStance("Run", .17f,.40f,.52f,new Vector3(-.07f,-.04f,14),new Vector3(.15f,.04f,-15)),
            new WeaponStance("Idle",.12f,.23f,.31f,new Vector3(-.05f,.02f,9),new Vector3(.12f,.02f,-10)),
            new WeaponStance("Skid",.15f,.32f,.56f,new Vector3(-.08f,-.03f,9),new Vector3(.15f,-.02f,-10)),
            new WeaponStance("Skid",.26f,.48f,.59f,new Vector3(-.06f,-.04f,5),new Vector3(.17f,-.03f,-7))
        };
        // 두 캐릭터가 같은 보행 장면 안에서 나란히 보이도록 위치와 스프라이트를 맞춘다.
        private void AnimateHomewardWalk()
        {
            // 'siblingRenderer && siblingGreeting && !Record.complete'이 성립할 때 이 분기의 처리를 실행한다.
            if(siblingRenderer && siblingGreeting && !Record.complete)
            {
                bool withinEarshot=body.position.x>ReunionX-2.2f;
                // 화면 표현 처리에 사용할 siblingRenderer.sprite의 상태를 갱신한다.
                siblingRenderer.sprite=withinEarshot?siblingGreeting:sibling;
                siblingRenderer.flipX=!withinEarshot;
            }
            float speed=Mathf.Abs(body.velocity.x);
            // 'panel!="" || speed<.12f || walkingFrames.Length==0'이 성립할 때 이 분기의 처리를 실행한다.
            if(panel!="" || speed<.12f || walkingFrames.Length==0)
            {
                StandHuman();
                return;
            }
            // 'motor.IsGrounded'이 성립할 때 이 분기의 처리를 실행한다.
            if(motor.IsGrounded)
            {
                float cadence=speed*walkingFrames.Length/.96f;
                // 화면 표현 처리에 사용할 walkingFrame의 상태를 갱신한다.
                walkingFrame=Mathf.Repeat(walkingFrame+cadence*Time.deltaTime,walkingFrames.Length);
            }
            else walkingFrame=Mathf.Min(2,walkingFrames.Length-1);
            // 화면 표현 처리에 사용할 humanRenderer.sprite의 상태를 갱신한다.
            humanRenderer.sprite=walkingFrames[(int)walkingFrame];
        }
        private void StandHuman()
        {
            // 화면 표현 처리에 사용할 walkingFrame의 상태를 갱신한다.
            walkingFrame=0;
            // 'humanRenderer'이 성립할 때 이 분기의 처리를 실행한다.
            if(humanRenderer)humanRenderer.sprite=humanForm;
        }
        private bool vessel, seed, packedVessel, packedSeed;
        // 타이밍 관련 상태를 필드에 두어 다음 호출과 프레임에서도 읽는다.
        private float safeUntil, nextCast;
        // 화면 표현 관련 상태를 필드에 두어 다음 호출과 프레임에서도 읽는다.
        private int respawnFrame=-1;
        // 호출자가 값을 읽는 시점에 오른쪽 식을 계산해 전달한다.
        public bool JustRespawned=>respawnFrame==Time.frameCount;
        // 화면 조작 관련 상태를 필드에 두어 다음 호출과 프레임에서도 읽는다.
        private string panel="", message="";
        private CampaignBoss arena;
        // 통로와 장치 관련 상태를 필드에 두어 다음 호출과 프레임에서도 읽는다.
        private CampaignDevice[] devices;
        // 저장된 진행 상태에 맞는 첫 화면, 대화 또는 필드 상태를 선택한다.
        private void SetupFlow()
        {
            // 시각 효과 처리에 사용할 effects의 상태를 갱신한다.
            effects=gameObject.AddComponent<AudioSource>();
            PrepareWeaponAudio();
            CampaignScore.StartFor(this, musicLoop);
            // 진행 저장 처리에 사용할 Record의 상태를 갱신한다.
            Record=CampaignRecord.Read();
            // 'Record.chapter!=chapter'이 성립할 때 이 분기의 처리를 실행한다.
            if(Record.chapter!=chapter){Record.chapter=chapter;Record.checkpoint=2;Record.screen="";}
            // 소지와 구매 처리에 사용할 Items의 상태를 갱신한다.
            Items=new List<string>(Record.itemsAtCheckpoint);
            RestoreInventory();
            arena=GetComponentInChildren<CampaignBoss>(true);
            // 통로와 장치 처리에 사용할 devices의 상태를 갱신한다.
            devices=GetComponentsInChildren<CampaignDevice>(true);
            BuildInterface();
            // 'Record.complete'이 성립할 때 이 분기의 처리를 실행한다.
            if(Record.complete) Show("complete","동생의 등불이 흔들린다. 두 사람은 함께 다리를 건넜다.");
            else if(chapter==0 && Record.flags.Contains("settled0"))Show("result","");
            else if(ExitElement!=0 && Record.flags.Contains(PendingGift))BeginConversation("gift");
            else if(chapter>=1 && chapter<=6 && Record.flags.Contains(PendingRescue)) BeginConversation("rescue");
            else if(chapter>=1 && chapter<=6 && Record.screen=="shop" && Record.flags.Contains(PendingMerchant)) BeginConversation("merchant");
            else if(Record.screen=="shop" || Record.screen=="result") Show(Record.screen,Record.screen=="shop"?"":"수호령의 사슬이 풀렸다.");
            else if(!Record.ending && !Record.flags.Contains("intro"+chapter) && (chapter==0 || chapter==7)) BeginConversation("intro");
        }
        // 저장된 장비·소모 상태를 런타임 변수와 화면 표현에 반영한다.
        private void RestoreInventory(){packedVessel=Record.packedVessel;packedSeed=Record.packedSeed;vessel=Record.vessel;seed=Record.seed;motor.FeatherReady=Record.feather;Magnet=Record.magnet;SyncArmor();}
        // 현재 소지 상태와 체크포인트에 속한 아이템 목록을 저장 데이터에 옮긴다.
        private void Snapshot(){Record.packedVessel=packedVessel;Record.packedSeed=packedSeed;Record.vessel=vessel;Record.seed=seed;Record.feather=motor.FeatherReady;Record.magnet=Magnet;Record.itemsAtCheckpoint=new List<string>(Items);}
        // 충돌 코드에서 피해를 요청할 수 있도록 피해 판정 메서드를 호출한다.
        public void Hurt(float? sourceX=null)
        {
            TryHurt(sourceX);
        }

        // 현재 피해를 받을 수 있는지 확인한 뒤, 생명 그릇이 있으면 소모하고 넉백을 준다. 남은 방어가 없으면 사망 흐름으로 간다.
        internal bool TryHurt(float? sourceX=null)
        {
            // 'panel!="" || Time.time<safeUntil || Record.ending'에 해당하면 기능이 성립할 조건이 아니므로 곧바로 실패로 끝낸다.
            if(panel!="" || Time.time<safeUntil || Record.ending) return false;
            // 'vessel'이 성립할 때 이 분기의 처리를 실행한다.
            if(vessel)
            {
                Signal(FieldSound.Shatter);
                vessel=false;
                SyncArmor();
                // 'vesselBreakEffect'이 성립할 때 이 분기의 처리를 실행한다.
                if(vesselBreakEffect)
                {
                    var burst=Instantiate(vesselBreakEffect,body.position+Vector2.up*.48f,Quaternion.identity,transform);
                    burst.GetComponent<SpriteRenderer>().sortingOrder=7;
                    // 역할이 끝난 객체를 이후 갱신과 판정에서 정리한다.
                    Destroy(burst,.45f);
                }
                // 그릇이 깨진 뒤 짧게 다시 맞지 않도록 피해 유예 종료 시각을 지정한다.
                safeUntil=Time.time+.9f;
                // 위치 또는 방향 계산에 쓸 중간값이나 참조를 현재 호출에 보관한다.
                int direction=sourceX.HasValue && Mathf.Abs(body.position.x-sourceX.Value)>.01f ?
                    (body.position.x>sourceX.Value ? 1 : -1) : -facing;
                motor.Knockback(direction);
                // 타이밍 처리에 사용할 cameraImpactUntil의 상태를 갱신한다.
                cameraImpactUntil=Time.unscaledTime+.15f;
            }
            else {Cue(impactSound);Die();}
            return true;
        }
#if UNITY_EDITOR || CAMPAIGN_PLAYER_QA
        // 호출자가 값을 읽는 시점에 오른쪽 식을 계산해 전달한다.
        internal bool DyingForAudit => panel=="death";
#endif
        // 찍기와 씨앗 소지 여부에 따라 강화 반동을 정하고 CampaignMotor에 반동을 요청한다.
        public void Bounce()
        {
            bool enhanced=motor.IsStomping&&seed;
            // 'enhanced'이 성립할 때 이 분기의 처리를 실행한다.
            if(enhanced)seed=false;
            // 접촉이나 명중 처리에 사용할 hittingEnemy의 상태를 갱신한다.
            hittingEnemy=true;motor.Rebound(enhanced);hittingEnemy=false;
            Signal(FieldSound.Rebound);
        }
        // 입력된 아이템의 종류와 이미 수집했는지에 따라 수집과 저장 처리를 나눈다.
        public bool Pickup(CampaignPickup p)
        {
            // 'panel!="" || Record==null'에 해당하면 기능이 성립할 조건이 아니므로 곧바로 실패로 끝낸다.
            if(panel!="" || Record==null) return false;
            // 'p.kind<3'이 성립할 때 이 분기의 처리를 실행한다.
            if(p.kind<3)
            {
                // '!Record.collected.Contains(p.id)'이 성립할 때 이 분기의 처리를 실행한다.
                if(!Record.collected.Contains(p.id))
                    CommitProgress(()=>{Record.collected.Add(p.id);Record.earned+=p.kind==0?1:p.kind==1?3:0;},
                        ()=>
                        {
                            // '!p'일 때 뒤쪽 갱신을 건너뛰고 현재 호출을 끝낸다.
                            if(!p)return;
                            // GameObject의 활성 상태를 바꿔 표시와 컴포넌트 동작을 갱신한다.
                            p.gameObject.SetActive(false);
                            Signal(p.kind==2?FieldSound.Gold:FieldSound.Coin);
                        },"coin:"+p.id);
                return false;
            }
            else
            {
                // 'p.kind==3 && vessel || p.kind==4 && seed || p.kind==5 && motor.FeatherReady'에 해당하면 기능이 성립할 조건이 아니므로 곧바로 실패로 끝낸다.
                if(p.kind==3 && vessel || p.kind==4 && seed || p.kind==5 && motor.FeatherReady) return false;
                // 'p.kind==3'이 성립할 때 이 분기의 처리를 실행한다.
                if(p.kind==3){vessel=true;SyncArmor();} if(p.kind==4)seed=true; if(p.kind==5)motor.FeatherReady=true; if(p.kind==6)Magnet=8;
                Items.Add(p.id);
            }
            Signal(FieldSound.Relic);return true;
        }
        // 지정된 화면과 메시지를 활성화하면서 게임 중 입력 흐름을 조정한다.
        private void Show(string screen, string text)
        {
            // 화면 조작 처리에 사용할 panel의 상태를 갱신한다.
            panel = screen;
            message = text;
            // 타이밍 처리에 사용할 Time.timeScale의 상태를 갱신한다.
            Time.timeScale = 0;
            // 'IsSpeechPanel(screen)'일 때 뒤쪽 갱신을 건너뛰고 현재 호출을 끝낸다.
            if(IsSpeechPanel(screen)){RenderSpeech();return;}
            // 'dialogueLayer'이 성립할 때 이 분기의 처리를 실행한다.
            if(dialogueLayer)dialogueLayer.SetActive(false);
            RefreshDialog();
        }

        // 열려 있던 화면을 닫고 진행 가능한 상태로 돌아간다.
        private void Close()
        {
            // 화면 조작 처리에 사용할 panel의 상태를 갱신한다.
            panel = "";
            // 'dialogueLayer'이 성립할 때 이 분기의 처리를 실행한다.
            if(dialogueLayer)dialogueLayer.SetActive(false);
            // GameObject의 활성 상태를 바꿔 표시와 컴포넌트 동작을 갱신한다.
            dialogRoot.SetActive(false);
            // 화면 조작 처리에 사용할 hudGroup.alpha의 상태를 갱신한다.
            hudGroup.alpha = 1;
            // 타이밍 처리에 사용할 Time.timeScale의 상태를 갱신한다.
            Time.timeScale = 1;
        }

        // 동일한 키라도 현재 열린 패널에 따라 다른 행동을 실행한다.
        private void HandleMenuAction(KeyCode key)
        {
            // 'CampaignSceneTransition.Busy || !isActiveAndEnabled'일 때 뒤쪽 갱신을 건너뛰고 현재 호출을 끝낸다.
            if(CampaignSceneTransition.Busy || !isActiveAndEnabled)return;
            // 'panel=="loadError"'일 때 뒤쪽 갱신을 건너뛰고 현재 호출을 끝낸다.
            if(panel=="loadError"){if(key==KeyCode.Return)CampaignSceneTransition.Retry?.Invoke();return;}
            // 'panel=="saveError"'이 성립할 때 이 분기의 처리를 실행한다.
            if(panel=="saveError")
            {
                // 'key==KeyCode.Return'이 성립할 때 이 분기의 처리를 실행한다.
                if(key==KeyCode.Return)RetryCommit();
                return;
            }
            // 'SavePending && panel!=""'이 성립할 때 이 분기의 처리를 실행한다.
            if(SavePending && panel!="")
            {
                // '(panel=="shop" || panel=="result" || panel=="pause") && (key==KeyCode.Return || key==KeyCode.T || key==KeyCode.E...'이 성립할 때 이 분기의 처리를 실행한다.
                if((panel=="shop" || panel=="result" || panel=="pause") &&
                   (key==KeyCode.Return || key==KeyCode.T || key==KeyCode.Escape))
                {waitingMenuPanel=panel;waitingMenuKey=key;}
                return;
            }
            // 'panel=="settings"'이 성립할 때 이 분기의 처리를 실행한다.
            if(panel=="settings")
            {
                // 'key==KeyCode.Escape'이 성립할 때 이 분기의 처리를 실행한다.
                if(key==KeyCode.Escape){PlayerPrefs.Save();Show("pause","");FocusCommand(KeyCode.S);}
                else ChangeSetting(key);
                return;
            }
            // 'panel=="skip"'이 성립할 때 이 분기의 처리를 실행한다.
            if(panel=="skip")
            {
                // 'key==KeyCode.Escape'이 성립할 때 이 분기의 처리를 실행한다.
                if(key==KeyCode.Escape)Show(storyPanel,storyMessage);
                else if(key==KeyCode.Return)AdvanceSpeech(true);
                return;
            }
            // 'InConversation && key==KeyCode.Escape'이 성립할 때 이 분기의 처리를 실행한다.
            if(InConversation && key==KeyCode.Escape)
            {
                // 화면 조작 처리에 사용할 storyPanel의 상태를 갱신한다.
                storyPanel=panel;storyMessage=message;Show("skip","이 기억을 건너뛸까요?");return;
            }
            // 'panel == "shop" && key == KeyCode.Escape'이 성립할 때 이 분기의 처리를 실행한다.
            if (panel == "shop" && key == KeyCode.Escape)
            {
                CommitProgress(()=>Record.screen="result",()=>Show("result","수호령의 사슬이 풀렸다."));
            }
            else if (panel == "shop" && key == KeyCode.Alpha1) Buy(true);
            else if (panel == "shop" && key == KeyCode.Alpha2) Buy(false);
            else if (panel == "result" && chapter>0 && key == KeyCode.S)
            {
                CommitProgress(()=>{
                    // 진행 저장 처리에 사용할 Record.screen의 상태를 갱신한다.
                    Record.screen="shop";
                    // '!Record.flags.Contains("greeted"+chapter)'이 성립할 때 이 분기의 처리를 실행한다.
                    if(!Record.flags.Contains("greeted"+chapter))Record.Flag(PendingMerchant);
                },()=>{
                    // 'Record.flags.Contains(PendingMerchant)'이 성립할 때 이 분기의 처리를 실행한다.
                    if(Record.flags.Contains(PendingMerchant))BeginConversation("merchant");
                    else Show("shop","");
                });
            }
            else if ((panel == "shop" || panel == "result") && key == KeyCode.Return) NextChapter();
            else if (panel == "pause" && key == KeyCode.R) { Close(); RestartCheckpoint(); }
            else if (panel == "pause" && key == KeyCode.S) Show("settings","");
            else if (panel == "pause" && key == KeyCode.Escape) Close();
            else if (((panel == "pause" || panel == "result") && key == KeyCode.T) || (panel == "complete" && key == KeyCode.Return))
            {
                LoadCampaignScene("TitleScreen");
            }
            else if(InConversation && key==KeyCode.Return)AdvanceSpeech(false);
        }

        // 식별과 필터 관련 상태를 필드에 두어 다음 호출과 프레임에서도 읽는다.
        private static readonly KeyCode[] MenuKeys = { KeyCode.Return, KeyCode.Escape, KeyCode.Alpha1, KeyCode.Alpha2, KeyCode.R, KeyCode.S, KeyCode.T };
        // 열린 대화나 메뉴를 우선 처리해 그 프레임의 일반 게임 입력이 개입하는 것을 막는다.
        private bool TickFlow()
        {
            // 'CampaignSceneTransition.Busy || panel=="death" || panel=="crossing"'을 충족하면 다른 후보를 검사할 필요 없이 성공을 알린다.
            if(CampaignSceneTransition.Busy || panel=="death" || panel=="crossing")return true;
            AnimatePlayer();
            FieldAudio();
            UpdateHud();
            // 'panel != ""'이 성립할 때 이 분기의 처리를 실행한다.
            if (panel != "")
            {
                // 'panel == "settings" && preferences.HandleKeyMenu(true)'을 충족하면 다른 후보를 검사할 필요 없이 성공을 알린다.
                if (panel == "settings" && preferences.HandleKeyMenu(true)) return true;
                // '!InConversation && HandleDialogNavigation()'을 충족하면 다른 후보를 검사할 필요 없이 성공을 알린다.
                if(!InConversation && HandleDialogNavigation())return true;
                // 현재 후보와 결과를 구분해서 처리하기 위해 컬렉션을 하나씩 순회한다.
                foreach (var key in MenuKeys)
                {
                    // '!CampaignInput.Down(key)'에 해당하는 후보를 제외하고 다음 후보로 간다.
                    if (!CampaignInput.Down(key)) continue;
                    HandleMenuAction(key);
                    break;
                }
                return true;
            }
            // 'CampaignInput.Down(KeyCode.Escape)'을 충족하면 다른 후보를 검사할 필요 없이 성공을 알린다.
            if(CampaignInput.Down(KeyCode.Escape)){Show("pause","일시정지");return true;}
            // '!Record.ending && !motor.ControlsLocked'이 성립할 때 이 분기의 처리를 실행한다.
            if(!Record.ending && !motor.ControlsLocked) UsePouchItems();
            Magnet=Mathf.Max(0,Magnet-Time.deltaTime);
            return TryOpenChapterMemory();
        }
        // 잔액과 소지 조건을 먼저 확인하고, 비용 차감과 아이템 수령을 같은 저장 요청 안에서 처리한다.
        private void Buy(bool buyVessel)
        {
            // 'panel!="shop" || SavePending'일 때 뒤쪽 갱신을 건너뛰고 현재 호출을 끝낸다.
            if(panel!="shop" || SavePending)return;
            // 화면 조작 계산에 쓸 중간값이나 참조를 현재 호출에 보관한다.
            int selected=buyVessel?0:1;
            PreviewStock(selected);
            int price=StockPrices[selected];
            // '(buyVessel?packedVessel:packedSeed)||Record.wallet<price'일 때 뒤쪽 갱신을 건너뛰고 현재 호출을 끝낸다.
            if((buyVessel?packedVessel:packedSeed)||Record.wallet<price)return;
            CommitProgress(()=>{Record.wallet-=price;if(buyVessel)Record.packedVessel=true;else Record.packedSeed=true;},()=>{
                // 'buyVessel'이 성립할 때 이 분기의 처리를 실행한다.
                if(buyVessel)packedVessel=true;else packedSeed=true;
                Signal(FieldSound.Purchase);message=StockNames[selected]+"을 챙겼다.";RefreshDialog();
            });
        }
        // 현재 구역과 진행 조건에 맞춰 정산·다음 구역 또는 엔딩 완료를 처리한다.
        private void ExitChapter()
        {
            // 'arena && !arena.Defeated'일 때 뒤쪽 갱신을 건너뛰고 현재 호출을 끝낸다.
            if(arena && !arena.Defeated){ShowFieldHint("수호령이 출구를 막고 있다.");return;}
            // 'chapter==0 && (!motor.IsGrounded || Mathf.Abs(body.position.y-Floor(length-1))>.4f)'일 때 뒤쪽 갱신을 건너뛰고 현재 호출을 끝낸다.
            if(chapter==0 && (!motor.IsGrounded || Mathf.Abs(body.position.y-Floor(length-1))>.4f))return;
            // 'ExitElement!=0 && !ExitMeetingComplete'일 때 뒤쪽 갱신을 건너뛰고 현재 호출을 끝낸다.
            if(ExitElement!=0 && !ExitMeetingComplete)return;
            // 'chapter==7'이 성립할 때 이 분기의 처리를 실행한다.
            if(chapter==7)
            {
                // '!Record.ending'일 때 뒤쪽 갱신을 건너뛰고 현재 호출을 끝낸다.
                if(!Record.ending){ShowFieldHint("정령왕이 아직 제단을 지키고 있다.");return;}
                // Let a jumping player land beside the sibling before their reunion.
                // 위치 또는 방향 처리에 사용할 body.position의 상태를 갱신한다.
                body.position = new Vector2(ReunionX, body.position.y);
                // 속도 처리에 사용할 body.velocity의 상태를 갱신한다.
                body.velocity = new Vector2(0, body.velocity.y);
                // '!motor.IsGrounded || Mathf.Abs(body.position.y - Floor(ReunionX)) > .4f'일 때 뒤쪽 갱신을 건너뛰고 현재 호출을 끝낸다.
                if (!motor.IsGrounded || Mathf.Abs(body.position.y - Floor(ReunionX)) > .4f) return;
                // 속도 처리에 사용할 body.velocity의 상태를 갱신한다.
                body.velocity = Vector2.zero;
                StandHuman();
                BeginConversation("farewell");
                return;
            }
            FinishChapter(false);
        }

        // 구역 정산에 필요한 진행 변경을 저장 흐름에 요청한다. 중복 정산을 확인한다.
        private void FinishChapter(bool joined)
        {
            CommitProgress(()=>{
                // 'joined'이 성립할 때 이 분기의 처리를 실행한다.
                if(joined)
                {
                    Record.GrantSpirit(ExitElement);
                    // 진행 저장 처리에 사용할 Record.equipped의 상태를 갱신한다.
                    Record.equipped=ExitElement;
                    Record.flags.Remove(PendingGift);
                }
                string settlement="settled"+chapter;
                // '!Record.flags.Contains(settlement)'이 성립할 때 이 분기의 처리를 실행한다.
                if(!Record.flags.Contains(settlement))
                {
                    // 'chapter>0'이 성립할 때 이 분기의 처리를 실행한다.
                    if(chapter>0)Record.wallet+=Record.earned;
                    Record.Flag(settlement);
                }
                // 'chapter>0'이 성립할 때 이 분기의 처리를 실행한다.
                if(chapter>0){Record.earned=0;Record.screen="result";}
                Snapshot();
            },()=>{
                // 'joined'이 성립할 때 이 분기의 처리를 실행한다.
                if(joined)
                {
                    ownedSpiritCount=Record.SpiritCount;
                    equippedSpirit=Record.equipped;
                    ApplySpiritForm(true);
                }
                Signal(FieldSound.Result);
                Show("result","");
            });
        }
        // 심장을 되찾은 뒤 엔딩용 이동·표현으로 넘어갈 상태와 저장을 준비한다.
        public void BeginEnding()
        {
            // '!Record.ending || WalkingHome'일 때 뒤쪽 갱신을 건너뛰고 현재 호출을 끝낸다.
            if(!Record.ending || WalkingHome)return;
            WalkingHome=true;
            motor.SetHomewardPace();
            // 'arena'이 성립할 때 이 분기의 처리를 실행한다.
            if(arena)arena.gameObject.SetActive(false);
            // 'homecomingSky && distantRuins'이 성립할 때 이 분기의 처리를 실행한다.
            if(homecomingSky && distantRuins)distantRuins.sprite=homecomingSky;
            // 'chapterMasonry'이 성립할 때 이 분기의 처리를 실행한다.
            if(chapterMasonry)
            {
                // 현재 후보와 결과를 구분해서 처리하기 위해 컬렉션을 하나씩 순회한다.
                foreach(var section in chapterMasonry.transform.parent.GetComponentsInChildren<UnityEngine.Tilemaps.TilemapRenderer>())
                    // 'section.enabled'이 성립할 때 이 분기의 처리를 실행한다.
                    if(section.enabled)
                    {
                        var tiles=section.GetComponent<UnityEngine.Tilemaps.Tilemap>();
                        tiles.SwapTile(altarCap,bridgeCap);
                        tiles.SwapTile(altarWall,bridgeWall);
                    }
            }
            ReturnToSiblingPath();
            // 'visual'이 성립할 때 이 분기의 처리를 실행한다.
            if(visual){visual.SetActive(false);Destroy(visual);}if(companion){companion.SetActive(false);Destroy(companion);}
            heroAnimator=null;boneArmor=null;
            // 화면 표현 처리에 사용할 visual의 상태를 갱신한다.
            visual=new GameObject("Human");visual.transform.SetParent(hero.transform,false);
            humanRenderer=visual.AddComponent<SpriteRenderer>();
            // 화면 표현 처리에 사용할 walkingFrames의 상태를 갱신한다.
            walkingFrames=Resources.LoadAll<Sprite>("HomewardWalk");
            System.Array.Sort(walkingFrames,(a,b)=>string.CompareOrdinal(a.name,b.name));
            StandHuman();
            siblingRenderer=new GameObject("Sibling").AddComponent<SpriteRenderer>();
            // 화면 표현 처리에 사용할 siblingRenderer.sprite의 상태를 갱신한다.
            siblingRenderer.sprite=sibling;
            siblingRenderer.flipX=true;
            float siblingX=Record.complete?BridgeEndX+JoinedDistance:ReunionX+.78f;
            // 위치 또는 방향 처리에 사용할 siblingRenderer.transform.position의 상태를 갱신한다.
            siblingRenderer.transform.position=new Vector2(siblingX,Floor(siblingX));
            // 'Record.complete'이 성립할 때 이 분기의 처리를 실행한다.
            if(Record.complete)siblingRenderer.flipX=false;
            status.text="심장이 돌아왔다. 오른쪽의 동생에게 걸어가자.";
        }
        private void ReturnToSiblingPath()
        {
            float entryX=Record.complete?BridgeEndX:ReunionX-8;
            motor.ResetAtCheckpoint();
            // 위치 또는 방향 처리에 사용할 body.position의 상태를 갱신한다.
            body.position=new Vector2(entryX,Floor(entryX)+.02f);
            // 속도 처리에 사용할 body.velocity의 상태를 갱신한다.
            body.velocity=Vector2.zero;
            StandHuman();
        }
        public float Floor(float x)
        {
            // 현재 위치와 판정 모양을 바탕으로 공간을 검사한 결과를 보관한다.
            var hit=Physics2D.Raycast(new Vector2(x,12),Vector2.down,24,LayerMask.GetMask("Platform"));
            return hit.collider?hit.point.y:0;
        }
        // 다음 구역이 시작할 진행 정보를 준비하고 씬 전환 흐름으로 연결한다.
        private void NextChapter()
        {
            CommitProgress(()=>{
                // 진행 저장 처리에 사용할 Record.equipped의 상태를 갱신한다.
                Record.equipped=equippedSpirit;
                // 'chapter==0'이 성립할 때 이 분기의 처리를 실행한다.
                if(chapter==0)Record.flags.Remove("pendingWindGift");
                // 진행 저장 처리에 사용할 Record.chapter의 상태를 갱신한다.
                Record.chapter=chapter+1;Record.checkpoint=2;Record.screen="";
                Snapshot();Record.itemsAtCheckpoint.Clear();Record.magnet=0;Record.feather=false;
            },()=>LoadCampaignScene(Scenes[chapter+1]));
        }
    }
}
