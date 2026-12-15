// 면접 공부 · 사망·체크포인트 연출과 씬 전환, 메뉴 입력을 처리한다.
// System의 타입을 전체 이름 없이 사용한다.
using System;
// System.Collections의 타입을 전체 이름 없이 사용한다.
using System.Collections;
// UnityEngine의 타입을 전체 이름 없이 사용한다.
using UnityEngine;
// UnityEngine.EventSystems의 타입을 전체 이름 없이 사용한다.
using UnityEngine.EventSystems;
// UnityEngine.UI의 타입을 전체 이름 없이 사용한다.
using UnityEngine.UI;
// SpiritRuins.Title의 타입을 전체 이름 없이 사용한다.
using SpiritRuins.Title;

// 프로젝트 타입을 같은 이름의 다른 라이브러리 코드와 구분한다.
namespace SpiritRuins.Campaign
{
    // partial로 나뉜 파일들이 컴파일 시 하나의 클래스로 합쳐진다.
    public partial class CampaignStage
    {
        // 화면 조작 관련 상태를 필드에 두어 다음 호출과 프레임에서도 읽는다.
        private string storyPanel, storyMessage;
        // 타이밍 관련 상태를 필드에 두어 다음 호출과 프레임에서도 읽는다.
        private float cameraImpactUntil;
        private Image deathCover;
        // 중복 사망 방지 조건을 확인한 뒤 그 프레임의 진행 요청을 정리하고 복귀 연출을 시작한다.
        private void Die()
        {
            // 'panel!="" || Record.ending || JustRespawned'일 때 뒤쪽 갱신을 건너뛰고 현재 호출을 끝낸다.
            if(panel!="" || Record.ending || JustRespawned)return;
            DiscardDyingFrame();
            // 여러 프레임에 걸쳐 순서대로 할 처리를 시작한다.
            StartCoroutine(DeathAndRespawn());
        }

        // 게임이 일시 정지되어도 흘러가는 시간을 사용해 화면을 연출하고, 보류된 저장이 끝난 뒤 체크포인트로 돌린다.
        private IEnumerator DeathAndRespawn()
        {
            // 화면 조작 처리에 사용할 panel의 상태를 갱신한다.
            panel="death";Time.timeScale=0;
            // '!deathCover'이 성립할 때 이 분기의 처리를 실행한다.
            if(!deathCover)
            {
                deathCover=Surface(status.canvas.transform,"Checkpoint transition",Color.clear);
                Place(deathCover.rectTransform,0,0,1,1);
                // 대상 처리에 사용할 deathCover.raycastTarget의 상태를 갱신한다.
                deathCover.raycastTarget=true;
            }
            // GameObject의 활성 상태를 바꿔 표시와 컴포넌트 동작을 갱신한다.
            deathCover.gameObject.SetActive(true);
            var actor=visual.GetComponent<SpriteRenderer>();
            var burst=stompEffect?Instantiate(stompEffect,hero.transform):null;
            // 'burst'이 성립할 때 이 분기의 처리를 실행한다.
            if(burst)
            {
                // 위치 또는 방향 처리에 사용할 burst.transform.localPosition의 상태를 갱신한다.
                burst.transform.localPosition=Vector3.up*.45f;
                burst.GetComponent<SpriteRenderer>().sortingOrder=5;
                var animator=burst.GetComponent<Animator>();
                // 'animator'이 성립할 때 이 분기의 처리를 실행한다.
                if(animator){animator.updateMode=AnimatorUpdateMode.UnscaledTime;animator.Play("Base Layer.Burst",0,0);}
            }
            Color shade=new Color(.045f,.085f,.09f,0);
            // 개수나 순서, 인덱스가 필요한 처리이므로 지정한 범위에서 반복한다.
            for(float t=0;t<.4f;t+=Time.unscaledDeltaTime)
            {
                // 'actor'이 성립할 때 이 분기의 처리를 실행한다.
                if(actor)actor.color=Color.Lerp(Color.white,new Color(.9f,.42f,.35f,.1f),Mathf.Clamp01(t/.2f));
                // 'visual'이 성립할 때 이 분기의 처리를 실행한다.
                if(visual)visual.transform.localRotation=Quaternion.Euler(0,0,Mathf.Min(t/.2f,1)*15*facing);
                shade.a=Mathf.Clamp01((t-.2f)/.2f);deathCover.color=shade;yield return null;
            }
            // 'burst'이 성립할 때 이 분기의 처리를 실행한다.
            if(burst)Destroy(burst);
            // A checkpoint from an earlier live tick may still be reaching disk.
            // 조건이 유지되는 동안 한 프레임씩 양보한 뒤 다음 틱에 다시 확인한다.
            while(SavePending)yield return null;
            RestartCheckpoint();
            // 개수나 순서, 인덱스가 필요한 처리이므로 지정한 범위에서 반복한다.
            for(float t=0;t<.2f;t+=Time.unscaledDeltaTime)
            {
                shade.a=1-Mathf.Clamp01(t/.2f);deathCover.color=shade;yield return null;
            }
            // GameObject의 활성 상태를 바꿔 표시와 컴포넌트 동작을 갱신한다.
            deathCover.gameObject.SetActive(false);
            // 'ExitElement!=0 && Record.flags.Contains(PendingGift)'이 성립할 때 이 분기의 처리를 실행한다.
            if(ExitElement!=0 && Record.flags.Contains(PendingGift))BeginConversation("gift");
            else if(Record.flags.Contains(PendingRescue))BeginConversation("rescue");
            else Close();
        }
        // 남은 저장 작업이 있으면 이동할 씬 이름만 기록하고, 끝난 뒤 전환을 시작한다.
        private void LoadCampaignScene(string scene)
        {
            // 'SavePending'일 때 뒤쪽 갱신을 건너뛰고 현재 호출을 끝낸다.
            if(SavePending){sceneAfterSave=scene;return;}
            CampaignSceneTransition.Load(scene,reason=>Show("loadError",reason),()=>LoadCampaignScene(scene));
        }

