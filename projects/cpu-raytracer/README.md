# CPU 레이트레이서

C++17 · CMake · 컴퓨터 그래픽스

같은 구와 평면도 반사를 얼마나 추적하느냐에 따라 다르게 보입니다. 이 프로젝트에서는 픽셀의 색이 어떤 광선 계산에서 나오는지 C++ 코드로 따라갈 수 있습니다.

![반사된 구와 바닥 그림자가 보이는 CPU 렌더링 결과](media/render.jpg)

## 구현에서 고민한 점

카메라에서 쏜 광선의 가장 가까운 교차점을 구하고, 빛 쪽으로 가는 광선이 막혔는지 검사합니다. 반사 광선은 최대 깊이를 넘기지 않습니다. 특정 픽셀의 광선 원점과 방향을 출력해 화면의 결과를 수식과 대조할 수도 있습니다.

## 코드 읽는 순서

[Camera.h](src/Core/Camera.h) → [Sphere.h](src/Scene/Sphere.h) → [Renderer.h](src/Core/Renderer.h) → [수학 테스트](tests/test_math.cpp).

## 실행·공개 범위

C++17 컴파일러와 CMake가 필요합니다. 아래 명령으로 빌드와 테스트를 실행할 수 있습니다.

~~~sh
cmake -S . -B build
cmake --build build --config Release
ctest --test-dir build -C Release --output-on-failure
~~~
