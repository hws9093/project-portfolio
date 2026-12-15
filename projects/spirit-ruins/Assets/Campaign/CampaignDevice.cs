// 면접 공부 · 씨앗, 불, 물, 바람 등 진행 장치가 어떤 조건으로 켜지고 복원되는지 살펴본다.
// UnityEngine의 타입을 전체 이름 없이 사용한다.
using UnityEngine;

// 프로젝트 타입을 같은 이름의 다른 라이브러리 코드와 구분한다.
namespace SpiritRuins.Campaign
{
    // GameObject에 붙이며 Unity가 정해진 시점에 이 클래스의 메서드를 호출한다.
    public sealed class CampaignDevice : MonoBehaviour
    {
        // 정령이나 속성 관련 상태를 필드에 두어 다음 호출과 프레임에서도 읽는다.
        public int element;
        public CampaignStage stage;
        public SpriteRenderer sign;
        public GameObject surface;
        public GameObject[] extraSurfaces;
        // 통로와 장치 관련 상태를 필드에 두어 다음 호출과 프레임에서도 읽는다.
        public CampaignGate routeGate;
        public string id;
        // 외부에서는 읽을 수 있고 쓰기는 내부에서만 하도록 상태 변경 위치를 제한한다.
        public bool Active {get;private set;}
        // 외부에서는 읽을 수 있고 쓰기는 내부에서만 하도록 상태 변경 위치를 제한한다.
        internal bool LaunchedRider {get;private set;}
        // 외부에서는 읽을 수 있고 쓰기는 내부에서만 하도록 상태 변경 위치를 제한한다.
        public float LastActivated {get;private set;}=float.NegativeInfinity;
        private Vector3 rest;
        // 타이밍 관련 상태를 필드에 두어 다음 호출과 프레임에서도 읽는다.
        private float activatedAt, until;
        private bool burning;
        private Collider2D mainCollider;
        private Collider2D[] platforms;
        private float[] releaseAfter;
        // 식별과 필터 관련 상태를 필드에 두어 다음 호출과 프레임에서도 읽는다.
        private int solidMask;

        // 처음 실행할 때 이 객체에 필요한 상태와 참조를 준비한다.
        private void Start()
        {
            rest=surface.transform.position;
            mainCollider=surface.GetComponent<Collider2D>();
            // 식별과 필터 처리에 사용할 solidMask의 상태를 갱신한다.
            solidMask=LayerMask.GetMask("Platform");
            // 'element==6'이 성립할 때 이 분기의 처리를 실행한다.
            if(element==6)
            {
                int count=1+(extraSurfaces==null?0:extraSurfaces.Length);
                platforms=new Collider2D[count];
                releaseAfter=new float[count];
                platforms[0]=mainCollider;
                // 개수나 순서, 인덱스가 필요한 처리이므로 지정한 범위에서 반복한다.
                for(int i=1;i<count;i++)platforms[i]=extraSurfaces[i-1].GetComponent<Collider2D>();
            }
            ResetDevice();
        }

        // 저장 기록을 기준으로 재시도 뒤 장치 상태를 맞춘다.
        public void ResetDevice()
        {
            StopAllCoroutines();
            Active=element==3 && stage.Record.flags.Contains(id);
            burning=false;
            LaunchedRider=false;
            // 타이밍 처리에 사용할 until의 상태를 갱신한다.
            until=0;
            LastActivated=float.NegativeInfinity;
            // 'element==1'이 성립할 때 이 분기의 처리를 실행한다.
            if(element==1)surface.transform.position=rest;
            // 'element==2 || element==3'이 성립할 때 이 분기의 처리를 실행한다.
            if(element==2 || element==3)surface.SetActive(!Active);
            // 'platforms!=null'이 성립할 때 이 분기의 처리를 실행한다.
            if(platforms!=null)
                // 현재 후보와 결과를 구분해서 처리하기 위해 컬렉션을 하나씩 순회한다.
                foreach(var platform in platforms)platform.gameObject.SetActive(false);
            RefreshSign();
        }

