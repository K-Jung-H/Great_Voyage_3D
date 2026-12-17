# 공간 Grid 제작과 인게임 편집

기준일: 2026-12-16.

## 제작 시 정의

- 각 공간 Prefab의 PlatformGridDefinition에 Region ID, 정수 minimum, size를 작성한다. 컴포넌트 하나에 여러 영역을 넣을 수 있고 같은 공간에 여러 컴포넌트를 둘 수도 있다.
- OnValidate가 영역별 후보 Cell을 작성한다. GetPlaceableCells가 계단 등 ZonePortal의 활성화 범위에 겹치는 Cell을 제외한다. 회전한 범위는 공간 축에 맞춘 외접 상자로 보수적으로 처리한다. 제작 미리보기·빌드 검사·실행 시 격자 구성에 같은 기준을 쓴다. 인게임에서 Grid 위치나 형태를 편집하지 않는다.
- 지정 영역만 배치 Grid다. 떨어진 여러 영역 사이를 Cell로 채우지 않으며 일반 바닥 이동과 Grid 범위는 별개다.
- ShipCellGrid는 선박 공통 원점·XYZ축·CellSize를 사용한다. 각 공간의 LocalOrigin 오프셋을 정수 Cell로 변환하여 합친다. 공간 원점은 CellSize에 정렬되어야 한다.
- 현재 예제는 CellSize=0.5, 갑판·2층·3층 원점 Y는 각각 0, -5, -10이다. 선내 중앙 aisle 영역에는 통로를 가로질러 가구를 배치할 수 있다. 수치는 현재 자산 설정이며 모든 선박의 고정 규칙이 아니다.

## 가구 제작

가구는 독립 Prefab이며 FurnitureFootprint에 상대 점유 Cell과 CenterCell을 작성한다. CenterCell은 점유 Cell에 포함되어야 한다. 실제 Collider는 이동 충돌·마우스 선택에 사용하며 Cell 부피와 달라도 된다. FurnitureDefinition은 type_id와 Prefab을 연결하고 FurnitureCatalog에 등록한다.

회전은 선박 로컬 Y축의 90도 단위이며 CenterCell을 기준으로 한다. 유효 Cell·소속 공간·다른 가구 점유를 검사하고 같은 공간의 플레이어·선원 캡슐과 겹치는 배치는 거부한다. 가구 Collider끼리의 겹침은 허용한다. 가구 형상은 현재 수직 BoxCollider 조합을 지원한다. 가구를 실제 Collider 기준으로 통행 장애물로 사용하는 것과 배치 허용 여부를 혼동하지 않는다.

## 인게임 조작

Sailing에서 Tab 또는 Ship edit 버튼으로 진입/종료하고 Esc로 종료한다. Q/E는 Catalog 가구 선택, R은 회전, 클릭은 배치/기존 가구 집기, Delete는 선택 대상 제거다. 일반 플레이와 편집은 FurnitureSelection의 같은 선택 판별을 사용한다.

편집 진입은 **게임 시간 전체 정지**다. 카메라·UI·배치 Preview는 계속 동작한다. 현재 공간과 플레이어 높이의 유효 Cell만 격자로 표시한다. PlacementPreviewView가 표시 객체·메시를 생성/해제하며 매 프레임 전체 Grid 메시를 재생성하지 않는다.

종료 시 PlacementSession이 해당 선박의 Dirty인 공간 Nav를 갱신하고 자신이 소유한 정지 요청을 해제한다. 변경 없음은 갱신 생략, 실패는 안전한 정지 유지, 다른 정지 요청이 남아 있으면 게임은 재개하지 않는다. 현재 갑판·하부를 포함해 ShipInstance가 생성한 모든 공간을 대상으로 한다.

식별자·선택·복원 계약은 [가구 기반](FurnitureFoundation.md), 공간 연결은 [선박 제작](ShipDefinitionAuthoring.md)을 따른다.
