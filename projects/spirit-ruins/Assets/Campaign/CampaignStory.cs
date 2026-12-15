// 면접 공부 · 정령과 조우하는 위치와 대화·구출·동료 획득 조건을 관리한다.
// UnityEngine의 타입을 전체 이름 없이 사용한다.
using UnityEngine;

// 프로젝트 타입을 같은 이름의 다른 라이브러리 코드와 구분한다.
namespace SpiritRuins.Campaign
{
    // partial로 나뉜 파일들이 컴파일 시 하나의 클래스로 합쳐진다.
    public partial class CampaignStage
    {
        // 소리 관련 상태를 필드에 두어 다음 호출과 프레임에서도 읽는다.
        public static readonly int[] RescueColumns = {0,57,49,51,51,49,50};
        public static readonly int[] MemoryColumns = {0,72,68,66,74,68,73};
        // 통로와 장치 관련 상태를 필드에 두어 다음 호출과 프레임에서도 읽는다.
        private static readonly int[] FirstDevice = {0,66,61,62,0,61,61};
        private static readonly string[] FirstSkillHint = {"","씨앗 위에서 {0}  튀어 오르기","{0}  증기 식히기","{0}  덩굴 태우기",
            "{0}  돌진    {1} + {0}  상승","{0}  그림자 막 통과","{0}  별길 밝히기"};
        // 소리 관련 상태를 필드에 두어 다음 호출과 프레임에서도 읽는다.
        private static readonly string[] RescuePrompt = {"","길게 눌러 찍기","배수 레버 열기",
            "화로 앞 무게판 밟기","풍향판 걸쇠 풀기","등불 덮개 닫기","렌즈 조정판 밟기"};
        // 통로와 장치 관련 상태를 필드에 두어 다음 호출과 프레임에서도 읽는다.
        public SpriteRenderer captiveSpirit, rescueDevice, memoryRelic;
        private SpriteRenderer exitSpirit;
        // 지면과 발 위치 관련 상태를 필드에 두어 다음 호출과 프레임에서도 읽는다.
        private float exitSpiritFloor;
        // 호출자가 값을 읽는 시점에 오른쪽 식을 계산해 전달한다.
        private string ReleasedShrine => "looseShrineSpirit"+chapter;
        // 호출자가 값을 읽는 시점에 오른쪽 식을 계산해 전달한다.
        private int ExitElement => chapter < 6 ? CampaignEnemy.WeaknessOf(chapter + 1) : 0;
        // 호출자가 값을 읽는 시점에 오른쪽 식을 계산해 전달한다.
        private bool ExitMeetingComplete => Record.flags.Contains("settled"+chapter);
        // 호출자가 값을 읽는 시점에 오른쪽 식을 계산해 전달한다.
        private string PendingGift => chapter == 0 ? "pendingWindGift" : "pendingExitGift"+chapter;

        private void SetUpExitSpirit()
        {
            // 'ExitElement == 0 || ExitMeetingComplete && !Record.flags.Contains(PendingGift)'일 때 뒤쪽 갱신을 건너뛰고 현재 호출을 끝낸다.
            if (ExitElement == 0 || ExitMeetingComplete && !Record.flags.Contains(PendingGift)) return;
            var actor = new GameObject("Waiting exit spirit");
            actor.transform.SetParent(transform, false);
            exitSpirit = actor.AddComponent<SpriteRenderer>();
            SetMeetingPortrait(exitSpirit, ExitElement);
            // 지면과 발 위치 처리에 사용할 exitSpiritFloor의 상태를 갱신한다.
            exitSpiritFloor = Floor(length - 1);
            // 개수나 순서, 인덱스가 필요한 처리이므로 지정한 범위에서 반복한다.
            for (float x = length - 7; x <= length - 2; x += .5f)
                // 지면과 발 위치 처리에 사용할 exitSpiritFloor의 상태를 갱신한다.
                exitSpiritFloor = Mathf.Max(exitSpiritFloor, Floor(x));
            // 'panel == "gift"'이 성립할 때 이 분기의 처리를 실행한다.
            if (panel == "gift")
            {
                // 위치 또는 방향 처리에 사용할 body.position의 상태를 갱신한다.
                body.position = new Vector2(length - 1, Floor(length - 1) + .05f);
                FramePlayerAndGuardian(true);
            }
            PositionExitSpirit();
        }

