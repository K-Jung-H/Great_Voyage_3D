현재 높이 계산은 [평균 파고 구조](OceanAverageWaveHeight.md)로 대체되었다. 아래 포화 함수 설명은 이전 구현 기록이다.

# 수면 재질과 실제 파고 조절 — 2026-11-30

## 확인된 문제

- 기존 Max Height는 합성된 파고를 clamp하는 상한이었다. 실제 원본 Material 값이 15.6이어도 기존 파도를 키우지 않았다. 사용자는 실제 파고도 함께 조절하는 동작을 확정했다.
- 선택된 OceanTessellation.mat은 매번 원본 속성으로 덮어쓰는 렌더 템플릿이었다. 독립 Material 파일과 편집 UI를 남겨두고 안내만 붙인 이전 해결은 부족했다.

## 현재 편집 기준

`Assets/Ocean/DWT/DynamicWaveTrains.mat` 하나에서 Max Height와 Water body 색상 등 수면 외관을 편집한다. Ocean의 MeshRenderer와 Wave Field가 동일한 Material을 참조한다. Unity 기본 MaterialEditor를 사용한다. 전체 Material을 대상으로 등록했던 OceanMaterialEditor는 제거했다.

OceanInstancing.mat / OceanTessellation.mat 독립 파일을 제거하고, 빌드에 필요한 두 인스턴싱 Material을 원본 Material 내부의 숨겨진 읽기 전용 sub-asset으로 통합했다. Scene 참조도 교체했다. 이들은 셰이더/인스턴싱 변형의 빌드 보존용이며 외관 설정의 원본이 아니다. 런타임 품질별 Material은 기존처럼 숨겨진 임시 객체로 생성되고 해제된다. 설정 도구도 독립 템플릿을 다시 만들지 않는다. 삭제 전 파일은 Temp/OceanAuthoringBackup에 보존했다.

## 높이 계산

공통 `DwtScaleHeight`는 합성 높이 h에 대해 u=h/2, 최종 높이=MaxHeight × u/sqrt(1+u²)를 사용한다. 2m는 기존 합성 크기를 위한 고정 기준이다. 기존 HeightScale은 숨겨진 합성 호환값이다.

- 같은 위치/시간에서 Max Height를 두 배로 하면 높이도 두 배가 된다.
- 0이면 기하학적 수면 변위와 선박 질의 높이는 0이다. 거품 표현까지 제거하는 설정은 아니다.
- 부드러운 포화 함수를 사용하므로 단순 clamp처럼 봉우리와 골을 평평하게 자르지 않는다. 기존 clamp 파형과 완전히 같은 외형은 아니다.
- 항상 ±Max Height 안에 있고 컬링 범위도 동일하다. 현재 화면의 최고 파도가 언제나 정확히 Max Height에 도달한다는 뜻은 아니다.
- 고정 격자, 테셀레이션 Forward/Depth, 픽셀 노멀, Compute 수면 조회에 같은 변환을 사용한다. 픽셀 LOD별 세부파 생략과 선박의 자기 항적 제외 정책은 유지한다.
- 비동기 조회에는 기존 지연이 있다. 변경 즉시 모든 이전 조회 결과를 다시 계산하는 방식은 아니다.

## 검증

`OceanHeightScaleValidation.Run`: 실제 GPU 수면 함수와 선박 Compute 커널에 1,024개 위치 × Max Height 0/1/2/6/15.6을 적용했다. 총 10,240 표본, 비례 오차 최대 0.000001462495m, 두 경로 차이 0m, 범위 초과 없음. 이 대조는 자기 항적을 제외한 동일 입력 조건이다.

실제 URP 카메라 출력에서 원본 Material의 색상만 빨강/초록으로 변경해 결과를 확인했다. `Temp/OceanMaterialCheck/red.png`, `green.png`. 확인 후 사용자 설정 Max Height 15.6과 기존 파란색을 복원했고 임시 카메라를 제거했다.

이 작업에서는 게임 전체 성능 재측정이나 Player 빌드를 진행하지 않았다. 빌드용 Material 참조는 유지했지만 실제 빌드 검증과 사용자의 시각적 재확인은 별도다. 이전 OceanMaxHeight 문서의 clamp 검증/성능 수치는 과거 구현에 대한 기록이다.