        // 장치가 상호작용 가능한 범위에 들어왔는지 확인한다.
        public bool InRange(int facing)
        {
            // '!mainCollider || stage.Motor.Phasing || (routeGate && !routeGate.AllowsSecondDevice)'에 해당하면 기능이 성립할 조건이 아니므로 곧바로 실패로 끝낸다.
            if(!mainCollider || stage.Motor.Phasing || (routeGate && !routeGate.AllowsSecondDevice))return false;
            Vector2 source=stage.Body.position+Vector2.up*.45f;
            // A tall vine can be hit from an adjoining upper ledge. Its visible
            // stem receives the fire, including above the sign at its base.
            // 'element==3 && (Active || burning)'에 해당하면 기능이 성립할 조건이 아니므로 곧바로 실패로 끝낸다.
            if(element==3 && (Active || burning))return false;
            // 현재 위치와 판정 모양을 바탕으로 공간을 검사한 결과를 보관한다.
            Vector2 target=element==3?mainCollider.ClosestPoint(source):(Vector2)transform.position;
            Vector2 offset=target-source;
            // 'element==6'이 성립할 때 이 분기의 처리를 실행한다.
            if(element==6)return offset.sqrMagnitude<=2.5f*2.5f;
            // 'element==1'이 성립할 때 이 분기의 처리를 실행한다.
            if(element==1)
            {
                // 'StandingOnSeed()'을 충족하면 다른 후보를 검사할 필요 없이 성공을 알린다.
                if(StandingOnSeed())return true;
                // 'Active || offset.x*facing<-.15f || Mathf.Abs(offset.x)>1.5f || Mathf.Abs(offset.y)>.9f'에 해당하면 기능이 성립할 조건이 아니므로 곧바로 실패로 끝낸다.
                if(Active || offset.x*facing<-.15f || Mathf.Abs(offset.x)>1.5f || Mathf.Abs(offset.y)>.9f)return false;
                // 현재 위치와 판정 모양을 바탕으로 공간을 검사한 결과를 보관한다.
                var cover=Physics2D.Linecast(source,target,solidMask).collider;
                return !cover || cover==mainCollider;
            }
            // 'offset.x*facing<-.03f'에 해당하면 기능이 성립할 조건이 아니므로 곧바로 실패로 끝낸다.
            if(offset.x*facing<-.03f)return false;
            // 'element==5'이 성립할 때 이 분기의 처리를 실행한다.
            if(element==5)
            {
                // 현재 위치와 판정 모양을 바탕으로 공간을 검사한 결과를 보관한다.
                float distance=Mathf.Abs(mainCollider.ClosestPoint(source).x-source.x);
                return distance<=.9f && Mathf.Abs(offset.y)<1 && stage.Motor.IsGrounded;
            }
            // 'Mathf.Abs(offset.x)>(element==2?4:2) || Mathf.Abs(offset.y)>(element==2?.55f:.8f)'에 해당하면 기능이 성립할 조건이 아니므로 곧바로 실패로 끝낸다.
            if(Mathf.Abs(offset.x)>(element==2?4:2) || Mathf.Abs(offset.y)>(element==2?.55f:.8f))return false;
            // 현재 위치와 판정 모양을 바탕으로 공간을 검사한 결과를 보관한다.
            var hit=Physics2D.Linecast(source,target,solidMask);
            return !hit.collider || hit.collider==mainCollider;
        }

        // 씨앗 옆에서 타격한 경우와 위에 선 경우를 구분하기 위한 공간 검사다.
        private bool StandingOnSeed()
        {
            Bounds b=mainCollider.bounds;
            // 지면과 발 위치 계산에 쓸 중간값이나 참조를 현재 호출에 보관한다.
            Vector2 foot=stage.Body.position;
            return stage.Body.velocity.y<=.2f && Mathf.Abs(foot.y-b.max.y)<.16f &&
                   foot.x>=b.min.x-.08f && foot.x<=b.max.x+.08f;
        }

        // 기본 공격이 씨앗에 닿았는지 확인하고, 위에 섰는지에 따라 반동을 적용한다.
        internal bool StrikeSeed(int facing)
        {
            // 'element!=1 || !InRange(facing)'에 해당하면 기능이 성립할 조건이 아니므로 곧바로 실패로 끝낸다.
            if(element!=1 || !InRange(facing))return false;
            bool standing=StandingOnSeed();
            // '!Active && !Activate()'에 해당하면 기능이 성립할 조건이 아니므로 곧바로 실패로 끝낸다.
            if(!Active && !Activate())return false;
            // 'standing'이 성립할 때 이 분기의 처리를 실행한다.
            if(standing)
            {
                LaunchedRider=true;
                stage.Motor.Rebound(true);
                stage.Signal(FieldSound.Rebound);
            }
            return true;
        }

