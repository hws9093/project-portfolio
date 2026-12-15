// 면접 공부 · 바람·어둠·빛 구역의 반격 장치다. 연속 밧줄, 그림자 이동, 광선 유지의 조건을 따로 확인한다.
// System.Collections의 타입을 전체 이름 없이 사용한다.
using System.Collections;
// UnityEngine의 타입을 전체 이름 없이 사용한다.
using UnityEngine;

// 프로젝트 타입을 같은 이름의 다른 라이브러리 코드와 구분한다.
namespace SpiritRuins.Campaign
{
    // partial로 나뉜 파일들이 컴파일 시 하나의 클래스로 합쳐진다.
    public sealed partial class CampaignBoss
    {
        // 외부에서는 읽을 수 있고 쓰기는 내부에서만 하도록 상태 변경 위치를 제한한다.
        internal bool LateCounterOpen { get; private set; }
        // 외부에서는 읽을 수 있고 쓰기는 내부에서만 하도록 상태 변경 위치를 제한한다.
        internal bool LateCounterArmed { get; private set; }
        // 외부에서는 읽을 수 있고 쓰기는 내부에서만 하도록 상태 변경 위치를 제한한다.
        internal Vector2 LateFirstPoint { get; private set; }
        // 외부에서는 읽을 수 있고 쓰기는 내부에서만 하도록 상태 변경 위치를 제한한다.
        internal Vector2 LateSecondPoint { get; private set; }
        // 외부에서는 읽을 수 있고 쓰기는 내부에서만 하도록 상태 변경 위치를 제한한다.
        internal int LensSetting { get; private set; }
        // 타이밍 관련 상태를 필드에 두어 다음 호출과 프레임에서도 읽는다.
        private float holdTime;
        private Transform lateRig;
        private SpriteRenderer firstProp, secondProp, barrel, reflectedRay, shadowPath;
        private static Sprite penumbra;
        // 초기화한 저장 공간을 재사용한다. readonly는 이 필드에 다른 객체를 다시 대입하는 것을 막는다.
        private static readonly Sprite[] lateSprites=new Sprite[8];
        private static Sprite rayStroke, braidedCable;
        // 화면 표현 관련 상태를 필드에 두어 다음 호출과 프레임에서도 읽는다.
        private static readonly float[] LensAngles={-16,0,20};

        private static Sprite LateSprite(int n)
        {
            // '!lateSprites[n]'이 성립할 때 이 분기의 처리를 실행한다.
            if(!lateSprites[n])
            {
                var sheet=Resources.Load<Texture2D>("GuardianClimax/LateCounterProps");
                // 화면 표현 처리에 사용할 lateSprites[n]의 상태를 갱신한다.
                lateSprites[n]=Sprite.Create(sheet,new Rect(40*n,0,40,40),new Vector2(.5f,.5f),22,0,SpriteMeshType.FullRect);
            }
            return lateSprites[n];
        }

        private SpriteRenderer PlaceProp(string name,Sprite image,Vector2 point,int order)
        {
            var r=new GameObject(name).AddComponent<SpriteRenderer>();
            r.transform.SetParent(lateRig,false);
            // 위치 또는 방향 처리에 사용할 r.transform.position의 상태를 갱신한다.
            r.transform.position=point;
            // 화면 표현 처리에 사용할 r.sprite의 상태를 갱신한다.
            r.sprite=image;
            r.sortingOrder=order;
            return r;
        }

        private void ResetLateCounter()
        {
            LateCounterOpen=LateCounterArmed=false;
            // 타이밍 처리에 사용할 holdTime의 상태를 갱신한다.
            holdTime=0;
            LensSetting=0;
            // 'lateRig'이 성립할 때 이 분기의 처리를 실행한다.
            if(lateRig)
            {
                // GameObject의 활성 상태를 바꿔 표시와 컴포넌트 동작을 갱신한다.
                lateRig.gameObject.SetActive(false);
                // 역할이 끝난 객체를 이후 갱신과 판정에서 정리한다.
                Destroy(lateRig.gameObject);
            }
            lateRig=null;
        }