        private static void SetMeetingPortrait(SpriteRenderer actor, int element)
        {
            // 화면 표현 처리에 사용할 actor.sprite의 상태를 갱신한다.
            actor.sprite = PortraitOf((Voice)(element - 1));
            actor.sortingOrder = 8;
            // 화면 표현 처리에 사용할 actor.transform.localScale의 상태를 갱신한다.
            actor.transform.localScale = Vector3.one * (1.3f / actor.sprite.bounds.size.y);
            // 'element == 5'이 성립할 때 이 분기의 처리를 실행한다.
            if (element == 5)
            {
                // Lift the violet midtones against the corridor masonry. Transparent texels stay clear.
                var properties = new MaterialPropertyBlock();
                actor.GetPropertyBlock(properties);
                properties.SetVector("_Color", new Vector4(1.85f, 1.85f, 1.75f, 1));
                actor.SetPropertyBlock(properties);
            }
        }

        // 출구 정령의 화면 위치를 움직인다. 접촉 검사도 같은 시점의 실제 위치를 쓴다.
        private void PositionExitSpirit()
        {
            bool speaking = panel == "gift" || (panel == "skip" && storyPanel == "gift");
            exitSpirit.enabled = speaking || (!ExitMeetingComplete && (!arena || arena.Defeated));
            // 'companion && equippedSpirit == ExitElement'이 성립할 때 이 분기의 처리를 실행한다.
            if (companion && equippedSpirit == ExitElement) companion.SetActive(!speaking);
            // '!exitSpirit.enabled'일 때 뒤쪽 갱신을 건너뛰고 현재 호출을 끝낸다.
            if (!exitSpirit.enabled) return;

            float x = length - 4.2f + Mathf.Sin(Time.time * 1.05f) * 2.8f;
            float near = Mathf.InverseLerp(6f, 2.5f, Mathf.Abs(body.position.x - x));
            float y = Mathf.Lerp(exitSpiritFloor + 1.45f, Mathf.Clamp(body.position.y, exitSpiritFloor - 3, exitSpiritFloor) + .73f, near);
            // 'speaking'이 성립할 때 이 분기의 처리를 실행한다.
            if (speaking)
            {
                x = body.position.x - 1.4f;
                y = body.position.y + 1.4f;
            }
            y += Mathf.Sin(Time.unscaledTime * 3.2f) * .15f;
            exitSpirit.flipX = body.position.x > x;
            // 위치 또는 방향 처리에 사용할 exitSpirit.transform.position의 상태를 갱신한다.
            exitSpirit.transform.position = new Vector3(Mathf.Round(x * 16) / 16, Mathf.Round(y * 16) / 16, 0);
        }
        // 현재 스프라이트 중심에서 플레이어 콜라이더의 가장 가까운 점을 구해, 그 거리가 접촉 반경 안인지 비교한다.
        private bool TouchingSpirit(SpriteRenderer spirit)
        {
            // '!spirit || !spirit.enabled'에 해당하면 기능이 성립할 조건이 아니므로 곧바로 실패로 끝낸다.
            if (!spirit || !spirit.enabled) return false;
            // 판정 크기 계산에 쓸 중간값이나 참조를 현재 호출에 보관한다.
            Bounds bounds = spirit.bounds;
            Vector2 spiritCenter = bounds.center;
            // 현재 위치와 판정 모양을 바탕으로 공간을 검사한 결과를 보관한다.
            Vector2 pointOnPlayer = HeroCollider.ClosestPoint(spiritCenter);
            // 접촉이나 명중 계산에 쓸 중간값이나 참조를 현재 호출에 보관한다.
            float contactRadius = Mathf.Min(bounds.extents.x, bounds.extents.y);
            return (pointOnPlayer - spiritCenter).sqrMagnitude <= contactRadius * contactRadius;
        }

