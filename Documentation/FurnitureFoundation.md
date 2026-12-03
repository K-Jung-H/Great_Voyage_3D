# 가구 식별·선택·복원 기반

2026-12-03. 사용자 합의 구조를 현재 배치 시스템에 적용한 기록이다.

## 소유권과 ID

- FurnitureDefinition의 TypeId: 가구 종류. Inspector의 Type Id를 설정하고 FurnitureCatalog에 등록한다. 기존 furnitureId 자산 데이터는 마이그레이션 속성으로 읽는다.
- FurniturePlacement의 InstanceId: 개별 가구. 신규 인게임 배치에서 GUID를 생성한다. 이동·회전은 유지하고 복원은 저장된 ID를 적용한다. Unity GetInstanceID나 GameObject 이름을 저장 ID로 사용하지 않는다.
- ShipCellGrid의 OwnerId: 배치 공간을 소유하는 선박/맵 인스턴스. 현재 테스트 Scene에 고정 ID를 저장했다. 향후 선박 생성/복원 시스템은 생성 시 새 ID, 복원 시 기존 ID를 제공해야 한다. 여러 선박에 동일한 프리팹 ID를 복제해서 사용하면 안 된다.
- Zone.Id: 해당 소유자 내부의 공간 ID. 기존 Zone 구조를 유지한다.
- Scene에 미리 배치한 가구의 ID는 Scene instance override로 저장한다. 현재 두 초기 가구에 적용했다. 새 초기 가구를 복제할 때에는 별도 ID를 부여해야 한다. 빌드 검증에서 누락/중복을 거부한다. 기존 ID를 임의 재생성하는 자동 import 처리는 없다.

## Catalog와 배치

ShipCellGrid가 Catalog를 참조하며 Q/E 목록도 같은 Catalog를 사용한다. 타입 조회는 Dictionary이며 매 프레임 리소스를 검색하지 않는다. 배치와 초기 등록에서 Definition이 Catalog 항목과 일치하는지 확인한다.

Catalog 검증은 빈/중복 type_id, 누락 Definition/Prefab/Footprint, 빈/중복 Footprint Cell, Footprint에 속하지 않는 CenterCell을 거부한다. 빌드 시에도 실행한다.

점유표 및 instance_id 조회표의 소유자는 ShipCellGrid다. 유효 Cell, 해당 Cell의 Zone, 기존 점유만 배치에 관여한다. 가구 Collider 겹침이나 플레이어 겹침 검사는 없다. Collider는 이동 충돌과 마우스 선택을 담당한다.

## 공통 선택

FurnitureSelection.Pick(ray, distance, visibleZone, grid)는 배치면과 무관하게 가구를 판별한다. RaycastNonAlloc 버퍼는 포화 시 확장한다. 현재 Zone의 앞쪽 지형은 차폐하고 다른 Zone의 Collider는 무시한다. 등록된 가구만 결과로 반환한다.

FurnitureSelection.Select(item), Selected, Changed가 공통 선택 상태/API다. 현재 ShipPlacementMode가 모드별 입력을 전달한다.

- 일반 플레이: 클릭 시 선택 상태 갱신. 빈 곳 클릭 시 해제.
- 편집: 같은 Pick으로 선택 후 기존 집기·회전·제거 처리.
- 배치 후보 Cell은 별도 배치면 교점으로 계산한다.
- Zone 변경/환경 해제/일괄 복원은 선택과 편집 진행 상태를 초기화한다. 제거된 가구의 선택도 해제한다.

UI, 강조 렌더링, 사용 거리, 가구별 사용 명령은 추가하지 않았다. 이후 Changed를 구독하거나 Selected를 읽어 연결한다.

## 저장 경계와 복원

`grid.CaptureLayout()` → `FurnitureLayout` → `JsonUtility.ToJson(layout)`으로 배치 데이터 직렬화가 가능하다. 게임 전체 저장 및 파일 I/O는 별도 책임이다.

레이아웃은 version=1, owner_id, furniture 목록을 갖는다. 각 기록은 instance_id, type_id, zone_id, anchor(Vector3Int), turns(0~3)다. 좌표는 선박 공통 로컬 Cell이고 기울기와 항해 위치에 영향을 받지 않는다.

`ValidateLayout(layout, out error)`는 객체를 생성하지 않고 검증한다. `TryRestoreLayout(layout, out error)`는 Play Mode에서 Grid와 초기 가구 등록이 완료된 이후 호출한다.

1. 버전·owner·전체 ID·Catalog·Zone·Cell·점유를 검증한다.
2. 비활성 임시 부모 아래 객체를 준비한다. 준비 실패는 임시 객체만 폐기한다.
3. 성공 시 기존 선택/편집 상태를 해제하고 기존 가구를 비활성화한다.
4. 새 가구의 Zone 부모, 로컬 포즈, 점유 및 ID 조회표를 적용한다.
5. Zone 가시성을 반영한 새 가구를 활성화하고 기존 객체를 제거한다.

알 수 없는 종류나 변경된 Grid와 맞지 않는 저장 데이터를 자동 삭제/보정하지 않는다. 오류를 반환한다. 빈 furniture 목록은 의도적인 전체 제거로 복원할 수 있다. 프리팹 내부의 개별 기능 상태는 아직 저장하지 않으며, 이후 instance_id에 연결하여 확장한다.

## 검증 상태

- Unity 컴파일 통과.
- Edit Mode 임시 객체 검증: 초기 등록, Catalog, JSON 왕복, invalid type/instance/Cell/Zone/owner/version/점유 거부, 검증의 비파괴성, 자기 점유 허용, ID와 로컬 좌표 유지 통과.
- 일반/편집 선택 전환, 기울어진 플랫폼에서 기존 배치 조작, 실제 런타임 일괄 복원 후 객체 교체·가시성은 사용자 검증 대기.
- 디스크 Save/Load, 슬롯 UI, 가구별 사용 기능의 완료를 의미하지 않는다.

### 2026-12-03 사용자 인수

구조 반영 후 사용자가 테스트 통과를 확인했다. 앞선 사용자 검증 대기 표기는 이 확인으로 갱신한다. 후속 설계에서는 실제 Collider를 통행 기준으로 사용하며, 편집 시 공통 게임 시간 전체 정지와 내비게이션 갱신을 추가한다. 이 후속 기능은 현재 구현에 포함되어 있지 않다.