        private void SetupLateRig(int chapter,Vector2 origin,float side)
        {
            lateRig=new GameObject("Guardian counter mechanism").transform;
            lateRig.SetParent(transform,false);
            // 'chapter==4'이 성립할 때 이 분기의 처리를 실행한다.
            if(chapter==4)
            {
                // 위치 또는 방향 처리에 사용할 LateFirstPoint의 상태를 갱신한다.
                LateFirstPoint=origin+new Vector2(-1.65f*side,1.95f);
                // 위치 또는 방향 처리에 사용할 LateSecondPoint의 상태를 갱신한다.
                LateSecondPoint=origin+new Vector2(1.65f*side,2.6f);
                SuspendWindGrip(origin, LateFirstPoint);
                SuspendWindGrip(origin, LateSecondPoint);
                firstProp=PlaceProp("Lift rope",LateSprite(0),LateFirstPoint,3);
                secondProp=PlaceProp("Brake bell rope",LateSprite(1),LateSecondPoint,3);
                return;
            }
            // 'chapter==5'이 성립할 때 이 분기의 처리를 실행한다.
            if(chapter==5)
            {
                // 위치 또는 방향 처리에 사용할 LateFirstPoint의 상태를 갱신한다.
                LateFirstPoint=origin+new Vector2(1.65f*side,.84f);
                // 위치 또는 방향 처리에 사용할 LateSecondPoint의 상태를 갱신한다.
                LateSecondPoint=origin+new Vector2(-2.22f*side,.81f);
                firstProp=PlaceProp("Shutter lantern",LateSprite(2),LateFirstPoint,3);
                secondProp=PlaceProp("Shadow catch",LateSprite(4),LateSecondPoint,4);
                // '!penumbra'이 성립할 때 이 분기의 처리를 실행한다.
                if(!penumbra)penumbra=CampaignHazard.Raster("....++.....+....++....+....","..+++###++##+++###+++##+...","###########################","...++++++##++++++##++++++..");
                shadowPath=PlaceProp("Lantern shadow on the floor",penumbra,origin+Vector2.up*.12f,3);
                shadowPath.enabled=false;
                return;
            }
            // 위치 또는 방향 처리에 사용할 LateFirstPoint의 상태를 갱신한다.
            LateFirstPoint=origin+new Vector2(2.1f*side,.82f);
            float run=-4.6f*side;
            Vector2 pivot=LateFirstPoint+Vector2.up*.13f;
            Vector2 gem=pivot+new Vector2(run,Mathf.Abs(run)*Mathf.Tan(20*Mathf.Deg2Rad));
            // 위치 또는 방향 처리에 사용할 LateSecondPoint의 상태를 갱신한다.
            LateSecondPoint=gem;
            firstProp=PlaceProp("Observatory tripod",LateSprite(5),LateFirstPoint,3);
            secondProp=PlaceProp("Receiving crystal",LateSprite(7),gem,5);
            barrel=PlaceProp("Tilting telescope",LateSprite(6),pivot,4);
            // '!rayStroke'이 성립할 때 이 분기의 처리를 실행한다.
            if(!rayStroke)rayStroke=CampaignHazard.Raster("...++++...","##########","...++++...");
            reflectedRay=PlaceProp("Sight line",rayStroke,pivot,4);
        }

        private void SuspendWindGrip(Vector2 origin,Vector2 grip)
        {
            // '!braidedCable'이 성립할 때 이 분기의 처리를 실행한다.
            if(!braidedCable)braidedCable=CampaignHazard.Raster("+++..+++..+++..+++..","####################","..+++..+++..+++..+++");
            float sign=Mathf.Sign(grip.x-origin.x);
            Vector2 anchor=origin+new Vector2(sign*5.9f,3.65f);
            Vector2 pulley=grip+Vector2.up*1.33f;
            void Cable(Vector2 from,Vector2 to)
            {
                var line=PlaceProp("Braided rescue line",braidedCable,(from+to)*.5f,1);
                Vector2 span=to-from;
                line.transform.rotation=Quaternion.Euler(0,0,Mathf.Atan2(span.y,span.x)*Mathf.Rad2Deg);
                // 화면 표현 처리에 사용할 line.transform.localScale의 상태를 갱신한다.
                line.transform.localScale=new Vector3(span.magnitude,.50f,1);
                // 화면 표현 처리에 사용할 line.color의 상태를 갱신한다.
                line.color=new Color(.65f,.56f,.36f,.93f);
            }
            Cable(anchor,pulley);
            Cable(pulley,grip+Vector2.up*.89f);
        }

