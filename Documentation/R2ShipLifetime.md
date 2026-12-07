# R2-1 선박 공간 수명과 플레이어 연결 분리

2026-12-08. R2의 첫 분할 구현 및 에이전트 검증 완료. 사용자 조작 인수와 R4 통합 빌드 검증은 별도다.

## 구조

- ShipInstance: 선박별 ShipSpaceRuntime 소유, 정의 검증, 공간 생성·연결, 가구 초기 등록, carrier 좌표 동기화, 해제/재시도 담당. 플레이어·카메라·입력 참조가 없다. 기존 ShipSpaceRuntime을 재사용한다.
- ZoneSceneLoader: 기존 직렬화 컴포넌트 식별자를 유지하되 역할은 로컬 플레이어 공간 연결로 축소. ShipInstance를 명시적으로 참조하고, 현재 공간·포탈 입력 연결·가시성·입력 복구를 관리한다. 공간 생성/해제와 Grid 등록은 소유하지 않는다.
- ZonePortal: 연결 해제를 명시하는 Unbind 추가. 플레이어 연결을 비활성화해도 선박 내부의 통로 목적지 해석과 공간은 유지한다.
- 공통 도착 검사는 ShipInstance.TryMoveActor로 이동. 플레이어 입력 잠금·현재 공간 변경은 ZoneSceneLoader.TryTransition에서 처리한다. 기존 Collider 기반 도착 검사는 유지했다.
- ShipCellGrid.ReleaseSpaces: 가구 등록뿐 아니라 loadedZones/cellZones/cells/regions를 해제한다. 실패 시에도 인덱스 정리를 수행한다.

현재 씬의 Wave Driven Platform에 ShipInstance를 추가하고 기존 carrier/definition/grid 참조를 이전했다. ZoneSceneLoader의 중복 carrier/definition 필드는 제거하고 ship 참조를 저장했다. 전체 항해 계층 재구성이나 이름 변경은 R3에서 진행한다.

## 수명 및 실패 계약

1. 선박은 이전 공간의 비동기 unload 완료를 기다린다.
2. 정의와 carrier를 검증하고 물리 동기화 소유권을 확보한다.
3. 공간 생성/통로 연결/좌표 발행/가구 등록 이후 Ready를 공개한다.
4. 플레이어 연결은 선박 준비 이벤트를 받아 별도로 초기화한다. 연결 실패는 선박을 해제하지 않는다.
5. 플레이어 연결 비활성화는 입력·표시·포탈 입력 연결만 해제한다.
6. 선박 비활성화/초기화 실패는 등록 상태와 물리 동기화 소유권을 정리하고 자신이 만든 공간을 unload한다.

선박 미연결/플레이어 누락 오류는 조작 연결의 오류다. 플레이어 없는 다른 선박의 생성 자체는 허용한다. 현재 Grid 좌표는 carrier와 같은 Transform이어야 한다는 기존 계약을 명시적으로 검사한다. 이 좌표 계약의 확장은 R2-2/3이다.

## 검증 중 확인한 별도 설정 문제

현재 씬의 플레이어 terrainMask가 0으로 저장되어 있었다. 같은 위치의 Floor 레이어 직접 Raycast는 성공하고 플레이어의 바닥 검사만 실패했다. 마지막 커밋의 설정인 1 << 30(1073741824)으로 복원했다. 이 값이 언제 0으로 바뀌었는지는 확정하지 않는다. 이동/포탈 정책 변경으로 우회하지 않았다.

## 검증 결과

- 컴파일 성공, 현재 씬 및 Gameplay Prefab Missing Script 0개, 종료 후 dirty=false.
- 초기 시작: 선박/플레이어 연결 Ready, 공간 2개, 초기 가구 2개.
- 플레이어 연결 비활성화/재활성화: 기존 공간 Scene handle과 가구 유지, 연결 복구.
- 플레이어·입력 없는 독립 선박: 공간 2개 생성. 다른 배와 공간 인스턴스 공유 없음.
- 선박 비활성화: 공간/Cell/가구 등록 제거. 재활성화 후 현재 씬+공간 2개로 복구, 중복 없음.
- 갑판→실내→갑판 API 전환 및 선박 재생성 이후 전환 성공.
- 공간 생성 후 가구 Catalog를 의도적으로 누락시킨 실패: 공간/인덱스 잔여 없음. Catalog 연결 후 Retry 성공, 가구 2개 등록.
- 독립 검사 선박 제거 후 선박 1개/전체 씬 3개로 복귀.
- ShipDefinitionChecks, FurnitureStructureValidation, LocalNavigationValidation 통과.
- Console에는 의도한 실패 주입의 “Valid furniture catalog is required.” 1건이 기록됨. 관찰 기간의 비의도 오류는 없었다.

검사는 런타임 API와 데이터 상태를 대상으로 했다. 키보드 이동/실제 Trigger 조작, 전체 편집 UI 및 Ocean 성능 재측정, Player 빌드는 수행하지 않았다. 사용자는 이동·층 전환·편집 진입/종료를 확인하면 된다.

## 다음

R2-2: 캐릭터의 이동 프레임/소속 공간을 명시하고 Transform.parent 의존과 선박 이동 의도를 정리한다. ShipZoneSceneView의 기존 미리보기와 Ocean legacy 어댑터는 아직 남으며 R2/R3 미결 항목으로 유지한다. R2 전체 완료나 R3/R4 완료로 간주하지 않는다. 커밋/푸시하지 않았다.