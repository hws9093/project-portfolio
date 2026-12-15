// 면접 공부 · 저장 요청을 묶고 성공 이후에 진행과 화면을 확정한다. CommitProgress → PumpSaves → CampaignRecord 순서로 읽는다.
// System의 타입을 전체 이름 없이 사용한다.
using System;
// System.Collections.Generic의 타입을 전체 이름 없이 사용한다.
using System.Collections.Generic;
// System.Runtime.CompilerServices의 타입을 전체 이름 없이 사용한다.
using System.Runtime.CompilerServices;
// System.Threading.Tasks의 타입을 전체 이름 없이 사용한다.
using System.Threading.Tasks;
// UnityEngine의 타입을 전체 이름 없이 사용한다.
using UnityEngine;

// 프로젝트 타입을 같은 이름의 다른 라이브러리 코드와 구분한다.
namespace SpiritRuins.Campaign
{
    // partial로 나뉜 파일들이 컴파일 시 하나의 클래스로 합쳐진다.
    public partial class CampaignStage
    {
        private sealed class SaveBatch
        {
            // 화면 표현 관련 상태를 필드에 두어 다음 호출과 프레임에서도 읽는다.
            internal CampaignRecord state, beforeFrame;
            // 화면 표현 관련 상태를 필드에 두어 다음 호출과 프레임에서도 읽는다.
            internal int frame=-1, countBeforeFrame;
            // 초기화한 저장 공간을 재사용한다. readonly는 이 필드에 다른 객체를 다시 대입하는 것을 막는다.
            internal readonly List<string> keys=new List<string>();
            // 초기화한 저장 공간을 재사용한다. readonly는 이 필드에 다른 객체를 다시 대입하는 것을 막는다.
            internal readonly List<Action> rollbacks=new List<Action>();
            // 진행 저장 관련 상태를 필드에 두어 다음 호출과 프레임에서도 읽는다.
            internal Action saved;
            // 화면 표현 관련 상태를 필드에 두어 다음 호출과 프레임에서도 읽는다.
            internal Action callbacksBeforeFrame;

            // 확정된 진행에서 독립된 후보를 만들고 저장 순번을 증가시킨다.
            internal SaveBatch(CampaignRecord basis)
            {
                state=basis.Copy();
                // 진행 저장 처리에 사용할 state.revision의 상태를 갱신한다.
                state.revision++;
            }

            // 같은 프레임에서 마지막에 사망하면 그 프레임의 변경만 취소할 수 있도록 첫 변경 직전 상태를 보관한다.
            internal void BeginFrame()
            {
                // 'frame==Time.frameCount'일 때 뒤쪽 갱신을 건너뛰고 현재 호출을 끝낸다.
                if(frame==Time.frameCount)return;
                // 화면 표현 처리에 사용할 frame의 상태를 갱신한다.
                frame=Time.frameCount;
                // 화면 표현 처리에 사용할 beforeFrame의 상태를 갱신한다.
                beforeFrame=state.Copy();
                // 화면 표현 처리에 사용할 countBeforeFrame의 상태를 갱신한다.
                countBeforeFrame=keys.Count;
                // 화면 표현 처리에 사용할 callbacksBeforeFrame의 상태를 갱신한다.
                callbacksBeforeFrame=saved;
            }

            // 성공 전에 보여준 임시 효과를 변경과 반대 순서로 되돌린다.
            internal void RollBackPreviews(int first=0)
            {
                // 개수나 순서, 인덱스가 필요한 처리이므로 지정한 범위에서 반복한다.
                for(int i=rollbacks.Count-1;i>=first;i--)rollbacks[i]?.Invoke();
            }
        }

        // 진행 저장 관련 상태를 필드에 두어 다음 호출과 프레임에서도 읽는다.
        private SaveBatch queuedSave, activeSave;
        private Task<string> writeJob;
        // 진행 저장 관련 상태를 필드에 두어 다음 호출과 프레임에서도 읽는다.
        private string panelBeforeError, messageBeforeError, sceneAfterSave;
        // 화면 조작 관련 상태를 필드에 두어 다음 호출과 프레임에서도 읽는다.
        private string waitingMenuPanel;
        // 식별과 필터 관련 상태를 필드에 두어 다음 호출과 프레임에서도 읽는다.
        private KeyCode waitingMenuKey;
        // 호출자가 값을 읽는 시점에 오른쪽 식을 계산해 전달한다.
        internal bool SavePending => activeSave!=null || queuedSave!=null;
        // 호출자가 값을 읽는 시점에 오른쪽 식을 계산해 전달한다.
        internal bool SaveFailed => panel=="saveError" && writeJob==null;

