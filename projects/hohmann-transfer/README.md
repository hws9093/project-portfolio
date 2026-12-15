# 지구–화성 호만 전이

Unity · C# · 궤도 시뮬레이션

지구에서 발사할 때 화성이 어디에 있어야 하는지, 발사 시점과 우주선 시점을 바꿔가며 확인하는 시뮬레이션입니다.

## 구현에서 고민한 점

지구와 화성의 현재 위치만 비교하면 우주선이 도착하는 동안 화성이 이동하는 점을 놓칩니다. 두 행성의 위상각이 약 43°대에 들어오는 때 지구 장면에서 발사하고, 우주선 시점에서 화성 접근까지 관찰하도록 구성했습니다.

## 코드 읽는 순서

[DeterministicOrbit.cs](Assets/Scripts/DeterministicOrbit.cs) → [AcademicHohmannRocket.cs](Assets/Scripts/AcademicHohmannRocket.cs).

## 실행·공개 범위

공개본은 코드와 일부 장면입니다. 외부 모델·텍스처는 포함하지 않았고, 화성 착륙이나 실제 임무 계획을 검증한 프로젝트가 아닙니다.
