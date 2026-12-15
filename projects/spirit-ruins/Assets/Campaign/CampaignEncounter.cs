// 면접 공부 · 경비병 처치, 통로 열기, 보상 복원을 서로 다른 진행 조건으로 관리한다.
// UnityEngine의 타입을 전체 이름 없이 사용한다.
using UnityEngine;

// 프로젝트 타입을 같은 이름의 다른 라이브러리 코드와 구분한다.
namespace SpiritRuins.Campaign
{
    // GameObject에 붙이며 Unity가 정해진 시점에 이 클래스의 메서드를 호출한다.
    public sealed class CampaignEncounter : MonoBehaviour
    {
        public CampaignStage stage;
        public CampaignEnemy guard;
        // 진행 저장 관련 상태를 필드에 두어 다음 호출과 프레임에서도 읽는다.
        public string recordKey;

        public BoxCollider2D barrier;
        public SpriteRenderer marker, lattice;
        public CampaignFieldTrap trap;
        // 진행 단계 관련 상태를 필드에 두어 다음 호출과 프레임에서도 읽는다.
        public Transform sluiceSteps;
        // 진행 단계 관련 상태를 필드에 두어 다음 호출과 프레임에서도 읽는다.
        private Vector3 raisedStepPosition;
        // 화면 표현 관련 상태를 필드에 두어 다음 호출과 프레임에서도 읽는다.
        public Sprite rewardSprite;
        public int rewardKind;
        public string rewardId;
        // 위치 또는 방향 관련 상태를 필드에 두어 다음 호출과 프레임에서도 읽는다.
        public Vector2 rewardPosition;

        // 화면 조작 관련 상태를 필드에 두어 다음 호출과 프레임에서도 읽는다.
        private Vector3 guardLabelOffset;
        private Vector3 latticeRest;
        // 통로와 장치 관련 상태를 필드에 두어 다음 호출과 프레임에서도 읽는다.
        private float bridgeArm;
        private bool passageOpen;
        private float lift, rewardFlight;
        private Vector3 flightOrigin, flightDestination;

        // 호출자가 값을 읽는 시점에 오른쪽 식을 계산해 전달한다.
        public CampaignEnemy Guard => guard;
        // 호출자가 값을 읽는 시점에 오른쪽 식을 계산해 전달한다.
        public bool Mandatory => barrier != null;
        // 호출자가 값을 읽는 시점에 오른쪽 식을 계산해 전달한다.
        public bool Cleared => stage.Record != null && stage.Record.flags.Contains(recordKey);
        // 호출자가 값을 읽는 시점에 오른쪽 식을 계산해 전달한다.
        public float GateX => transform.position.x;

        // 처음 실행할 때 이 객체에 필요한 상태와 참조를 준비한다.
        private void Start()
        {
            // 화면 조작 처리에 사용할 guardLabelOffset의 상태를 갱신한다.
            guardLabelOffset=Vector3.up*.94f;
            // 'lattice'이 성립할 때 이 분기의 처리를 실행한다.
            if(lattice){latticeRest=lattice.transform.position;bridgeArm=lattice.bounds.extents.y;}
            // 'sluiceSteps'이 성립할 때 이 분기의 처리를 실행한다.
            if(sluiceSteps)
            {
                // 진행 단계 처리에 사용할 raisedStepPosition의 상태를 갱신한다.
                raisedStepPosition=sluiceSteps.position;
                // GameObject의 활성 상태를 바꿔 표시와 컴포넌트 동작을 갱신한다.
                sluiceSteps.gameObject.SetActive(false);
            }
            // Older checkpoints beyond a newly installed shutter must still resume.
            // 'Mandatory && !Cleared && stage.Record.checkpoint+.5f>=GateX'이 성립할 때 이 분기의 처리를 실행한다.
            if(Mandatory && !Cleared && stage.Record.checkpoint+.5f>=GateX)
            {
                // GameObject의 활성 상태를 바꿔 표시와 컴포넌트 동작을 갱신한다.
                stage.CommitProgress(()=>stage.Record.Flag(recordKey),()=>{guard.gameObject.SetActive(false);Open(false);},recordKey);
                return;
            }
            // 'Cleared'이 성립할 때 이 분기의 처리를 실행한다.
            if(Cleared)
            {
                // GameObject의 활성 상태를 바꿔 표시와 컴포넌트 동작을 갱신한다.
                guard.gameObject.SetActive(false);
                Open(false);
            }
        }

        // 지정된 적의 처치를 저장에 요청한다. 보상 수집 여부는 별도 기록으로 확인한다.
        public void GuardDefeated(CampaignEnemy defeated)
        {
            // 'defeated!=guard || Cleared'일 때 뒤쪽 갱신을 건너뛰고 현재 호출을 끝낸다.
            if(defeated!=guard || Cleared)return;
            stage.CommitProgress(()=>stage.Record.Flag(recordKey),()=>Open(true),recordKey);
#if UNITY_EDITOR
            // 'CampaignInput.Replay'이 성립할 때 이 분기의 처리를 실행한다.
            if(CampaignInput.Replay)Debug.Log("FIELD ENCOUNTER "+recordKey+(Mandatory?" open":" bounty"));
#endif
        }