        // Gameplay sees the last durable record. Evaluate each change immediately
        // against the staged snapshot so two pickups and a checkpoint compose in order.
        // 중복 요청을 막고 변경을 확정 데이터 대신 저장 후보에 적용한다. 실제 완료 통지는 디스크 쓰기 뒤에 실행한다.
        public bool CommitProgress(Action change, Action onSaved=null, string key=null, Action onRollback=null,
            [CallerMemberName] string operation="")
        {
            // 'panel=="death" || panel=="saveError" || sceneAfterSave!=null'에 해당하면 기능이 성립할 조건이 아니므로 곧바로 실패로 끝낸다.
            if(panel=="death" || panel=="saveError" || sceneAfterSave!=null)return false;
            // 식별과 필터 처리에 사용할 key의 상태를 갱신한다.
            key=key??operation;
            // 현재 쓰는 후보와 대기 후보에 같은 작업 키가 등록돼 있으면 중복 저장 요청으로 판단한다.
            if((activeSave!=null && activeSave.keys.Contains(key)) ||
               (queuedSave!=null && queuedSave.keys.Contains(key)))return false;
            // 이미 쓰고 있는 후보가 있으면 그 변경까지 반영된 복사본을 출발점으로 삼아 뒤이은 요청을 이어 붙인다.
            if(queuedSave==null)queuedSave=new SaveBatch(activeSave?.state??Record);
            queuedSave.BeginFrame();
            // 저장 후보에 변경을 평가하기 전에 이미 확정된 진행 기록의 참조를 보관한다.
            var durable=Record;
            // 실패할 수 있는 작업과 오류·정리 처리를 연결한다.
            try
            {
                // 진행 변경 콜백이 저장 후보에만 적용되도록 읽고 쓸 대상을 잠시 바꾼다.
                Record=queuedSave.state;
                change();
            }
            // 변경 콜백이 예외를 내더라도 현재 확정 진행을 다시 참조하게 한다.
            finally { Record=durable; }
            queuedSave.keys.Add(key);
            queuedSave.rollbacks.Add(onRollback);
            // 진행 저장 처리에 사용할 queuedSave.saved의 상태를 갱신한다.
            queuedSave.saved+=onSaved;
            return true;
        }

        // 사망이 발생한 현재 프레임에 큐에 추가한 진행만 되돌린다. 이전 프레임 요청은 보존한다.
        private void DiscardDyingFrame()
        {
            // 'queuedSave==null || queuedSave.frame!=Time.frameCount'일 때 뒤쪽 갱신을 건너뛰고 현재 호출을 끝낸다.
            if(queuedSave==null || queuedSave.frame!=Time.frameCount)return;
            // 현재 프레임에 반영해 둔 시각·게임 반응만 역순으로 되돌린다.
            queuedSave.RollBackPreviews(queuedSave.countBeforeFrame);
            // 'queuedSave.countBeforeFrame==0'일 때 뒤쪽 갱신을 건너뛰고 현재 호출을 끝낸다.
            if(queuedSave.countBeforeFrame==0){queuedSave=null;return;}
            // 진행 저장 처리에 사용할 queuedSave.state의 상태를 갱신한다.
            queuedSave.state=queuedSave.beforeFrame;
            // 진행 저장 처리에 사용할 queuedSave.saved의 상태를 갱신한다.
            queuedSave.saved=queuedSave.callbacksBeforeFrame;
            queuedSave.keys.RemoveRange(queuedSave.countBeforeFrame,queuedSave.keys.Count-queuedSave.countBeforeFrame);
            queuedSave.rollbacks.RemoveRange(queuedSave.countBeforeFrame,queuedSave.rollbacks.Count-queuedSave.countBeforeFrame);
        }