        // 장치 속성에 맞는 반응을 고른다.
        public bool Cast(int facing)
        {
            // 'element==1 || element==2 || !InRange(facing)'에 해당하면 기능이 성립할 조건이 아니므로 곧바로 실패로 끝낸다.
            if(element==1 || element==2 || !InRange(facing))return false;
            // 'element==3'이 성립할 때 이 분기의 처리를 실행한다.
            if(element==3)return Ignite();
            // 'element!=5'이 성립할 때 이 분기의 처리를 실행한다.
            if(element!=5)return Activate();
            Vector2 entry=stage.Body.position;
            Vector2 exit=new Vector2(transform.position.x+facing*1.5f,transform.position.y-.45f);
            // '!stage.Motor.BeginPhase(mainCollider,exit)'에 해당하면 기능이 성립할 조건이 아니므로 곧바로 실패로 끝낸다.
            if(!stage.Motor.BeginPhase(mainCollider,exit))return false;
            // 'Activate(()=>stage.Motor.UndoPassage(entry),()=>stage.Motor.BeginPhase(mainCollider,exit))'을 충족하면 다른 후보를 검사할 필요 없이 성공을 알린다.
            if(Activate(()=>stage.Motor.UndoPassage(entry),()=>stage.Motor.BeginPhase(mainCollider,exit)))return true;
            stage.Motor.UndoPassage(entry);
            return false;
        }

        public void Cool()
        {
            // 'element==2 && (!routeGate || routeGate.AllowsSecondDevice)'이 성립할 때 이 분기의 처리를 실행한다.
            if(element==2 && (!routeGate || routeGate.AllowsSecondDevice))Activate();
        }

        internal bool Ignite()
        {
            // 'element!=3 || Active || burning || (routeGate && !routeGate.AllowsSecondDevice)'에 해당하면 기능이 성립할 조건이 아니므로 곧바로 실패로 끝낸다.
            if(element!=3 || Active || burning || (routeGate && !routeGate.AllowsSecondDevice))return false;
            burning=true;
            activatedAt=Time.time;
            RefreshSign();
            return true;
        }

        // 장치 변화와 그 결과가 다시 씬에 들어왔을 때도 재현되도록 진행 처리를 요청한다.
        private bool Activate(System.Action undoPassage=null, System.Action redoPassage=null)
        {
            void Apply(bool sound)
            {
                // 'sound && !Active'이 성립할 때 이 분기의 처리를 실행한다.
                if(sound && !Active)stage.Signal(FieldSound.Device);
                Active=true;
                activatedAt=Time.time;
                LastActivated=activatedAt;
                // 타이밍 처리에 사용할 until의 상태를 갱신한다.
                until=activatedAt+(element==2?3f:4f);
                // 'element==2 || element==3'이 성립할 때 이 분기의 처리를 실행한다.
                if(element==2 || element==3)surface.SetActive(false);
                // 'platforms!=null'이 성립할 때 이 분기의 처리를 실행한다.
                if(platforms!=null)
                    // 개수나 순서, 인덱스가 필요한 처리이므로 지정한 범위에서 반복한다.
                    for(int i=0;i<platforms.Length;i++)
                    {
                        // GameObject의 활성 상태를 바꿔 표시와 컴포넌트 동작을 갱신한다.
                        platforms[i].gameObject.SetActive(true);
                        releaseAfter[i]=until;
                    }
                RefreshSign();
            }
            // 'stage.Record.flags.Contains(id+".used") && (element!=3 || stage.Record.flags.Contains(id))'이 성립할 때 이 분기의 처리를 실행한다.
            if(stage.Record.flags.Contains(id+".used") && (element!=3 || stage.Record.flags.Contains(id)))
            {
                Apply(true);
                return true;
            }
            bool previewVisible=true;
            bool accepted=stage.CommitProgress(()=>{
                stage.Record.Flag(id+".used");
                // 'element==3'이 성립할 때 이 분기의 처리를 실행한다.
                if(element==3)stage.Record.Flag(id);
            },()=>{
                // Closing the writer must neither restart a three-second vent timer nor
                // play its impact twice. Only a reverted attempt needs reapplying.
                // 'previewVisible || !this'일 때 뒤쪽 갱신을 건너뛰고 현재 호출을 끝낸다.
                if(previewVisible || !this)return;
                // 연결해 둔 메서드를 호출해 결과를 다음 로직에 전달한다.
                redoPassage?.Invoke();
                Apply(false);
            },"device:"+id,()=>{
                // '!previewVisible || !this'일 때 뒤쪽 갱신을 건너뛰고 현재 호출을 끝낸다.
                if(!previewVisible || !this)return;
                previewVisible=false;
                ResetDevice();
                // 연결해 둔 메서드를 호출해 결과를 다음 로직에 전달한다.
                undoPassage?.Invoke();
            });
            // 'accepted'이 성립할 때 이 분기의 처리를 실행한다.
            if(accepted)Apply(true);
            return accepted;
        }