        // 통로를 열 때 장치, 장애물, 보상의 표시와 판정을 진행 기록에 맞춘다.
        private void Open(bool animate)
        {
            // 'passageOpen'일 때 뒤쪽 갱신을 건너뛰고 현재 호출을 끝낸다.
            if (passageOpen) return;
            passageOpen = true;

            // 'trap'이 성립할 때 이 분기의 처리를 실행한다.
            if (trap) trap.StopDischarge();
            // 'sluiceSteps'이 성립할 때 이 분기의 처리를 실행한다.
            if (sluiceSteps)
            {
                // 진행 단계 처리에 사용할 sluiceSteps.position의 상태를 갱신한다.
                sluiceSteps.position = raisedStepPosition + (animate ? Vector3.down : Vector3.zero);
                // GameObject의 활성 상태를 바꿔 표시와 컴포넌트 동작을 갱신한다.
                sluiceSteps.gameObject.SetActive(true);
            }
            marker.enabled=animate;
            // 'animate'이 성립할 때 이 분기의 처리를 실행한다.
            if(animate)
            {
                flightOrigin=guard.transform.position+guardLabelOffset;
                flightDestination=Mandatory ? new Vector2(GateX,guard.transform.position.y+1.3f) : rewardPosition;
                // 화면 표현 처리에 사용할 marker.color의 상태를 갱신한다.
                marker.color=new Color(1f,.94f,.63f);
            }
            // 'barrier'이 성립할 때 이 분기의 처리를 실행한다.
            if (barrier) barrier.enabled = false;
            // 'lattice && !animate'이 성립할 때 이 분기의 처리를 실행한다.
            if(lattice && !animate){lift=1;SwingBridge();}
            // 'animate'이 성립할 때 이 분기의 처리를 실행한다.
            if(animate)stage.Signal(FieldSound.Device);
            // '!rewardSprite || stage.Record.collected.Contains(rewardId)'일 때 뒤쪽 갱신을 건너뛰고 현재 호출을 끝낸다.
            if(!rewardSprite || stage.Record.collected.Contains(rewardId))return;
            var item=new GameObject("Guard reward").AddComponent<SpriteRenderer>();
            item.transform.SetParent(stage.transform,false);
            // 위치 또는 방향 처리에 사용할 item.transform.position의 상태를 갱신한다.
            item.transform.position=rewardPosition;
            // 화면 표현 처리에 사용할 item.sprite의 상태를 갱신한다.
            item.sprite=rewardSprite;
            item.sortingOrder=3;
            var pickup=item.gameObject.AddComponent<CampaignPickup>();
            pickup.stage=stage;
            pickup.kind=rewardKind;
            pickup.id=rewardId;
        }

        // 일반 Update 이후 처리하는 진입점이다.
        private void LateUpdate()
        {
            // 'passageOpen'이 성립할 때 이 분기의 처리를 실행한다.
            if(passageOpen)
            {
                // 'sluiceSteps'이 성립할 때 이 분기의 처리를 실행한다.
                if(sluiceSteps)
                    // 진행 단계 처리에 사용할 sluiceSteps.position의 상태를 갱신한다.
                    sluiceSteps.position=Vector3.MoveTowards(sluiceSteps.position,raisedStepPosition,Time.deltaTime*3);
                // 'marker.enabled'이 성립할 때 이 분기의 처리를 실행한다.
                if(marker.enabled)
                {
                    rewardFlight=Mathf.MoveTowards(rewardFlight,1,Time.deltaTime*1.8f);
                    // 위치 또는 방향 처리에 사용할 marker.transform.position의 상태를 갱신한다.
                    marker.transform.position=Vector3.Lerp(flightOrigin,flightDestination,rewardFlight)
                        +Vector3.up*(Mathf.Sin(Mathf.PI*rewardFlight)*1.25f);
                    marker.enabled=rewardFlight<1;
                }
                // 'lattice && lift<1'이 성립할 때 이 분기의 처리를 실행한다.
                if(lattice && lift<1)
                {
                    lift=Mathf.MoveTowards(lift,1,Time.deltaTime*1.35f);
                    SwingBridge();
                }
                return;
            }
            // 위치 또는 방향 처리에 사용할 marker.transform.position의 상태를 갱신한다.
            marker.transform.position=guard.transform.position+guardLabelOffset
                +Vector3.up*(Mathf.Sin(Time.time*4)*.06f);
            // 'Time.timeScale==0 || !stage.Body || stage.Record.ending'일 때 뒤쪽 갱신을 건너뛰고 현재 호출을 끝낸다.
            if(Time.timeScale==0 || !stage.Body || stage.Record.ending)return;
            float distance=Mathf.Abs(stage.Body.position.x-guard.transform.position.x);
            // 'Mandatory && Mathf.Abs(stage.Body.position.x-GateX)<2.5f && distance>=2f'이 성립할 때 이 분기의 처리를 실행한다.
            if(Mandatory && Mathf.Abs(stage.Body.position.x-GateX)<2.5f && distance>=2f)
                stage.ShowFieldHint(stage.chapter==0 ? $"문지기 위에서 {CampaignBindings.Label(CampaignAction.Jump)} 길게 눌러 찍기" : "경비병이 문을 지키고 있다.");
        }

        // 다리 전환의 화면 연출을 시간에 따라 갱신한다.
        private void SwingBridge()
        {
            float turn=Mathf.SmoothStep(0,1,lift)*90;
            var rotation=Quaternion.Euler(0,0,-turn);
            var hinge=latticeRest-Vector3.up*bridgeArm;
            // 위치 또는 방향 처리에 사용할 lattice.transform.position의 상태를 갱신한다.
            lattice.transform.position=hinge+rotation*(Vector3.up*bridgeArm);
            lattice.transform.rotation=rotation;
            // 'lift>=1'이 성립할 때 이 분기의 처리를 실행한다.
            if(lift>=1)lattice.sortingOrder=-1;
        }
    }
}