        // 완료된 작업을 확인해 성공이면 진행을 확정하고 실패면 복구와 재시도 화면으로 연결한다. 보류된 씬 전환도 확인한다.
        private void PumpSaves()
        {
            // 'writeJob!=null && writeJob.IsCompleted'이 성립할 때 이 분기의 처리를 실행한다.
            if(writeJob!=null && writeJob.IsCompleted)
            {
                // 실패와 재시도 계산에 쓸 중간값이나 참조를 현재 호출에 보관한다.
                string error=WriteResult(writeJob);
                writeJob=null;
                // 'error!=null'이 성립할 때 이 분기의 처리를 실행한다.
                if(error!=null)
                {
                    queuedSave?.RollBackPreviews();
                    activeSave.RollBackPreviews();
                    // 'panel!="saveError"'이 성립할 때 이 분기의 처리를 실행한다.
                    if(panel!="saveError"){panelBeforeError=panel;messageBeforeError=message;}
                    // 'panelBeforeError=="death" && deathCover'이 성립할 때 이 분기의 처리를 실행한다.
                    if(panelBeforeError=="death" && deathCover)deathCover.gameObject.SetActive(false);
                    Show("saveError","저장 공간과 쓰기 권한을 확인한 뒤 다시 시도하세요.\n"+error);
                    return;
                }
                // 진행 저장 계산에 쓸 중간값이나 참조를 현재 호출에 보관한다.
                var committed=activeSave;
                // 진행 저장 처리에 사용할 activeSave의 상태를 갱신한다.
                activeSave=null;
                // 파일 쓰기에 성공한 후보를 플레이 중 읽는 확정 데이터로 바꾼다.
                Record=committed.state;
                // 'panel=="saveError"'이 성립할 때 이 분기의 처리를 실행한다.
                if(panel=="saveError")
                {
                    // 'panelBeforeError==""'이 성립할 때 이 분기의 처리를 실행한다.
                    if(panelBeforeError=="")Close();
                    else if(panelBeforeError=="death")
                    {
                        // 화면 조작 처리에 사용할 panel의 상태를 갱신한다.
                        panel="death";
                        // GameObject의 활성 상태를 바꿔 표시와 컴포넌트 동작을 갱신한다.
                        dialogRoot.SetActive(false);
                        // 'deathCover'이 성립할 때 이 분기의 처리를 실행한다.
                        if(deathCover)deathCover.gameObject.SetActive(true);
                    }
                    else Show(panelBeforeError,messageBeforeError);
                }
                // 저장이 완료됐음을 기다리던 게임 로직에 알린다.
                committed.saved?.Invoke();
            }
            // 'activeSave==null && queuedSave!=null'이 성립할 때 이 분기의 처리를 실행한다.
            if(activeSave==null && queuedSave!=null)
            {
                // 진행 저장 처리에 사용할 activeSave의 상태를 갱신한다.
                activeSave=queuedSave;
                // 진행 저장 처리에 사용할 queuedSave의 상태를 갱신한다.
                queuedSave=null;
                // 확정 전 상태를 백그라운드에서 쓰게 시작하고, 다음 프레임들이 완료 상태를 확인한다.
                writeJob=activeSave.state.WriteInBackground();
            }
            // '!SavePending && sceneAfterSave!=null'이 성립할 때 이 분기의 처리를 실행한다.
            if(!SavePending && sceneAfterSave!=null)
            {
                // 게임 진행 위치 계산에 쓸 중간값이나 참조를 현재 호출에 보관한다.
                string scene=sceneAfterSave;
                // 진행 저장 처리에 사용할 sceneAfterSave의 상태를 갱신한다.
                sceneAfterSave=null;
                LoadCampaignScene(scene);
            }
            // '!SavePending && waitingMenuPanel!=null'이 성립할 때 이 분기의 처리를 실행한다.
            if(!SavePending && waitingMenuPanel!=null)
            {
                bool stillHere=panel==waitingMenuPanel;
                // 화면 조작 처리에 사용할 waitingMenuPanel의 상태를 갱신한다.
                waitingMenuPanel=null;
                // 'stillHere'이 성립할 때 이 분기의 처리를 실행한다.
                if(stillHere)HandleMenuAction(waitingMenuKey);
            }
        }

        // 작업이 돌려준 오류뿐 아니라 예외로 끝난 경우도 화면에 전달할 문자열로 정리한다.
        private static string WriteResult(Task<string> job)
        {
            // 실패할 수 있는 작업과 오류·정리 처리를 연결한다.
            try{return job.GetAwaiter().GetResult();}
            // 지정한 종류의 예외를 받아 실패 처리로 이어간다.
            catch(Exception error){return error.GetBaseException().Message;}
        }

        // 실패한 후보를 다시 기록한다. 이미 쓰는 작업이 진행 중이면 같은 작업을 시작하지 않는다.
        private void RetryCommit()
        {
            // 확정 전 상태를 백그라운드에서 쓰게 시작하고, 다음 프레임들이 완료 상태를 확인한다.
            if(activeSave!=null && writeJob==null)writeJob=activeSave.state.WriteInBackground();
        }

        // The operating system may stop giving Unity frames on exit. Only this
        // teardown path joins the writer, and it never runs gameplay callbacks.
        // 종료 시에는 다음 프레임을 기대할 수 없어 보류 요청을 마무리한다.
        private void FlushOnExit()
        {
            // '!SavePending'일 때 뒤쪽 갱신을 건너뛰고 현재 호출을 끝낸다.
            if(!SavePending)return;
            // 실패와 재시도 계산에 쓸 중간값이나 참조를 현재 호출에 보관한다.
            string error=null;
            // 'activeSave!=null && writeJob==null'일 때 뒤쪽 갱신을 건너뛰고 현재 호출을 끝낸다.
            if(activeSave!=null && writeJob==null)return; // A failed purchase still needs the player's retry.
            // 'writeJob!=null'이 성립할 때 이 분기의 처리를 실행한다.
            if(writeJob!=null)
                // 실패와 재시도 처리에 사용할 error의 상태를 갱신한다.
                error=WriteResult(writeJob);
            // 'error==null && queuedSave!=null'이 성립할 때 이 분기의 처리를 실행한다.
            if(error==null && queuedSave!=null)
                // 실패와 재시도 처리에 사용할 error의 상태를 갱신한다.
                error=WriteResult(queuedSave.state.WriteInBackground());
            // 'error!=null'이 성립할 때 이 분기의 처리를 실행한다.
            if(error!=null)Debug.LogWarning("마지막 진행 기록을 저장할 수 없습니다. "+error);
            // 진행 저장 처리에 사용할 queuedSave의 상태를 갱신한다.
            queuedSave=activeSave=null;
            writeJob=null;
        }

        private void OnApplicationQuit(){FlushOnExit();}
    }
}
