# CS 수면 캐시 — 첫 적용

2026-12-01 현재 DeckTransitionStage에 적용. DynamicWaveTrains 원본 외관 Material로 복귀했으며 단색 비교 Material은 보존했다.

## 현재 경로

- DwtSurfaceMapCache: 공통 Wave Field당 캐시 하나. Play에서는 최초 소비 시 프레임당 최대 한 번 갱신하고 카메라들이 공유한다.
- BaseWave Dispatch: 기본 DWT 합성을 256×256 텍셀에 수행. RGBAFloat에 높이·분산·복소 swell을 저장한다.
- Interaction Dispatch: 접촉/항적을 별도로 계산한다. 하나의 RGBAFloat Texture2DArray(2 slice)에 높이·wake 높이·거품·항적 흐름 정보를 저장한다. 높이만 남겨 기존 거품의 입력을 잃지 않기 위한 구성이다.
- 별도 Merge 패스 없이 Domain/Vertex 및 Fragment에서 높이를 합산한다. 일반 맵 범위에서는 PS에서 기본 DWT 합성이나 항적 목록 순회를 실행하지 않는다. 기울기는 맵의 인접 높이 샘플로 구한다.
- 선박은 동일 기본파 맵을 읽는다. 기존 자기 항적 제외 정책은 유지한다. 캐시 밖은 기존 위치별 Compute 조회다.
- 두 Dispatch는 동일 큐 순서로 제출한다. 비동기 동시 실행이라고 주장하지 않는다.

## 현재 범위와 제한

맵은 현재 Ocean 표시 중심을 따라가는 160m 정사각형, 해상도 256(0.625m/texel)이다. 월드 좌표에 texel 단위로 정렬한다. 두 맵의 범위는 현재 동일하다. 카메라 근처만 별도 고해상도로 다루는 clipmap 구조는 아직 아니다.

표시 영역 128m는 맵 안에 포함된다. 맵 밖/경계 여유 범위에서는 기존 합성으로 복귀한다. 큰 Ocean, 여러 Ocean이 멀리 떨어진 경우, 맵 이동 경계의 연속성은 후속 검증 대상이다. 범위 밖의 비용까지 제거했다고 볼 수 없다.

현재 텍스처에는 MIP가 없으며 고정 footprint로 기본파를 계산한다. 이전 픽셀 footprint/밴드 LOD와 같은 외형은 보장하지 않는다. 현재 이미지에서 원거리 세부파/반사 aliasing이 남는다. 거품·물보라·반사 계산은 여전히 PS에서 수행한다. Interaction 커널은 텍셀마다 활성 이력을 순회하며 함수 내부의 영향 범위 검사로 걸러낸다. 공간별 목록 구성 최적화는 아직 적용하지 않았다.

## 확인

- 실제 URP 카메라 출력과 Play 수면 렌더 확인.
- Play frame 3004, 시간 17.53초, 항적 59개, Zone Ready, 선박 수면 높이 약 0.175m 및 유효한 기울기 조회.
- 현재 컴파일 실패 없음, Console 오류/경고 0.
- 첫 연결 중 MaterialPropertyBlock 초기화 문제는 지연 생성으로 수정했다.
- 출력: Temp/OceanComputeMapsPlay.png.
- 기존 직접 합성과 수치 오차 정밀 비교, 동일 조건 GPU 시간 A/B, 경계 및 다중 영역 회귀 검증은 미완료다. 최종 최적화 완료 상태가 아닌 첫 적용이다.
