# R2-1 재검토 및 R2-2A 명시적 이동 공간

2026-12-08. R2-2를 분할하여 캐릭터의 공간 좌표·충돌 범위를 먼저 구현했다. 선박 주행 의도/수면 자세 분리는 후속 R2-2B이며 R2-2 전체 완료가 아니다.

## R2-1 재검토

초기화, 입력 연결, 해제, 실패 복구 코드를 재검토하고 시작/플레이어 연결 비활성화·재활성화/선박 재생성을 다시 확인했다. 종료 로그에서 Unity가 공간 객체를 먼저 파괴한 경우 ZoneSceneLoader.Detach가 파괴된 SimulationZone에 접근하는 문제가 발견되어 null 검사를 추가했다. 수정 후 Play 종료에서 같은 오류가 재발하지 않았다. Player 연결에 PlanarActor가 없으면 명확하게 실패하도록 검증도 보완했다.

## R2-2A 구현

- PlanarActor는 CurrentSpace, 공간 로컬 위치와 방향을 보관한다. Up은 transform.parent가 아니라 명시적으로 연결한 SimulationZone의 축이다.
- ShipInstance가 공간 좌표를 발행한 뒤 PlanarActor가 해당 로컬 위치를 월드에 반영하고, 그 뒤 입력이 이동 의도를 전달한다. 부모 계층은 소속 공간의 근거가 아니다.
- 이동과 Teleport 후 로컬 위치를 갱신한다. 연결된 공간이 해제되면 새 연결 전까지 이동을 거부한다.
- 초기 연결/공간 전환에서 명시적으로 BindSpace를 수행한다. TryGetArrival의 목적지 공간 인자는 검사할 좌표축과 Collider 범위를 지정하며 검증 실패 시 기존 소속을 변경하지 않는다.
- ActorSurfaceQueries는 해당 SimulationZone의 Collider만 지원면·장애물로 인정한다. 다른 배나 다른 층의 Collider는 제외한다. 연결하지 않은 일반 영역은 SimulationZone에 속하지 않는 Collider를 사용한다.
- NonAlloc 버퍼를 재사용하며 32개 버퍼가 가득 찬 경우 전체 질의로 다시 검사하여 결과 누락을 방지한다. 밀집 환경 비용은 측정하지 않았으며 성능 개선을 주장하지 않는다.
- 카메라 입력의 월드 고정 8방향 매핑, 이동 속도, 슬라이드, 높이·반경·단차 규격은 유지했다. 물리 질의에는 월드 좌표가 필요하지만 캐릭터 추종 상태는 공간 로컬 좌표다. 가구/Grid 좌표 체계는 변경하지 않았다.
- PlanarActor 관련 서식을 정리하고 테스트는 Editor 전용 MovementFrameValidation으로 보존했다.

## 검증

- MovementFrameValidation: 서로 다른 기울기의 공간, 임의 부모 Transform, 로컬 추종, 다른 공간의 가까운 바닥/장애물 배제, 32개 초과 질의 버퍼, 자기 공간 장애물 차단, 평면 이동, 영역 밖 도착 거부, 목적지 축 사용, 검증 중 소속 보존, 해제된 공간 이동 거부 통과.
- LocalNavigationValidation 및 FurnitureStructureValidation 통과.
- 실제 씬: 초기 공간 바인딩, 플레이어를 부모에서 분리한 상태의 선박 추종(관측 오차 0), 갑판↔실내 전환, 선박 재생성 후 소속 재연결 통과.
- 최종 컴파일 성공, 현재 씬 Missing Script 0, Edit Mode 복귀 및 dirty=false.
- 검사 도구 초안의 Edit Mode SendMessage(Update)는 Unity assert를 유발해 명시적 reflection 호출로 수정했다. 원거리 좌표의 부동소수점 오차를 고려해 위치 검사 허용 오차를 1mm로 정했다. 게임 로직의 허용 오차를 변경한 것이 아니다.
- 실제 키보드/마우스 조작, 경계·벽 슬라이드 체감, 전체 편집 UI, 실제 빌드 및 성능 측정은 사용자 인수/R4에 남는다.

## 다음 작업과 남은 계약

R2-2B에서 OceanMovingPlatform의 개발용 자동 주행과 수면 자세 반응을 분리한다. 새 선박 조종 규칙을 임의로 구현하지 않으며 기존 주행 조건은 명시적인 입력/검증 구성으로 옮길 범위를 검토한다. 현재 씬의 Player 부모 계층은 저장 상태에서 유지했고, 실제 계층 정리는 R3에서 한다. R2-3 Grid 상태 책임 재편은 아직 착수하지 않았다. 커밋/푸시는 하지 않았다.