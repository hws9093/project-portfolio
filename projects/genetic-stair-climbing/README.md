# 유전 알고리즘으로 계단 오르기

Unity · C# · 물리 시뮬레이션

처음부터 계단을 오르게 하는 대신 평지에서 전진을 학습한 뒤 계단에 적응시키는 3D 시뮬레이션입니다.

![Unity에서 관절을 가진 보행 개체를 실행하고 세대 지표를 확인하는 모습](media/simulation.jpg)

## 구현에서 고민한 점

관절에 적용하는 동작을 유전체로 표현하고, 개체를 여러 번 실행해 결과를 비교합니다. 학습 관리, 유전체, 관절 제어를 분리해서 어떤 결과로 다음 세대를 선택하고 어떤 값이 실제 관절에 적용되는지 나눠 볼 수 있습니다.

## 코드 읽는 순서

[GAManager.cs](Assets/Scripts/GAManager.cs) → [Genome.cs](Assets/Scripts/Genome.cs) → [RagdollAgent.cs](Assets/Scripts/RagdollAgent.cs).

## 실행·공개 범위

[ProjectVersion.txt](ProjectSettings/ProjectVersion.txt)에 적힌 Unity 버전과 Assets/Scenes를 참고하세요. 실제 로봇에서 검증한 결과는 아닙니다.