        // 플레이 중 창 포커스를 잃었을 때 일시 정지를 처리한다.
        private void OnApplicationFocus(bool focused)
        {
            // '!focused && Record!=null && panel=="" && !CampaignSceneTransition.Busy && !Application.isBatchMode'이 성립할 때 이 분기의 처리를 실행한다.
            if(!focused && Record!=null && panel=="" && !CampaignSceneTransition.Busy && !Application.isBatchMode)
                Show("pause","창을 벗어나 일시정지했습니다.");
        }

        private void ChangeSetting(KeyCode key)
        {
            bool cycle = key == KeyCode.Alpha1 || key == KeyCode.Alpha2;
            // 'cycle || key == KeyCode.R'이 성립할 때 이 분기의 처리를 실행한다.
            if (cycle || key == KeyCode.R) FocusCommand(key);
            else if (key != KeyCode.LeftArrow && key != KeyCode.RightArrow) return;
            // 화면 조작 계산에 쓸 중간값이나 참조를 현재 호출에 보관한다.
            var selected = EventSystem.current?.currentSelectedGameObject;
            var slider = selected ? selected.GetComponent<Slider>() : null;
            // 'slider'이 성립할 때 이 분기의 처리를 실행한다.
            if (slider)
            {
                // 진행 단계 계산에 쓸 중간값이나 참조를 현재 호출에 보관한다.
                float step = key == KeyCode.LeftArrow ? -.1f : .1f;
                slider.value = cycle && slider.value >= .999f ? 0 : slider.value + step;
                // 'slider == preferences.Effects'이 성립할 때 이 분기의 처리를 실행한다.
                if (slider == preferences.Effects) Cue(impactSound);
            }
            else if (selected == preferences.Shake.gameObject) preferences.Shake.onClick.Invoke();
            PlayerPrefs.Save();
        }

        private void FocusCommand(KeyCode key)
        {
            // '!EventSystem.current'일 때 뒤쪽 갱신을 건너뛰고 현재 호출을 끝낸다.
            if(!EventSystem.current)return;
            // 'panel == "pause"'이 성립할 때 이 분기의 처리를 실행한다.
            if (panel == "pause")
            {
                int index = Array.IndexOf(PauseKeys, key);
                // 'index >= 0'이 성립할 때 이 분기의 처리를 실행한다.
                if (index >= 0) pauseButtons[index].Select();
                return;
            }
            // 'panel == "settings"'이 성립할 때 이 분기의 처리를 실행한다.
            if (panel == "settings")
            {
                // 'key == KeyCode.Alpha1'이 성립할 때 이 분기의 처리를 실행한다.
                if (key == KeyCode.Alpha1) preferences.Music.Select();
                else if (key == KeyCode.Alpha2) preferences.Effects.Select();
                else if (key == KeyCode.R) preferences.Shake.Select();
                else if (key == KeyCode.Escape) preferences.Back.Select();
                return;
            }
            // 개수나 순서, 인덱스가 필요한 처리이므로 지정한 범위에서 반복한다.
            for(int i=0;i<commands.Length;i++)
                // 'commands[i].gameObject.activeInHierarchy && commandKeys[i]==key'이 성립할 때 이 분기의 처리를 실행한다.
                if(commands[i].gameObject.activeInHierarchy && commandKeys[i]==key)
                {EventSystem.current.SetSelectedGameObject(commands[i].gameObject);return;}
        }