        // 여러 프레임에 걸쳐 단계를 진행할 수 있도록 코루틴으로 처리한다.
        private IEnumerator LateGuardianTrial(int chapter,Vector2 origin,float side)
        {
            ResetLateCounter();
            SetupLateRig(chapter,origin,side);
            LateCounterOpen=true;
            float startedAt=Time.time;
            float limit=chapter==5?5f:4f;
            followupWindupStart=Time.time;
            followupWindupEnd=opensAt=Time.time+limit;
            closesAt=opensAt+ClimaxRecoverySeconds;
            bool solved=false;
#if UNITY_EDITOR || CAMPAIGN_PLAYER_QA
            Debug.Log($"COUNTER AIM chapter={chapter} time={Time.time:F2}");
#endif
            // 조건이 유지되는 동안 반복하고 조건이 끝나면 다음 단계로 넘어간다.
            while(Fighting && !releasing && Time.time<startedAt+limit)
            {
                // 지면과 발 위치 계산에 쓸 중간값이나 참조를 현재 호출에 보관한다.
                Vector2 foot=stage.Body.position;

                // 'chapter==4'이 성립할 때 이 분기의 처리를 실행한다.
                if(chapter==4)solved=CatchWindRopes(foot);
                else if(chapter==5)solved=CrossLampShadow(foot);
                else solved=AlignObservatory(foot,side);
                // 'solved'이 성립할 때 이 분기의 처리를 실행한다.
                if(solved)break;
                // 현재 진행 상태를 유지하고 다음 프레임에 이 지점 이후를 실행한다.
                yield return null;
            }
            LateCounterOpen=false;
            // '!Fighting || releasing'일 때 이후 단계를 실행하지 않고 코루틴을 끝낸다.
            if(!Fighting || releasing)yield break;
            // 'solved'이 성립할 때 이 분기의 처리를 실행한다.
            if(solved)
            {
                CompleteGuardianCounter(chapter==4?320:chapter==5?360:420,chapter==4?4f:4.5f);
            }
#if UNITY_EDITOR || CAMPAIGN_PLAYER_QA
            Debug.Log($"LATE COUNTER {(solved?"PASS":"SKIPPED")} chapter={chapter} time={Time.time:F2}");
#endif
            // '!solved && lateRig'이 성립할 때 이 분기의 처리를 실행한다.
            if(!solved && lateRig)lateRig.gameObject.SetActive(false);
        }

        // 바람 보스전의 첫째·둘째 밧줄을 정해진 조건에서 연속으로 잡았는지 검사한다.
        private bool CatchWindRopes(Vector2 foot)
        {
            Vector2 hand=foot+Vector2.up*.65f;
            // '!LateCounterArmed'이 성립할 때 이 분기의 처리를 실행한다.
            if(!LateCounterArmed)
            {
                
                // 'stage.Motor.IsGrounded || Vector2.Distance(hand,LateFirstPoint)>.81f'에 해당하면 기능이 성립할 조건이 아니므로 곧바로 실패로 끝낸다.
                if(stage.Motor.IsGrounded || Vector2.Distance(hand,LateFirstPoint)>.81f)return false;
                LateCounterArmed=true;
                stage.Motor.Rebound(false);
                // 속도 계산에 쓸 중간값이나 참조를 현재 호출에 보관한다.
                Vector2 velocity=stage.Body.velocity;
                // 속도 처리에 사용할 stage.Body.velocity의 상태를 갱신한다.
                stage.Body.velocity=new Vector2(Mathf.Sign(LateSecondPoint.x-LateFirstPoint.x)*4.6f,Mathf.Max(velocity.y,8.1f));
                // 화면 표현 처리에 사용할 firstProp.color의 상태를 갱신한다.
                firstProp.color=new Color(.57f,.79f,.71f);
                firstProp.transform.rotation=Quaternion.Euler(0,0,16*Mathf.Sign(velocity.x));
                stage.Signal(FieldSound.Rebound);
            }
            return !stage.Motor.IsGrounded && Vector2.Distance(hand,LateSecondPoint)<1.02f;
        }