        // 출구 정령에 닿아 대화·획득으로 넘어갈 수 있는 조건인지 판단한다.
        private bool MeetExitSpirit()
        {
            // '!exitSpirit || ExitMeetingComplete || (arena && !arena.Defeated)'에 해당하면 기능이 성립할 조건이 아니므로 곧바로 실패로 끝낸다.
            if (!exitSpirit || ExitMeetingComplete || (arena && !arena.Defeated)) return false;
            PositionExitSpirit();
            // '!TouchingSpirit(exitSpirit)'에 해당하면 기능이 성립할 조건이 아니므로 곧바로 실패로 끝낸다.
            if (!TouchingSpirit(exitSpirit)) return false;
            CommitProgress(()=>Record.Flag(PendingGift),()=>{
                // 'panel != "death"'이 성립할 때 이 분기의 처리를 실행한다.
                if (panel != "death") BeginConversation("gift");
            },"meetExitSpirit");
            return true;
        }

        internal bool HasArenaMemory(Vector2 entrance)
        {
            // 'chapter<1 || chapter>6 || Record.flags.Contains("clue"+chapter)'을 충족하면 다른 후보를 검사할 필요 없이 성공을 알린다.
            if(chapter<1 || chapter>6 || Record.flags.Contains("clue"+chapter))return true;
            // 소리 계산에 쓸 중간값이나 참조를 현재 호출에 보관한다.
            bool rescued=Record.HasRescued(chapter);
            int column=rescued && chapter!=4?FirstDevice[chapter]:rescued?65:RescueColumns[chapter];
            // Players already past the threshold can still return from inside the empty arena.
            Vector2 anchor=Mathf.Abs(body.position.x-entrance.x)<2.6f ? entrance : body.position;
            OfferWorldPrompt(anchor+Vector2.up*1.55f,rescued?"기억의 흔적으로":"갇힌 정령에게");
            // '!CampaignInput.Down(CampaignAction.Interact)'에 해당하면 기능이 성립할 조건이 아니므로 곧바로 실패로 끝낸다.
            if(!CampaignInput.Down(CampaignAction.Interact))return false;
            // Return to previously walked solid ground. The saved checkpoint stays at the arena.
            float x=column-1.5f;
            // 현재 위치와 판정 모양을 바탕으로 공간을 검사한 결과를 보관한다.
            var floor=Physics2D.Raycast(new Vector2(x,12),Vector2.down,24,LayerMask.GetMask("Platform"));
            // 'floor.collider'이 성립할 때 이 분기의 처리를 실행한다.
            if(floor.collider)
            {
                // 위치 또는 방향 처리에 사용할 body.position의 상태를 갱신한다.
                body.position=new Vector2(x,floor.point.y+.12f);
                // 속도 처리에 사용할 body.velocity의 상태를 갱신한다.
                body.velocity=Vector2.zero;
                motor.ResetAtCheckpoint();
            }
            return false;
        }
        // 호출자가 값을 읽는 시점에 오른쪽 식을 계산해 전달한다.
        internal bool ShowingBridgeIntro => chapter==0 && (panel=="intro" || panel=="skip" && storyPanel=="intro");
        // 호출자가 값을 읽는 시점에 오른쪽 식을 계산해 전달한다.
        internal Transform StoryBackdrop => dialogueLayer.transform;
        private bool shrineImpact;
        private bool memoryAwaitingLanding;
        private bool checkedFirstHint;
        private RectTransform firstHint;
        // 위치 또는 방향 관련 상태를 필드에 두어 다음 호출과 프레임에서도 읽는다.
        private Vector3 hintWorldPosition;
        // 타이밍 관련 상태를 필드에 두어 다음 호출과 프레임에서도 읽는다.
        private float hintUntil;
        // 식별과 필터 관련 상태를 필드에 두어 다음 호출과 프레임에서도 읽는다.
        private string practiceFlag;

