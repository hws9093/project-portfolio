# CPU 레이트레이서

픽셀마다 광선을 쏘고 물체와 만나는 지점에서 조명·그림자·반사를 계산하는 렌더러입니다.

## 처음 볼 곳

[src/main.cpp](src/main.cpp)에서 장면과 진입점을 확인한 뒤 [src](src/)의 계산 모듈을 보세요.

## 실행하거나 살펴보는 방법

C++17 컴파일러와 CMake가 필요합니다. 이 폴더에서 cmake -S . -B build, cmake --build build --config Release 순으로 실행합니다.

## 공개 범위

실행 파일과 생성된 이미지는 제외했습니다.