        // 등불을 이용해 연 그림자 길을 기한 안에 건너 반격했는지 판정한다.
        private bool CrossLampShadow(Vector2 foot)
        {
            // '!LateCounterArmed'이 성립할 때 이 분기의 처리를 실행한다.
            if(!LateCounterArmed)
            {
                
                bool reachable=stage.Motor.IsGrounded && Mathf.Abs(foot.x-LateFirstPoint.x)<.95f &&
                               Mathf.Abs(foot.y+.65f-LateFirstPoint.y)<.85f;
                // '(foot-LateFirstPoint).sqrMagnitude<3.5f*3.5f'이 성립할 때 이 분기의 처리를 실행한다.
                if((foot-LateFirstPoint).sqrMagnitude<3.5f*3.5f)
                    stage.OfferWorldPrompt(LateFirstPoint+Vector2.up*1.30f,"등불 가리기",reachable,CampaignAction.AimDown);
                bool hiding=reachable &&
                    CampaignInput.Hold(CampaignAction.AimDown);
                // 타이밍 처리에 사용할 holdTime의 상태를 갱신한다.
                holdTime=hiding?holdTime+Time.deltaTime:0;
                // 'holdTime<.3f'에 해당하면 기능이 성립할 조건이 아니므로 곧바로 실패로 끝낸다.
                if(holdTime<.3f)return false;
                LateCounterArmed=true;
                // 타이밍 처리에 사용할 holdTime의 상태를 갱신한다.
                holdTime=Time.time;
                // 화면 표현 처리에 사용할 firstProp.sprite의 상태를 갱신한다.
                firstProp.sprite=LateSprite(3);
                // 화면 표현 처리에 사용할 secondProp.color의 상태를 갱신한다.
                secondProp.color=new Color(.79f,.66f,.94f);
                stage.Signal(FieldSound.Device);
            }
            const float shadowPathSeconds = 1.5f;
            float shadowLife=Mathf.Clamp01(1-(Time.time-holdTime)/shadowPathSeconds);
            shadowPath.enabled=true;
            // 위치 또는 방향 처리에 사용할 shadowPath.transform.position의 상태를 갱신한다.
            shadowPath.transform.position=new Vector2((LateFirstPoint.x+LateSecondPoint.x)*.5f,transform.position.y+.12f);
            // 화면 표현 처리에 사용할 shadowPath.transform.localScale의 상태를 갱신한다.
            shadowPath.transform.localScale=new Vector3(Mathf.Abs(LateFirstPoint.x-LateSecondPoint.x)+.85f,1.5f,1);
            // 화면 표현 처리에 사용할 shadowPath.color의 상태를 갱신한다.
            shadowPath.color=new Color(.36f,.27f,.57f,.35f+.60f*shadowLife);
            // 'Time.time>holdTime+shadowPathSeconds'이 성립할 때 이 분기의 처리를 실행한다.
            if(Time.time>holdTime+shadowPathSeconds)
            {
                LateCounterArmed=false;
                // 타이밍 처리에 사용할 holdTime의 상태를 갱신한다.
                holdTime=0;
                // 화면 표현 처리에 사용할 firstProp.sprite의 상태를 갱신한다.
                firstProp.sprite=LateSprite(2);
                shadowPath.enabled=false;
                // 화면 표현 처리에 사용할 secondProp.color의 상태를 갱신한다.
                secondProp.color=Color.white;
                return false;
            }
            return stage.Motor.IsGrounded && Mathf.Abs(foot.x-LateSecondPoint.x)<.70f;
        }

        // 광선을 수정에 맞추는 동안 시간을 쌓고 빗나가면 누적을 초기화한다.
        private bool AlignObservatory(Vector2 foot,float side)
        {
            
            bool reachable=stage.Motor.IsGrounded && Mathf.Abs(foot.x-LateFirstPoint.x)<1.03f &&
                           Mathf.Abs(foot.y+.65f-LateFirstPoint.y)<.85f;
            // '(foot-LateFirstPoint).sqrMagnitude<3.5f*3.5f'이 성립할 때 이 분기의 처리를 실행한다.
            if((foot-LateFirstPoint).sqrMagnitude<3.5f*3.5f)
                stage.OfferWorldPrompt(LateFirstPoint+Vector2.up*1.30f,"렌즈 돌리기",reachable);
            // 'reachable && CampaignInput.Down(CampaignAction.Interact)'이 성립할 때 이 분기의 처리를 실행한다.
            if(reachable && CampaignInput.Down(CampaignAction.Interact))
            {
                LensSetting=(LensSetting+1)%LensAngles.Length;
                stage.Signal(FieldSound.Device);
            }
            // 화면 표현 계산에 쓸 중간값이나 참조를 현재 호출에 보관한다.
            float angle=LensAngles[LensSetting]*Mathf.Deg2Rad;
            // 위치 또는 방향 계산에 쓸 중간값이나 참조를 현재 호출에 보관한다.
            Vector2 direction=new Vector2(-side*Mathf.Cos(angle),Mathf.Sin(angle));
            Vector2 pivot=barrel.transform.position;
            float distance=Vector2.Distance(pivot,LateSecondPoint);
            Vector2 tip=pivot+direction*distance;
            float heading=Mathf.Atan2(direction.y,direction.x)*Mathf.Rad2Deg;
            barrel.flipY=direction.x<0;
            barrel.transform.rotation=Quaternion.Euler(0,0,heading);
            // 위치 또는 방향 처리에 사용할 reflectedRay.transform.position의 상태를 갱신한다.
            reflectedRay.transform.position=(pivot+tip)*.5f;
            reflectedRay.transform.rotation=Quaternion.Euler(0,0,heading);
            // 화면 표현 처리에 사용할 reflectedRay.transform.localScale의 상태를 갱신한다.
            reflectedRay.transform.localScale=new Vector3(distance,.20f,1);
            bool aligned=Vector2.Distance(tip,LateSecondPoint)<.30f;
            // 화면 표현 처리에 사용할 reflectedRay.color의 상태를 갱신한다.
            reflectedRay.color=aligned?new Color(.99f,.89f,.46f,.92f):new Color(.64f,.79f,.77f,.56f);
            // 화면 표현 처리에 사용할 secondProp.color의 상태를 갱신한다.
            secondProp.color=aligned?new Color(1,.92f,.62f):Color.white;
            // 타이밍 처리에 사용할 holdTime의 상태를 갱신한다.
            holdTime=aligned?holdTime+Time.deltaTime:0;
            return holdTime>=.5f;
        }

