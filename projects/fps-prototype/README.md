# FPS 프로토타입

Unity · C# · 튜토리얼 기반 실습

플레이어와 사물의 상호작용, 적의 상태 전환, 반복 생성되는 오브젝트의 재사용을 연습했습니다.

## 구현에서 고민한 점

적 행동은 상태 머신으로 구분하고, 반복 등장하는 적이나 이펙트는 풀에서 다시 쓸 수 있게 했습니다. 동작 규칙과 오브젝트 수명 관리를 각각 읽을 수 있습니다.

## 코드 읽는 순서

[EnemyFSM.cs](Assets/Scripts/EnemyFSM.cs) · [EnemyMemoryPool.cs](Assets/Scripts/EnemyMemoryPool.cs).

## 실행·공개 범위

학습용 코드 예시입니다. 외부 리소스와 플레이 빌드는 공개하지 않습니다.
