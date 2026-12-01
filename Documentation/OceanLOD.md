# Ocean 공간 LOD

후속 변경: 현재 DeckTransitionStage는 [타일 인스턴싱](OceanInstancing.md) 분할 구현으로 전환했다. 아래 graded grid는 보존된 복구 경로의 기록이며 현재 활성 인스턴싱 메시의 사양이 아니다.

카메라 높이 드래그 동작은 사용자 테스트 통과. 이후 요청에 따라 DeckTransitionStage 수면에 공간 기반 geometry LOD를 적용했다.

## 적용 구조

- 기존 OceanGrid.asset과 원본 OceanOnly는 보존한다. 현재 호스트의 MeshFilter만 OceanGradedGrid.asset을 사용한다.
- 수면 범위 128 × 128m, 변위용 bounds 높이 32m는 유지한다.
- 중앙 32 × 32m는 기존 0.5m 격자다. 바깥은 각 축의 간격이 점진적으로 증가하여 가장자리에서 2.5m가 된다.
- 정점 66,049 → 16,641, 삼각형 131,072 → 32,768. 삼각형 수 75% 감소이며 GPU 시간 75% 감소를 의미하지 않는다.
- 하나의 연결된 격자이므로 별도 패치 접합이나 거리별 메시 교체가 없다. LODGroup 또는 카메라 거리별 단계 전환 방식은 아니다. 기존 선박 추종 Ocean 창을 중심으로 밀도를 배치한다.
- UV2에 각 축 격자 간격을 저장하고 vertex DWT 필터링에 사용한다. 원래 메시의 UV2가 없으면 기존 material MeshSpacing을 사용한다. Forward와 Depth의 변위에 같은 경로를 사용한다.
- 계산용 MeshSpacing, 수면 높이 조회, 선박 상호작용, DWT 시간, 실내 렌더링 제외 로직은 유지한다. 먼 수면의 시각적 변위는 거친 격자에 맞게 필터링되므로 세밀한 높이 조회와 완전히 같지 않다.

## 범위와 후속 확인

메시는 Editor에서 한 번 생성·저장하며 매 프레임 재생성하지 않는다. 기존 Ocean 창의 4m 단위 추종 방식은 유지하므로 창 이동 시 바깥 격자의 표본 위치가 바뀐다. 외곽 파도 변화의 시각적 허용 여부는 아직 실행 확인하지 않았다. 먼 곳의 다른 선박까지 고밀도 영역을 제공하는 구조는 아니다.

이번 변경은 정점 처리량을 줄인다. fragment DWT, 거품, 항적 순회 및 화면 픽셀 수는 줄이지 않는다. 사용자 요청에 따라 Play 테스트와 성능 재측정은 하지 않았다. Editor에서 코드 반영 및 메시 생성·씬 저장을 완료했다.

재생성: 저장된 DeckTransitionStage를 편집 모드에서 열고 `Great Voyage/Ocean/Apply spatial LOD to current stage` 실행. 복원: 수면 MeshFilter에 기존 `Assets/Ocean/DWT/OceanGrid.asset` 지정. 기존 원본 메시와 .5m 수면 조회는 변경하지 않는다.