        // 현재 공격 박자에 맞는 후반 구역 반격 진행을 갱신한다.
        private Vector2 LateCounterBeat(Vector2 origin,float side,float warningSeconds,float activeSeconds,out int soundElement)
        {
            // 정령이나 속성 처리에 사용할 soundElement의 상태를 갱신한다.
            soundElement=stage.chapter;
            // 위치 또는 방향 계산에 쓸 중간값이나 참조를 현재 호출에 보관한다.
            Vector2 point=LateSecondPoint;
            // 'stage.chapter==4'이 성립할 때 이 분기의 처리를 실행한다.
            if(stage.chapter==4)
            {
                secondProp.transform.rotation=Quaternion.Euler(0,0,28*side);
                // The opened brake redirects the crosswind to the roof.
                CampaignHazard.Spawn(this,origin+new Vector2(-4.4f*side,4.9f),new Vector2(1.2f,.4f),
                    Vector2.right*8*side,warningSeconds,activeSeconds,Colors[4],4,true);
            }
            else if(stage.chapter==5)
            {
                // 화면 표현 처리에 사용할 secondProp.transform.localScale의 상태를 갱신한다.
                secondProp.transform.localScale=new Vector3(1.15f,.55f,1);
                // The weight holds down the shadow columns in the crossing.
                // 현재 후보와 결과를 구분해서 처리하기 위해 컬렉션을 하나씩 순회한다.
                foreach(int end in new[]{-1,1})
                    CampaignHazard.Spawn(this,origin+new Vector2(6*end,.48f),new Vector2(.8f,.92f),
                        Vector2.zero,warningSeconds,activeSeconds,Colors[5],5,true);
            }
            else
            {
                // The receiver sends the last ray straight back toward the guardian.
                // 대상 계산에 쓸 중간값이나 참조를 현재 호출에 보관한다.
                Vector2 target=actor.Heart;
                Vector2 delta=target-LateSecondPoint;
                // 위치 또는 방향 처리에 사용할 reflectedRay.transform.position의 상태를 갱신한다.
                reflectedRay.transform.position=(target+LateSecondPoint)*.5f;
                reflectedRay.transform.rotation=Quaternion.Euler(0,0,Mathf.Atan2(delta.y,delta.x)*Mathf.Rad2Deg);
                // 화면 표현 처리에 사용할 reflectedRay.transform.localScale의 상태를 갱신한다.
                reflectedRay.transform.localScale=new Vector3(delta.magnitude,.41f,1);
                // 화면 표현 처리에 사용할 reflectedRay.color의 상태를 갱신한다.
                reflectedRay.color=new Color(1,.91f,.55f);
                // 위치 또는 방향 처리에 사용할 point의 상태를 갱신한다.
                point=target;
            }
            // 'lateRig'이 성립할 때 이 분기의 처리를 실행한다.
            if(lateRig)Destroy(lateRig.gameObject,4.85f);
            climaxRefuge=origin.x;
            // 입력과 점프 처리에 사용할 ClimaxJump의 상태를 갱신한다.
            ClimaxJump=false;
            return point;
        }
    }
}
