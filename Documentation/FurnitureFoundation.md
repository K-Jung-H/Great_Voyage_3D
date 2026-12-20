# 가구 식별·선택·복원 기반

기준일: 2026-12-13.

## 상태와 객체의 책임

ShipCellGrid가 확정 변경의 진입점이다. FurnitureState는 불변 배치 Entry 및 ID/점유 인덱스를, FurnitureObjects는 실제 Prefab 인스턴스·로컬 포즈·가시성·해제를 관리한다. ShipGridTopology는 유효 Cell과 공간 소속을 관리한다. 입력은 배치 객체나 ID를 직접 생성하지 않는다.

- type_id: FurnitureDefinition에 정의한 종류 ID. Catalog에 중복 없이 등록한다.
- instance_id: 개별 가구 ID. 신규 배치와 ID 없는 초기 가구 등록 시 생성하며 이동·회전·복원에서는 유지한다.
- owner_id: 선박/맵 인스턴스 ID. 생성 시 고유하게 제공하고 복원 시 유지한다. Prefab 복제로 같은 ID를 재사용하면 안 된다.
- zone_id: 해당 소유자 내부 공간 ID. Unity 객체 ID나 오브젝트 이름을 저장 식별자로 사용하지 않는다.

현재 공간 Prefab의 초기 가구 ID는 비어 있으며 런타임 등록에서 생성한다. 초기 가구 모두에 Scene override ID가 저장되어 있다는 과거 설명은 적용하지 않는다.

## 선택과 배치

R6-2부터 물리 Collider가 없는 가구는 등록 시 Renderer를 참조하고 포인터 선택 시 각 로컬 Bounds와 광선의 교점을 기존 지형·가구의 최근접 거리와 비교한다. 작업 Trigger 자체는 선택하지 않는다. 낚시터의 작업 위치는 Prefab의 FurnitureFootprint에 등록하며 앵커는 Trigger가 있으면 그 안에 배치한다. 작업 시작은 실제 몸체 중첩과 지정 위치·방향을 다시 검사한다.

R5 기준 FurnitureSelection.Pick은 현재 공간의 Collider와 등록 가구를 판별하고 지형 차폐를 처리한다. Select/Selected/Changed가 일반 플레이와 편집의 공통 선택 상태다. 배치 후보는 별도로 배치면 교점에서 Cell로 계산한다. [R6 설계](Design/TechnicalDesign.md#r6-design)에서는 편집 선택을 유지하고 일반 플레이의 상호작용 후보와 강조를 분리한다.

유효 Cell·소속 공간·다른 가구의 점유가 배치 조건이다. 이동 시 자기 점유는 제외한다. 가구끼리의 형상 겹침만으로 거절하지 않는다. 설치·이동·회전 시 현재 카탈로그의 수직 BoxCollider 각각을 Cell 크기와 회전에 맞추고 같은 공간의 플레이어·선원 CapsuleCollider와 중첩되면 ActorOverlap으로 거절한다. 캐릭터는 Cell을 점유하지 않는다. 공간 변경·해제·복원·가구 제거 시 관련 선택과 편집 상태를 정리한다.

## 제작 데이터 검사

`Great Voyage/Furniture/Validate Placement Data`는 [SailingShip](../Assets/Gameplay/Ships/SailingShip.prefab)의 실제 선박 정의와 카탈로그를 사용한다. 임시 편집 씬에서 공간과 초기 가구를 등록하고 JSON 왕복, 잘못된 배치 거부, 자기 점유, ID와 로컬 좌표 보존을 확인한 뒤 사본을 해제한다. 최소 두 공간의 초기 가구는 이 메뉴의 검사 데이터 조건이다.

빌드 시 [FurnitureBuildValidation](../Assets/Editor/FurnitureBuildValidation.cs)이 카탈로그, 씬 소유자 ID, 선박별 이동 규격과 격자·경로 참조, 공간 정렬과 초기 가구 점유를 검사한다. 씬에서 지정하는 파도 연결과 소유자 ID는 씬 인스턴스에서 검사한다.

## 저장 및 복원 API

가구 배치만 다룰 때는 아래 Grid API를 사용한다. 재고까지 함께 되돌리려면 ShipInstance의 `CaptureInventory()`와 `TryRestoreInventory(snapshot, out error)`를 사용한다. [기술 설계 10.3절](Design/TechnicalDesign.md#r7-restore)의 통합 스냅샷은 배치 v2를 포함한다. 배치만 복원할 때는 같은 ID·종류의 상자에 현재 재고를 유지하고 물품이 든 상자가 사라지는 교체를 거부한다.

`CaptureLayout()`은 version=2의 FurnitureLayout을 반환한다. owner_id와 각 가구의 instance_id/type_id/zone_id/anchor/turns를 저장한다. anchor는 선박 공통 로컬 정수 Cell, turns는 0~3이다. 기능성 가구는 HP·기능 정지·수리 요청·소수점 회복량·작업 진척·배정도 보존한다. version=1은 배치만 복원하고 가구 상태를 초기화한다. 파일 저장과 슬롯 UI는 후속 범위다.

`ValidateLayout`은 객체 생성 없이 전체 목록을 검사한다. `TryRestoreLayout`은 Play Mode에서 공간·초기 가구 준비 후 사용한다. 전체 검증 및 비활성 후보 객체 준비를 마친 뒤 상태와 객체를 교체하고 기존 객체를 해제한다. 실패 시 기존 배치를 유지하며 모르는 종류나 잘못된 Cell을 임의 삭제/보정하지 않는다. 빈 목록은 전체 제거를 뜻한다.

[기술 설계 3.7절](Design/TechnicalDesign.md)에 따라 확정 변경은 영향 공간과 변경 종류만 전달한다. 재배치 시 이전·이후 공간을 모두 포함한다. 변경 전후 Collider 범위는 기록하지 않는다. 실제 Collider와 FurnitureLayout은 유지한다. Preview·거부·변경 없는 요청은 실제 지형 변경으로 취급하지 않는다. 편집 시간 및 Nav 갱신은 PlacementSession이 조정한다. 이후 가구 사용 UI와 기능 상태는 instance_id에 연결하여 확장할 수 있으나 현재 구현됐다는 뜻은 아니다.
