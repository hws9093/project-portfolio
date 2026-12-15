# 뽑기: 인형뽑기방 프로토타입

Unity · C# · 1인칭 게임

낮에는 인형을 뽑고, 밤에는 CCTV로 이상 현상을 확인하는 게임 프로토타입입니다.

## 구현에서 고민한 점

집게를 내린 뒤에는 닫기, 들어 올리기, 배출, 복귀의 순서를 지켜야 합니다. 동작 단계를 상태로 나눠 각 단계에서 어떤 입력과 센서 신호를 받아들이는지 코드와 테스트에서 함께 볼 수 있습니다.

## 코드 읽는 순서

[ClawStateMachine.cs](Assets/_Claw/Scripts/Runtime/ClawStateMachine.cs) → [Edit Mode 테스트](Assets/_Claw/Tests/EditMode/ClawStateMachineTests.cs).

## 실행·공개 범위

외부 모델과 소리 등이 빠진 코드·장면 공개본입니다. 테스트 소스는 포함했지만 이 공개본에서 Unity 전체 실행은 확인하지 않았습니다.
