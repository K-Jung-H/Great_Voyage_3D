# 갑판 로컬 내비게이션 검증 단계

2026-12-04. 대상 Scene: Assets/Scenes/DeckTransitionStage.unity. 이번 단계는 선원 이동 전의 경로 생성 및 배치 변경 갱신이다.

## 사용법

1. Play 후 갑판에서 F6을 눌러 이동 가능 영역을 표시한다. 청록색 선은 NavMesh 삼각형 경계이며 배치 Cell 표시가 아니다.
2. 바닥 위에 마우스를 두고 숫자 1로 시작점(S), 숫자 2로 목적지(G)를 지정한다. 클릭 선택/가구 배치 입력과 별도다.
3. 녹색 경로는 COMPLETE, 노란 경로는 PARTIAL(목적지 미도달)이다. 시작/끝이 이동 영역 밖이거나 경로가 없으면 상태 텍스트에 이유를 표시한다. 경유지는 숫자로 순서를 표시한다.
4. Tab으로 편집해 가구를 확정 배치·이동·회전·제거하면 CHANGED 상태가 된다. 편집 중 선박/파도/게임 시간은 정지하며 내비게이션은 기존 결과를 유지한다. 경로를 새로 요청하면 갱신이 필요함을 알린다.
5. Tab/Esc/버튼으로 종료할 때 변경이 있으면 정지 상태에서 갑판 NavMesh를 재생성한다. 성공하면 버전이 올라가고 선택한 두 지점의 경로를 다시 계산한 뒤 게임을 재개한다. 실패하면 이전 내비게이션 데이터를 보존하고 편집/정지를 유지한다. 원인을 수정하고 종료를 다시 시도한다.
6. 변경 없는 종료나 같은 Anchor/회전/종류/공간의 재배치는 버전을 올리지 않는다. 내부 공간에는 이번 단계의 내비게이션을 배치하지 않았으며 표시도 갑판에서만 활성화된다.

## 구조

- LocalNavigation은 엔진의 NavMeshBuilder를 사용한다. AI Navigation 패키지나 NavMeshAgent는 추가하지 않았다. NavMesh는 경로 질의 전용이고 실제 이동은 아직 연결하지 않았다.
- 현재 갑판 계층에서 지형 레이어와 장비 레이어의 활성 비Trigger Collider를 수집한다. 다른 Zone, 캐릭터 및 이동하는 시뮬레이션 표시는 제외한다. 가구 Cell은 빌드 소스에 사용하지 않는다.
- Collider 행렬을 Zone 로컬로 변환해 원점의 논리 NavMesh를 만든다. 질의에는 해당 데이터 전용 agentTypeID 필터를 사용한다. 논리 좌표를 실제 물리 월드처럼 취급하지 않으며, 보이는 선과 경유지만 Zone Transform을 따른다. 가구의 ship-local Cell 좌표 계약은 변경하지 않는다.
- 실제 플레이어의 radius/height/maxStep/maxSlope를 읽는다. 장비 Collider 상단은 보행 지지면으로 사용하지 않는다. 실제 Collider 밖의 점유 Cell 부분은 통과 가능하다.
- 확정된 배치 변경은 ShipCellGrid.GeometryChanged로 알린다. 초기 등록/일괄 복원은 전체 변경, 이동은 이전/새 Zone을 무효화한다. 현재는 영역 전체 재생성이므로 세부 bounds 비교 없이 변경 Zone만 기록한다. 향후 부분 갱신이 필요할 때 범위 데이터를 확장한다.
- 편집 종료는 생성 성공 후에만 편집 소유 정지를 해제한다. 복원 등 편집 외 변경도 안전한 갱신 경로를 이용한다. 자료 생성 실패 시 이전 데이터를 보존하고 Dirty 상태에서는 경로 질의를 거부한다.
- 계산은 변경 시 해당 갑판 전체를 동기 재생성한다. 매 프레임 재생성하거나 선박 이동 때문에 재생성하지 않는다. 대형 맵 비동기/부분 갱신 성능은 이번 단계에서 검증하지 않았다.
- NavigationPreview는 개발용 표시/입력이다. 표시 리소스는 런타임에 생성하고 해제한다. 실제 캐릭터·다른 선원 회피·계단/Zone 경로·Steering은 후속 분할이다.

## 검증

Unity 컴파일 통과. 실제 플랫폼 Prefab 복제본으로 Edit Mode 네이티브 NavMesh 검증:

- 일반 바닥의 완전 경로 및 이동 영역 밖 시작점 거부.
- 선박 이동·회전 후 동일 로컬 경로 유지, 기울어진 Collider로 재생성 성공.
- U자형 장애물의 입구를 통한 우회 경유지 생성.
- 몸체보다 좁은 통로 도달 불가, 통로 확장 후 도달 가능.
- Grid와 무관하게 실제 Collider로 길 차단; 점유 Cell보다 작은 Collider 주변의 통행 가능.
- 배치 확정 이벤트, 변경 없는 재배치/갱신 생략, 생성 실패 시 이전 데이터 보존 및 수정 후 재시도.
- 테스트 후 임시 NavMesh 데이터/agent 설정 해제 확인.

인게임 F6 표시/입력·실제 편집 종료 흐름은 사용자 실행 검증 대기다. 경로 생성 통과는 실제 선원 이동까지 통과했다는 뜻이 아니다.

참고 API: https://docs.unity.com/en-us/engine/6000.0/script-reference/unityengine/ai/navmeshbuilder/collectsources 및 buildnavmeshdata.

## 2026-12-04 — S/G 이후 경로 미표시 수정

- 실제 Play Mode에서 NavigationPreview의 NavMeshPath가 null인 상태를 확인했다. Console에 InitializeNavMeshPath는 MonoBehaviour 생성자/필드 초기화에서 호출할 수 없다는 예외와 DrawPath의 NullReferenceException이 기록되어 있었다.
- NavMeshPath 생성을 필드 초기화에서 OnEnable로 이동했다. 이미 NavMesh가 준비된 상태에서 Preview를 다시 활성화하는 경우에도 표시를 재구성한다.
- 기존 Edit Mode 경로 검증은 별도로 생성한 NavMeshPath를 사용해 MonoBehaviour 초기화 오류를 검출하지 못했다.
- 수정 후 실제 Play Mode에서 COMPLETE, 경유점 2개, LineRenderer 정점 2개를 확인했으며 Game 카메라 캡처에서 청록색 이동 영역과 녹색 경로선 표시를 확인했다. 확인 후 Play Mode를 종료했다.