        private bool HandleDialogNavigation()
        {
            // '!EventSystem.current'에 해당하면 기능이 성립할 조건이 아니므로 곧바로 실패로 끝낸다.
            if(!EventSystem.current)return false;
            // 화면 조작 계산에 쓸 중간값이나 참조를 현재 호출에 보관한다.
            var selected=EventSystem.current.currentSelectedGameObject;
            // 화면 조작 계산에 쓸 중간값이나 참조를 현재 호출에 보관한다.
            var selectedButton=selected?selected.GetComponent<Button>():null;
            bool left=CampaignInput.Down(KeyCode.LeftArrow),right=CampaignInput.Down(KeyCode.RightArrow);
            // 위치 또는 방향 계산에 쓸 중간값이나 참조를 현재 호출에 보관한다.
            int direction=(CampaignInput.Down(KeyCode.DownArrow)?1:0)-(CampaignInput.Down(KeyCode.UpArrow)?1:0);
            // 'panel=="settings" && (left||right)'이 성립할 때 이 분기의 처리를 실행한다.
            if(panel=="settings" && (left||right))
            {
                ChangeSetting(left ? KeyCode.LeftArrow : KeyCode.RightArrow);
                return true;
            }
            // 'panel == "settings" && direction != 0'이 성립할 때 이 분기의 처리를 실행한다.
            if (panel == "settings" && direction != 0)
            {
                var choices = preferences.Navigation;
                int index = Array.FindIndex(choices, choice => choice.gameObject == selected);
                choices[index < 0 ? 0 : (index + direction + choices.Length) % choices.Length].Select();
                return true;
            }
            // 'direction==0'이 성립할 때 이 분기의 처리를 실행한다.
            if(direction==0)direction=(right?1:0)-(left?1:0);
            // 'direction!=0'이 성립할 때 이 분기의 처리를 실행한다.
            if(direction!=0)
            {
                var visible=Array.FindAll(dialogRoot.GetComponentsInChildren<Button>(),b=>b.interactable || (panel=="shop" && Array.IndexOf(trays,b)>=0));
                // 'visible.Length>0'이 성립할 때 이 분기의 처리를 실행한다.
                if(visible.Length>0)
                {
                    int index=Array.IndexOf(visible,selectedButton);
                    EventSystem.current.SetSelectedGameObject(visible[(index+direction+visible.Length)%visible.Length].gameObject);
                }
                return true;
            }
            // 'CampaignInput.Down(KeyCode.Return) && selectedButton && selectedButton.transform.IsChildOf(dialogRoot.transform)'이 성립할 때 이 분기의 처리를 실행한다.
            if(CampaignInput.Down(KeyCode.Return) && selectedButton && selectedButton.transform.IsChildOf(dialogRoot.transform))
            {
                // 'selectedButton.interactable'이 성립할 때 이 분기의 처리를 실행한다.
                if(selectedButton.interactable)selectedButton.onClick.Invoke();
                return true;
            }
            return false;
        }

        // 카메라 관련 상태를 필드에 두어 다음 호출과 프레임에서도 읽는다.
        private Vector2 previousCameraOffset;
        private Vector2 impulseAxis;
        // 타이밍 관련 상태를 필드에 두어 다음 호출과 프레임에서도 읽는다.
        private float impulseStart, impulseDuration, impulseStrength;

        internal void GuardianImpulse(int element,int beat,Vector2 contact)
        {
            // '!TitleSession.ScreenShake || !body'일 때 뒤쪽 갱신을 건너뛰고 현재 호출을 끝낸다.
            if(!TitleSession.ScreenShake || !body)return;
            bool heavy=element==1 || element==3;
            float side=body.position.x>=contact.x?1f:-1f;
            impulseAxis=heavy?new Vector2(side*.28f,1f):new Vector2(side,.42f);
            impulseStart=Time.time;
            // 타이밍 처리에 사용할 impulseDuration의 상태를 갱신한다.
            impulseDuration=beat==0?.26f:beat<0?.13f:.28f;
            // 피해와 체력 처리에 사용할 impulseStrength의 상태를 갱신한다.
            impulseStrength=beat==0?.045f:beat<0?.068f:heavy?.205f:.155f;
        }

        internal Vector2 ImpactOffset
        {
            get
            {
                // '!TitleSession.ScreenShake || Time.timeScale<=0'이 성립할 때 이 분기의 처리를 실행한다.
                if(!TitleSession.ScreenShake || Time.timeScale<=0)return Vector2.zero;
                float armor=Mathf.Max(0,cameraImpactUntil-Time.unscaledTime)*.33f;
                Vector2 offset=new Vector2(Mathf.Sin(Time.unscaledTime*118),Mathf.Cos(Time.unscaledTime*91))*armor;
                // 'Time.time < hitKickUntil'이 성립할 때 이 분기의 처리를 실행한다.
                if (Time.time < hitKickUntil)
                {
                    // 피해와 체력 계산에 쓸 중간값이나 참조를 현재 호출에 보관한다.
                    float remaining = (hitKickUntil - Time.time) / HitKickDuration;
                    float kick = .032f * remaining * Mathf.Cos((1f - remaining) * Mathf.PI * 2f);
                    offset += new Vector2(hitKickSide * kick, .24f * kick);
                }
                float age=Time.time-impulseStart;
                // 'age<impulseDuration'이 성립할 때 이 분기의 처리를 실행한다.
                if(age<impulseDuration)
                {
                    float t=age/impulseDuration;
                    float envelope=(1-t)*(1-t)*impulseStrength;
                    Vector2 cross=new Vector2(-impulseAxis.y,impulseAxis.x);
                    offset+=envelope*(impulseAxis*Mathf.Cos(t*18f)+cross*(.30f*Mathf.Sin(t*26f)));
                }
                return offset;
            }
        }
    }
}