        private static readonly Color Dim=Color.Lerp(Color.white,Color.gray,.55f);
        private void RefreshSign()
        {
            // 'sign'이 성립할 때 이 분기의 처리를 실행한다.
            if(sign)sign.color=burning?new Color(1,.48f,.16f):Active?Color.white:Dim;
        }

        // 매 렌더 프레임에 처리하는 진입점이다.
        private void Update()
        {
            // 'burning && Time.time>=activatedAt+.25f'일 때 뒤쪽 갱신을 건너뛰고 현재 호출을 끝낸다.
            if(burning && Time.time>=activatedAt+.25f){burning=false;Activate();return;}
            // '!Active'일 때 뒤쪽 갱신을 건너뛰고 현재 호출을 끝낸다.
            if(!Active)return;
            // 'element==1'이 성립할 때 이 분기의 처리를 실행한다.
            if(element==1)
            {
                float rise=Mathf.SmoothStep(0,2,(Time.time-activatedAt)/.25f);
                // 위치 또는 방향 처리에 사용할 surface.transform.position의 상태를 갱신한다.
                surface.transform.position=rest+Vector3.up*rise;
            }
            // 'element==2'이 성립할 때 이 분기의 처리를 실행한다.
            if(element==2)
            {
                // 'Time.time>=until'이 성립할 때 이 분기의 처리를 실행한다.
                if(Time.time>=until){Active=false;surface.SetActive(true);RefreshSign();}
                else if(Time.time>=until-.4f)sign.color=Color.Lerp(Dim,Color.white,Mathf.PingPong(Time.time*10,1));
            }
            // 'element!=6 || Time.time<until || !stage.Body'일 때 뒤쪽 갱신을 건너뛰고 현재 호출을 끝낸다.
            if(element!=6 || Time.time<until || !stage.Body)return;
            bool occupied=false;
            // 지면과 발 위치 계산에 쓸 중간값이나 참조를 현재 호출에 보관한다.
            Vector2 foot=stage.Body.position;
            // 개수나 순서, 인덱스가 필요한 처리이므로 지정한 범위에서 반복한다.
            for(int i=0;i<platforms.Length;i++)
            {
                var platform=platforms[i];
                // '!platform.gameObject.activeSelf'에 해당하는 후보를 제외하고 다음 후보로 간다.
                if(!platform.gameObject.activeSelf)continue;
                // 판정 크기 계산에 쓸 중간값이나 참조를 현재 호출에 보관한다.
                Bounds bounds=platform.bounds;
                // 'stage.Motor.IsGrounded && foot.x>=bounds.min.x-.22f && foot.x<=bounds.max.x+.22f && Mathf.Abs(foot.y-bounds.max....'이 성립할 때 이 분기의 처리를 실행한다.
                if(stage.Motor.IsGrounded && foot.x>=bounds.min.x-.22f && foot.x<=bounds.max.x+.22f &&
                   Mathf.Abs(foot.y-bounds.max.y)<.14f)releaseAfter[i]=Time.time+.15f;
                // 'Time.time>=releaseAfter[i]'이 성립할 때 이 분기의 처리를 실행한다.
                if(Time.time>=releaseAfter[i])platform.gameObject.SetActive(false);
                else occupied=true;
            }
            Active=occupied;
            RefreshSign();
        }
    }
}
