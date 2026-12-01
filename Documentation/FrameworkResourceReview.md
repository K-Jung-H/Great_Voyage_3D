# 프레임워크 구조·자원 정리

추가 사용자 지시: 직접 Profiler 확인을 완료했으므로 이번 후속 수정의 테스트는 실행하지 않는다. 카메라 오른쪽 드래그의 세로 이동으로 pitch를 조절한다. 플레이어보다 아래로 내려가지 않고 최소 XZ 거리(초기 2m)를 유지한다. 높이/거리/각도 제한은 Inspector 설정이며 수평 관성·45도 정렬은 유지한다. Water 거리 기반 Mesh LOD는 적용 가능한 후속안이며 아직 구현하지 않았다.

2026-11-26. 사용자가 1-2·1-3 통과를 확인했다. 아래 추가 수정은 별도의 회귀 검증 전이다.

## 적용

- 외부 가시성 컴포넌트 재활성화 시 현재 Zone 즉시 반영. 로더 실패/해제 시 원래 외부 렌더 상태 복구.
- TP 도착점은 Zone 포함 여부 외에 바닥 지지/기울기/정적 지형 capsule 점유를 검사. 캐릭터 상호 밀어내기 규칙은 추가하지 않았다.
- 엔티티 위치 전환을 TryMoveActor로 분리하고 플레이어 입력 잠금·가시성 변경은 TryTransition에서 처리. 선원 경로/Zone ID 저장까지 완료한 것은 아니다.
- Scene 생성 도구에 복사 실패·부분 자산 상태 검사 추가. 부분 자산을 임의 삭제하지 않고 복구 대상을 명시한다.
- 현재 DeckTransitionStage의 Angled Drop Demo, 비활성 Elliptical Hull/기존 Main Camera, 빈 NearbyObjects 제거. 외부 Renderer 참조 재구성. 원본 OceanOnly는 보존.
- 이전 1-2 ZoneStage/ZonePort/ZoneStarboard는 빌드 목록에서 제외하고 회귀 자료로 파일 보존. 현재 Host의 런타임 의존 Scene은 유지.
- 방향 Sprite/Texture 및 기존 BlackMask는 실제 참조가 있으므로 삭제하지 않음. 공통 Host Prefab화는 전체 Scene 참조 이전을 요구하므로 이번 최소 정리에서 수행하지 않았다.

## 셰이더 검토

검토 당시 Mesh는 66,049 vertices/131,072 triangles였다. 이후 현재 호스트에 공간 LOD를 적용하여 16,641 vertices/32,768 triangles로 줄였다([적용 기록](OceanLOD.md)). DwtHeight는 5개 파열당 exemplar 3회+profile 1회를 평가하고 평균 exemplar 1회를 공유한다. vertex/pixel에서 각각 호출되며 depth pass에서도 vertex 변위를 계산한다. 실제 depth pass 실행 여부와 GPU 비용은 이 기록에서 수치로 확정하지 않았다.

InteractionWaves는 최대 접촉 48개+항적 72개를 표본마다 순회한다. 거리 검사가 texture 조회를 줄여도 반복문 자체의 비용은 남는다. Foam/Spray의 추가 샘플, 화면 픽셀 커버리지도 주요 비용 후보다. 아직 어느 항목이 GPU 병목인지 수치로 확정하지 않았다.

현재 Material ReflectionStrength=0인데 환경반사 함수는 매 픽셀 호출 후 0을 곱했다. 강도가 0이면 해당 샘플을 건너뛰는 uniform branch를 추가했다. 출력 보존 목적의 변경이며 성능 개선량은 미측정이다. Shader 오류 여부는 Editor에서 확인한다.

실내의 Ocean Renderer 제외는 draw 비용을 없애지만 DWT compute 높이 질의는 발판 움직임에 필요하여 유지한다. CPU 접촉·항적 이력 또한 외부 복귀 연속성 때문에 유지한다. 이를 무조건 불필요한 작업으로 삭제하지 않는다.

## 다음 측정

동일 해상도·카메라·시간·항적 수를 고정하고 (1) 실외 전체 (2) Ocean draw 제외 (3) foam/spray 제외 (4) 항적 제외를 비교한다. CPU와 GPU 시간을 분리하고 draw/pass 수, GPU frame ms, 접촉 readback 비용을 기록한다. 비교를 위한 임시 설정은 복원한다. 결과에 따라 공간별 항적 후보 제한, geometry LOD, 파열 상수 사전 계산을 검토한다. DWT 알고리즘 교체나 외관 품질 감소는 이번에 시행하지 않았다.

현재 실행 측정 및 새 수정의 Play 회귀는 미실행. 사용자 인계 지침에 따라 별도 승인 후 진행한다.
