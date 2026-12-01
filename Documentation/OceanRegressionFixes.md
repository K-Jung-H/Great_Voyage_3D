# 2026-12-01 이동·컬링 회귀 수정

- DeckTransitionStage의 Player terrainMask=0을 Zone geometry 레이어 30으로 복구했다. 신규 Scene 생성 도구에도 명시했다.
- 비동기 Zone 로딩 완료 후 초기 membership 검사 직전에 모든 Zone을 현재 carrier 위치로 Follow하고 Physics.SyncTransforms를 수행한다.
- 선박 조회/접촉 처리에서 컬링용 MaxHeight를 이용한 clamp를 제거했다. Compute가 반환한 수면 높이와 노멀을 소비한다.
- 타일 경계에 겹치는 접촉 및 항적만 변위 경계에 합산한다. 접촉의 전파 반경, 항적의 압력 중심/나이/반경은 Shader와 동일한 식을 사용한다. 기본파는 계속 보수적 Profile 경계를 사용한다.

Play Mode 확인: frame 684에서 Zone Ready, LastError 없음, 입력 enabled. 실제 PlanarActor.Move 호출로 로컬 위치 (0,0,-2.5)에서 약 (-.02,0,-2.2)로 이동, IsMoving=true.

frame 1427, 항적 55개인 동일 카메라/이력에서 기존 전역 경계 반높이 52.253m, 새 타일별 경계 11.032~52.253m. 프러스텀 통과 타일 40→29. 이는 제출 후보 수 개선이며 FPS/GPU 시간 개선의 직접 측정은 아니다. GPU 수면/조회 비례 검사 10,240표본 통과, 두 경로 차이 0.

한계: 기본파 및 겹치는 항적의 경계는 아직 보수적인 진폭 합이다. 타일별 경계 검사 CPU 비용과 GPU 시간의 정밀 비교는 미완료다. Play는 종료하고 자동 tick을 해제했다.