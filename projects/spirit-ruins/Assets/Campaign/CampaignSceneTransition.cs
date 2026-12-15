// 면접 공부 · 씬 로드를 중복 요청으로부터 보호하고, 전환 연출과 실패 후 재시도를 연결한다.
// System의 타입을 전체 이름 없이 사용한다.
using System;
// System.Collections의 타입을 전체 이름 없이 사용한다.
using System.Collections;
// UnityEngine의 타입을 전체 이름 없이 사용한다.
using UnityEngine;
// UnityEngine.SceneManagement의 타입을 전체 이름 없이 사용한다.
using UnityEngine.SceneManagement;
// UnityEngine.UI의 타입을 전체 이름 없이 사용한다.
using UnityEngine.UI;

// 프로젝트 타입을 같은 이름의 다른 라이브러리 코드와 구분한다.
namespace SpiritRuins.Campaign
{
    // GameObject에 붙이며 Unity가 정해진 시점에 이 클래스의 메서드를 호출한다.
    public sealed class CampaignSceneTransition : MonoBehaviour
    {
        // 외부에서는 읽을 수 있고 쓰기는 내부에서만 하도록 상태 변경 위치를 제한한다.
        public static bool Busy {get;private set;}
        private static float coverOpacity;
        // 호출자가 값을 읽는 시점에 오른쪽 식을 계산해 전달한다.
        public static float MusicGain => Busy ? 1f - coverOpacity : 1f;
        // 외부에서는 읽을 수 있고 쓰기는 내부에서만 하도록 상태 변경 위치를 제한한다.
        public static Action Retry {get;private set;}
        // 이미 전환 중인지와 씬을 불러올 수 있는지를 먼저 확인하고 전환을 시작한다.
        public static void Load(string scene,Action<string> failed,Action retry)
        {
            // 'Busy'일 때 뒤쪽 갱신을 건너뛰고 현재 호출을 끝낸다.
            if(Busy)return;
            // '!Application.CanStreamedLevelBeLoaded(scene)'이 성립할 때 이 분기의 처리를 실행한다.
            if(!Application.CanStreamedLevelBeLoaded(scene))
            {Retry=retry;failed("구역을 불러올 수 없습니다. 다시 시도하세요.");return;}
            // 실패와 재시도 처리에 사용할 Retry의 상태를 갱신한다.
            Retry=null;
            coverOpacity=0;
            Busy=true;
            var overlay=new GameObject("Campaign scene fade",typeof(Canvas),typeof(GraphicRaycaster));
            var canvas=overlay.GetComponent<Canvas>();canvas.renderMode=RenderMode.ScreenSpaceOverlay;canvas.sortingOrder=32000;
            DontDestroyOnLoad(overlay);
            var cover=new GameObject("Cover",typeof(RectTransform),typeof(Image)).GetComponent<Image>();
            cover.rectTransform.SetParent(overlay.transform,false);
            cover.rectTransform.anchorMin=Vector2.zero;cover.rectTransform.anchorMax=Vector2.one;
            cover.rectTransform.offsetMin=cover.rectTransform.offsetMax=Vector2.zero;
            // 화면 표현 처리에 사용할 cover.color의 상태를 갱신한다.
            cover.color=new Color(.045f,.085f,.09f,0);
            var transition=overlay.AddComponent<CampaignSceneTransition>();
            // 여러 프레임에 걸쳐 순서대로 할 처리를 시작한다.
            transition.StartCoroutine(transition.Cross(scene,cover,failed,retry));
        }
        // 지정한 씬으로 넘어가는 동안 화면과 진행 순서를 코루틴으로 제어한다.
        private IEnumerator Cross(string scene,Image cover,Action<string> failed,Action retry)
        {
            float was=Time.timeScale;Time.timeScale=0;
            // 이 대기 단계가 끝나야 코루틴의 다음 처리를 진행한다.
            yield return Fade(cover,0,1);
            AsyncOperation load=null;
            // 실패할 수 있는 작업과 오류·정리 처리를 연결한다.
            try{load=SceneManager.LoadSceneAsync(scene);}
            // 지정한 종류의 예외를 받아 실패 처리로 이어간다.
            catch(Exception error){Debug.LogWarning(error.Message);}
            // 'load==null'이 성립할 때 이 분기의 처리를 실행한다.
            if(load==null)
            {
                Busy=false;Time.timeScale=was;Retry=retry;
                // 역할이 끝난 객체를 이후 갱신과 판정에서 정리한다.
                failed("구역을 불러오지 못했습니다. 다시 시도하세요.");Destroy(gameObject);yield break;
            }
            // Destination Awake may choose to pause for an introduction or saved menu.
            // 타이밍 처리에 사용할 Time.timeScale의 상태를 갱신한다.
            Time.timeScale=1;
            // 이 대기 단계가 끝나야 코루틴의 다음 처리를 진행한다.
            yield return load;
            // 화면 표현 계산에 쓸 중간값이나 참조를 현재 호출에 보관한다.
            float destinationScale=Time.timeScale;
            // 타이밍 처리에 사용할 Time.timeScale의 상태를 갱신한다.
            Time.timeScale=0;
            // 이 대기 단계가 끝나야 코루틴의 다음 처리를 진행한다.
            yield return Fade(cover,1,0);
            // 타이밍 처리에 사용할 Time.timeScale의 상태를 갱신한다.
            Time.timeScale=destinationScale;
            Busy=false;
            // 역할이 끝난 객체를 이후 갱신과 판정에서 정리한다.
            Destroy(gameObject);
        }
        // 시간 진행에 맞춰 화면 덮개의 투명도를 바꾼다.
        private static IEnumerator Fade(Image cover,float from,float to)
        {
            // 타이밍 계산에 쓸 중간값이나 참조를 현재 호출에 보관한다.
            float elapsed=0;
            // 화면 표현 계산에 쓸 중간값이나 참조를 현재 호출에 보관한다.
            Color color=cover.color;
            // 조건이 유지되는 동안 반복하고 조건이 끝나면 다음 단계로 넘어간다.
            while(elapsed<.2f)
            {
                // 타이밍 처리에 사용할 elapsed의 상태를 갱신한다.
                elapsed+=Time.unscaledDeltaTime;
                // 화면 표현 처리에 사용할 color.a의 상태를 갱신한다.
                color.a=Mathf.Lerp(from,to,elapsed/.2f);cover.color=color;
                coverOpacity=color.a;
                // 현재 진행 상태를 유지하고 다음 프레임에 이 지점 이후를 실행한다.
                yield return null;
            }
        }
        // 전환 플래그와 화면 덮개 관련 상태를 정리한다.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetTransition(){Busy=false;Retry=null;}
    }
}
