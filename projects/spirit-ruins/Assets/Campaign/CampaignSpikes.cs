// 면접 공부 · 가시 접촉 검사를 담당한다. 캐릭터 이동용 캡슐과 화면에 보이는 발끝의 기하가 다를 수 있다.
// UnityEngine의 타입을 전체 이름 없이 사용한다.
using UnityEngine;

// 프로젝트 타입을 같은 이름의 다른 라이브러리 코드와 구분한다.
namespace SpiritRuins.Campaign
{
    // GameObject에 붙이며 Unity가 정해진 시점에 이 클래스의 메서드를 호출한다.
    public sealed class CampaignSpikes : MonoBehaviour
    {
        // 플레이어 물리 몸체, 바라보는 방향, 피해 처리를 씬의 CampaignStage에서 가져온다.
        public CampaignStage stage;

        // 실제 가시 모양에 점이 들어오는지 확인할 콜라이더를 캐시한다.
        private Collider2D tooth;
        // 가시 콜라이더는 초기화 시 한 번 찾아서 이후 물리 틱에서 재사용한다.
        private void Awake() => tooth=GetComponent<Collider2D>();

        // 플레이어 캡슐이 가시 트리거에 새로 들어왔을 때 공통 접촉 검사로 보낸다.
        private void OnTriggerEnter2D(Collider2D visitor) => OnBodyContact(visitor);
        // 계속 겹친 상태도 공통 접촉 검사로 보낸다. 실제 피격 가능 여부는 CampaignStage에서 판단한다.
        private void OnTriggerStay2D(Collider2D visitor) => OnBodyContact(visitor);

        // 접촉한 대상이 플레이어인지 먼저 확인한 뒤 가시 판정으로 연결한다.
        private void OnBodyContact(Collider2D visitor)
        {
            // | !stage.Body || visitor.attachedRigidbody!=stage.Body)|플레이어 물리 몸체가 아닌 방문자가 들어와도 피해가 전달되지 않게 한다.
            if(!stage || !stage.Body || visitor.attachedRigidbody!=stage.Body)return;
            Hit();
        }

        // 트리거 알림만으로 부족한 발끝 접촉을 물리 틱에도 확인하는 경로다.
        private void FixedUpdate()
        {
            // | !stage.Body || visitor.attachedRigidbody!=stage.Body)|플레이어 물리 몸체가 아닌 방문자가 들어와도 피해가 전달되지 않게 한다.
            if(!stage || !stage.Body || !stage.Body.simulated || !tooth || !tooth.enabled)return;
            // The movement capsule rounds off at the toes. The sprite's bottom two rows
            // extend from x=-5/16 to +4/16, and sit 0.05 units below the movement origin.
            // 이동 코드가 쓰는 몸체 원점을 기준으로 화면상 발의 영역을 재구성한다.
            Vector2 foot=stage.Body.position;
            // 먼저 가시의 축 정렬 외접 범위를 사용해 멀리 있는 발을 빠르게 제외한다.
            var bounds=tooth.bounds;
            // 스프라이트의 좌우 발폭이 비대칭이라 바라보는 방향에 따라 왼쪽 끝을 다르게 잡는다.
            float left=foot.x+(stage.FacingDirection>0?-5f:-4f)/16f;
            // 가로 9픽셀에 해당하는 유닛 길이를 더해 발의 오른쪽 끝을 구한다.
            float right=left+9f/16f;
            // 그림의 발바닥이 물리 원점보다 약간 낮으므로 실제 그림의 높이를 반영한다.
            float bottom=foot.y-.05f;
            // 가시 외접 범위와 발바닥 사각형이 두 축 중 하나라도 떨어져 있으면 실제 모양 검사를 생략한다.
            if(right<bounds.min.x || left>bounds.max.x || bottom>bounds.max.y ||
               bottom+2f/16f<bounds.min.y)return;
            // Every horizontal row is full from the centre out. The point nearest
            // the tip therefore tests the whole sole against the actual opaque steps.
            // 가시 중앙을 발 범위 안에 제한하고 세로 겹침이 시작되는 높이를 구해 가장 먼저 검사할 발바닥 점을 잡는다.
            var sole=new Vector2(Mathf.Clamp(bounds.center.x,left,right),Mathf.Max(bottom,bounds.min.y));
            // 외접 사각형이 겹쳐도 삼각형 가시 안에 검사점이 실제로 들어왔을 때만 피해를 요청한다.
            if(tooth.OverlapPoint(sole))Hit();
        }

        // 트리거와 발바닥 검사에서 공통으로 호출하는 피해 요청이다. 피해 처리에 가시의 가로 좌표를 전달한다.
        private void Hit()
        {
#if UNITY_EDITOR || CAMPAIGN_PLAYER_QA
            // 'CampaignInput.Replay'이 성립할 때 이 분기의 처리를 실행한다.
            if(CampaignInput.Replay)CampaignTrial.ObserveSpikeContact(this);
#endif
            // 피해가 어디서 왔는지 가시의 x좌표를 전달해 피격 시 넉백 방향을 고를 수 있게 한다.
            stage.Hurt(transform.position.x);
        }
    }
}