        // 정령이나 속성 관련 상태를 필드에 두어 다음 호출과 프레임에서도 읽는다.
        private int lastResonanceElement;
        private string resonanceHint;

        private void ShowResonancePrompt(CampaignDevice device)
        {
            // 정령이나 속성 계산에 쓸 중간값이나 참조를 현재 호출에 보관한다.
            int element=device && device.element!=equippedSpirit?device.element:0;
            // 'element==0'일 때 뒤쪽 갱신을 건너뛰고 현재 호출을 끝낸다.
            if(element==0)return;
            // 'element!=lastResonanceElement'이 성립할 때 이 분기의 처리를 실행한다.
            if(element!=lastResonanceElement)
            {
                // 정령이나 속성 처리에 사용할 lastResonanceElement의 상태를 갱신한다.
                lastResonanceElement=element;
                resonanceHint=Names[element]+" 문양 공명";
            }
            ShowFieldHint(CampaignBindings.Label(CampaignAction.Skill) + "  " + resonanceHint);
        }

        internal void ShowBridgeGameplayActor(bool visible)
        {
            // 'visual'이 성립할 때 이 분기의 처리를 실행한다.
            if(visual)visual.SetActive(visible);
        }

        private void OnEnable()
        {
            // 'motor && chapter==1'이 성립할 때 이 분기의 처리를 실행한다.
            if (motor && chapter==1) motor.Impact += StrikeShrine;
        }

        private void OnDisable()
        {
            // 'motor && chapter==1'이 성립할 때 이 분기의 처리를 실행한다.
            if (motor && chapter==1) motor.Impact -= StrikeShrine;
        }

        // 공격 판정에서 사당과 상호작용할 수 있는지 확인한다.
        private void StrikeShrine(bool stomp)
        {
            // 'stomp && rescueDevice && Mathf.Abs(body.position.x-rescueDevice.transform.position.x)<1.4f && Mathf.Abs(body.pos...'이 성립할 때 이 분기의 처리를 실행한다.
            if (stomp && rescueDevice && Mathf.Abs(body.position.x-rescueDevice.transform.position.x)<1.4f &&
                Mathf.Abs(body.position.y-rescueDevice.transform.position.y)<.7f) shrineImpact=true;
        }

        // 구출 가능 상태와 접촉 조건을 확인한다.
        private void TryRescueSpirit()
        {
            // 'chapter<1 || chapter>6 || !rescueDevice'일 때 뒤쪽 갱신을 건너뛰고 현재 호출을 끝낸다.
            if (chapter<1 || chapter>6 || !rescueDevice) return;
            bool freed=Record.HasRescued(chapter);
            // 통로와 장치 처리에 사용할 rescueDevice.color의 상태를 갱신한다.
            rescueDevice.color=freed ? new Color(.55f,.67f,.57f) : Color.white;
            // 'freed'일 때 뒤쪽 갱신을 건너뛰고 현재 호출을 끝낸다.
            if(freed){GuideFirstSkill();return;}
            // 'Record.flags.Contains(ReleasedShrine)'이 성립할 때 이 분기의 처리를 실행한다.
            if (Record.flags.Contains(ReleasedShrine))
            {
                RefreshShrineSpirit();
                // 'TouchingSpirit(captiveSpirit)'이 성립할 때 이 분기의 처리를 실행한다.
                if (TouchingSpirit(captiveSpirit)) MeetShrineSpirit();
                return;
            }
            Vector2 offset=body.position-(Vector2)rescueDevice.transform.position;
            bool nearby=Mathf.Abs(offset.x)<1.4f && Mathf.Abs(offset.y)<1.0f;
            bool pressure=chapter==3 || chapter==6;
            // 'Mathf.Abs(offset.x)<4 && Mathf.Abs(offset.y)<2.8f'이 성립할 때 이 분기의 처리를 실행한다.
            if(Mathf.Abs(offset.x)<4 && Mathf.Abs(offset.y)<2.8f)
                ShowShrineAction(nearby, pressure);
            bool release=chapter==1 ? shrineImpact : nearby && (pressure ? motor.IsGrounded : CampaignInput.Down(CampaignAction.Interact));
            // '!release'일 때 뒤쪽 갱신을 건너뛰고 현재 호출을 끝낸다.
            if(!release)return;
            shrineImpact=false;
            CommitProgress(()=>Record.Flag(ReleasedShrine),()=>Signal(FieldSound.Device));
        }

