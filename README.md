# 프로젝트 포트폴리오

게임, 그래픽스, 시뮬레이션, AI 프로젝트를 분야별로 정리했습니다. 이름을 누르면 **개별 GitHub 저장소**가 열립니다. 구현 과정, 코드 읽는 순서와 실행 범위는 각 README에서 확인할 수 있습니다.

## 게임과 엔진

| 프로젝트 | 무엇을 만들었는지 | 기술 · 공개 범위 |
| --- | --- | --- |
| [The Crane](https://github.com/hws9093/the-crane-case-study) | 지도 단서로 묻힌 체인을 찾는 협동 복구 게임 | Unity · C# · 팀 프로젝트 · 설계 사례 |
| [정령의 유적](https://github.com/hws9093/spirit-ruins) | 정령 능력으로 이동하고 보스 패턴을 공략하는 2D 플랫포머 | Unity · C# · 코드 공개 |
| [뽑기](https://github.com/hws9093/claw-machine-prototype) | 집게를 조작하고 밤에는 CCTV를 확인하는 1인칭 프로토타입 | Unity · C# · 코드 · 테스트 소스 |
| [FPS 프로토타입](projects/fps-prototype/) | 적 행동의 상태 전환과 반복 오브젝트 재사용 | Unity · C# · 실습 코드 · 분리 대기 |
| [C++ 2D 엔진과 서바이버 게임](projects/survivor-engine/) | 렌더링·물리와 게임 전투 규칙을 분리 | C++ · 2D 엔진 · 코드 예시 · 분리 대기 |

## 그래픽스와 시뮬레이션

| 프로젝트 | 무엇을 만들었는지 | 기술 · 공개 범위 |
| --- | --- | --- |
| [CPU 레이트레이서](https://github.com/hws9093/cpu-raytracer) | 구와 평면의 교차부터 그림자·반사까지 CPU로 계산 | C++17 · CMake · 빌드 · 테스트 가능 |
| [베지에 회전체 렌더러](https://github.com/hws9093/bezier-revolution) | 곡선의 미분을 이용해 회전체와 표면 법선을 계산 | C++17 · Direct3D 11 · HLSL · Windows 빌드 가능 |
| [지구–화성 호만 전이](https://github.com/hws9093/hohmann-transfer) | 위상각을 맞춰 지구 출발부터 화성 접근까지 관찰 | Unity · C# · 코드 · 장면 예시 |
| [장애인 화재 대피 시뮬레이션](https://github.com/hws9093/accessible-fire-evacuation) | 대피 조건을 바꿔 이동 시간과 결과를 비교 | Unity · C# · 코드 · 장면 예시 |
| [유전 알고리즘 계단 오르기](https://github.com/hws9093/genetic-stair-climbing) | 평지부터 계단까지 관절을 가진 에이전트의 학습 관찰 | Unity · C# · 코드 · 장면 예시 |

## 앱과 AI

| 프로젝트 | 무엇을 만들었는지 | 기술 · 공개 범위 |
| --- | --- | --- |
| [New Run](https://github.com/hws9093/new-run-logic) | 러닝 기록의 완주 표시와 크루 트랙 배치 | TypeScript · React Native · 코드 발췌 · 테스트 |
| [페트병 라벨링과 YOLO](https://github.com/hws9093/pet-bottle-detection) | 라벨과 검출 결과를 대조한 물체 검출 실험 | Python · Roboflow · YOLO · 실험 문서 |
| [이동 중 화면 사용: 경로 단서 실험](projects/route-cue/) | 경로와 새 위치를 매칭해 방향 단서를 탐색 | Python · 실험 코드 · 분리 대기 |
| [공부 시간 배분 도구](projects/study-time-planner/) | 과목 중요도와 시간 상한을 반영한 공부 계획 | Python · Streamlit · 실행 가능한 앱 소스 · 분리 대기 |

## 사용 범위

별도 라이선스가 명시되지 않은 코드는 공개만으로 재배포 권한이 생기지 않습니다. 팀 소스, 운영 설정, 실사용 데이터는 공개본에 포함하지 않습니다.

## 어디부터 보면 좋을까요?

- **직접 빌드해 보고 싶다면:** [CPU 레이트레이서](https://github.com/hws9093/cpu-raytracer). 렌더링 결과, CMake 빌드, 테스트가 있습니다.
- **게임 구조가 궁금하다면:** [정령의 유적](https://github.com/hws9093/spirit-ruins). 캐릭터 이동과 보스 코드를 나눠 볼 수 있습니다.
- **짧은 코드와 테스트부터 보고 싶다면:** [New Run](https://github.com/hws9093/new-run-logic). 기록 표시와 아바타 배치를 예제로 읽을 수 있습니다.

[분리 전 저장소 스냅샷](https://github.com/hws9093/project-portfolio/tree/9448f8807a5817b175b02a54251e4e41f6ebf457) · [보안 문제 신고](SECURITY.md)