        // 사당에서 만난 정령의 대화와 구출 상태를 연결한다.
        private void MeetShrineSpirit()
        {
            CommitProgress(()=>
            {
                Record.flags.Remove(ReleasedShrine);
                Record.Flag("rescued"+chapter);
                Record.Flag(PendingRescue);
                // 진행 저장 처리에 사용할 Record.unlocked의 상태를 갱신한다.
                Record.unlocked=chapter;
                // 'Record.HasSpirit(chapter)'이 성립할 때 이 분기의 처리를 실행한다.
                if(Record.HasSpirit(chapter))Record.equipped=chapter;
            }, ()=>
            {
                // 'panel=="death"'일 때 뒤쪽 갱신을 건너뛰고 현재 호출을 끝낸다.
                if(panel=="death")return; // Respawn equips the saved spirit and opens its first line.
                // 'equippedSpirit!=Record.equipped'이 성립할 때 이 분기의 처리를 실행한다.
                if(equippedSpirit!=Record.equipped)
                {
                    equippedSpirit=Record.equipped;
                    ApplySpiritForm(true);
                }
                else Signal(FieldSound.Relic);
                BeginConversation("rescue");
            });
        }

        private void GuideFirstSkill()
        {
            int column=chapter==4?65:FirstDevice[chapter];
            float distance=body.position.x-(column+.5f);
            // 'firstHint'이 성립할 때 이 분기의 처리를 실행한다.
            if(firstHint)
            {
                // 'Time.time>=hintUntil || Mathf.Abs(distance)>5.5f || Record.flags.Contains(practiceFlag)'이 성립할 때 이 분기의 처리를 실행한다.
                if(Time.time>=hintUntil || Mathf.Abs(distance)>5.5f || Record.flags.Contains(practiceFlag))
                {
                    // 역할이 끝난 객체를 이후 갱신과 판정에서 정리한다.
                    Destroy(firstHint.gameObject);
                    firstHint=null;
                }
                else AnchorFirstHint();
                return;
            }
            // 'checkedFirstHint || distance< -4.6f || distance>1.5f'일 때 뒤쪽 갱신을 건너뛰고 현재 호출을 끝낸다.
            if(checkedFirstHint || distance< -4.6f || distance>1.5f)return;
            string id=chapter+".device."+column;
            // 식별과 필터 처리에 사용할 practiceFlag의 상태를 갱신한다.
            practiceFlag=chapter==4?"4.practiceGust":id+".used";
            string seen="firstSkillHint"+chapter;
            // 'Record.flags.Contains(seen) || Record.flags.Contains(practiceFlag)'일 때 뒤쪽 갱신을 건너뛰고 현재 호출을 끝낸다.
            if(Record.flags.Contains(seen) || Record.flags.Contains(practiceFlag)){checkedFirstHint=true;return;}
            CommitProgress(()=>Record.Flag(seen),()=>
            {
                checkedFirstHint=true;
                // 통로와 장치 계산에 쓸 중간값이나 참조를 현재 호출에 보관한다.
                var device=System.Array.Find(devices,d=>d.id==id);
                // 위치 또는 방향 처리에 사용할 hintWorldPosition의 상태를 갱신한다.
                hintWorldPosition=device?device.transform.position+Vector3.up*1.2f:
                    new Vector3(column+.5f,Floor(column+.5f)+1.55f);
                firstHint=Surface(hudGroup.transform,"First spirit skill hint",Ink).rectTransform;
                var hint=Label(firstHint,"Action",17,Parchment,TextAnchor.MiddleCenter);
                hint.text=(chapter!=1 && CanBorrow(chapter)?Names[chapter]+" 문양 공명  ·  ":"")+string.Format(FirstSkillHint[chapter], CampaignBindings.Label(chapter==1?CampaignAction.Attack:CampaignAction.Skill), CampaignBindings.Label(CampaignAction.AimUp));
                // 판정 크기 처리에 사용할 firstHint.sizeDelta의 상태를 갱신한다.
                firstHint.sizeDelta=new Vector2(hint.preferredWidth+22,32);
                Place(hint.rectTransform,0,0,1,1);
                // 타이밍 처리에 사용할 hintUntil의 상태를 갱신한다.
                hintUntil=Time.time+4;
                AnchorFirstHint();
            });
        }

        private void AnchorFirstHint()
        {
            RectTransformUtility.ScreenPointToLocalPointInRectangle((RectTransform)hudGroup.transform,
                follow.WorldToScreenPoint(hintWorldPosition),null,out var position);
            // 위치 또는 방향 처리에 사용할 firstHint.anchoredPosition의 상태를 갱신한다.
            firstHint.anchoredPosition=position;
        }

        private bool TryOpenChapterMemory()
        {
            // 'chapter<1 || chapter>6 || Record.flags.Contains("clue"+chapter) || !Record.HasRescued(chapter)'에 해당하면 기능이 성립할 조건이 아니므로 곧바로 실패로 끝낸다.
            if(chapter<1 || chapter>6 || Record.flags.Contains("clue"+chapter) || !Record.HasRescued(chapter))return false;
            // '!memoryAwaitingLanding'이 성립할 때 이 분기의 처리를 실행한다.
            if(!memoryAwaitingLanding)
            {
                float x=body.position.x;
                // 'chapter==4'이 성립할 때 이 분기의 처리를 실행한다.
                if(chapter==4)
                {
                    // '!Record.flags.Contains("4.practiceGust")'에 해당하면 기능이 성립할 조건이 아니므로 곧바로 실패로 끝낸다.
                    if(!Record.flags.Contains("4.practiceGust"))return false;
                    float distance=Mathf.Abs(x-(MemoryColumns[chapter]+.5f));
                    bool reachable=x>=MemoryColumns[chapter]-.45f && distance<=1.6f;
                    // 'distance<4 && memoryRelic'이 성립할 때 이 분기의 처리를 실행한다.
                    if(distance<4 && memoryRelic)
                        OfferWorldPrompt(memoryRelic.bounds.center+Vector3.up*(memoryRelic.bounds.extents.y+.28f),"도르래 걸쇠 풀기",reachable);
                    // '!reachable || !CampaignInput.Down(CampaignAction.Interact)'에 해당하면 기능이 성립할 조건이 아니므로 곧바로 실패로 끝낸다.
                    if(!reachable || !CampaignInput.Down(CampaignAction.Interact))return false;
                }
                else if(x<MemoryColumns[chapter]-.45f || !Record.flags.Contains(chapter+".device."+FirstDevice[chapter]+".used"))return false;
                // Crossing the marker or pulling the wind latch in midair counts immediately.
                memoryAwaitingLanding=true;
            }
            // '!motor.IsGrounded || motor.ControlsLocked'에 해당하면 기능이 성립할 조건이 아니므로 곧바로 실패로 끝낸다.
            if(!motor.IsGrounded || motor.ControlsLocked)return false;
            memoryAwaitingLanding=false;
            BeginConversation("clue");
            return true;
        }
    }
}
