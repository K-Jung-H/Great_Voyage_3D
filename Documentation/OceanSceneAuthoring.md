# Ocean 선택·배치·메시 정리

현재 DeckTransitionStage의 루트 `Ocean`이 실제 표시 영역이다. 묶음 전용 루트를 제거하고 기존 수면 오브젝트를 루트로 옮겼으며 기존 컴포넌트 참조와 월드 위치를 보존했다. Ocean Wave Field는 독립 루트로 유지한다.

현재 배치는 Fixed다. Ocean Transform의 XZ로 월드 표시 영역을 이동한다. Y는 공통 Wave Field의 SeaLevel과 일치해야 하며 회전과 스케일은 기존 제한대로 0/1을 사용한다. 다른 SeaLevel·회전·스케일 지원을 새로 도입하지 않았다.

FollowTarget 모드를 명시적으로 선택하면 기존 스냅 추종을 사용할 수 있다. 해당 모드에서는 LateUpdate가 위치를 덮어쓰므로 Inspector에 이를 안내한다. 표시 영역 이동과 무관하게 파도 위상은 월드 XZ와 공통 시간으로 계산된다.

인스턴싱 영역 전체에 Pickable Gizmo를 추가했다. Scene의 Gizmos를 켜고 얇은 수면 영역 표시를 클릭하면 Ocean을 선택할 수 있다. 선택 시 전체 변위 경계가 표시된다. Frame Selected용 bounds도 전체 영역을 반환한다. 이는 정확한 변형 파도의 삼각형 단위 GPU picking이 아니라 편집용 전체 영역 선택이다. 수동 클릭 확인은 필요하다.

MeshFilter는 현재 렌더링에 사용하는 패치/고정 격자 메시를 반영한다. 개별 타일 GameObject나 Collider를 생성하지 않는다. MeshRenderer는 여전히 Zone의 가시성 제어를 전달하는 adapter이며 실제 드로우는 DwtOceanRegion이 담당한다. MeshRenderer가 비활성인 것은 이 경로의 정상 상태다.

삭제한 미사용 자산:

- DWT/OceanGradedGrid.asset
- DWT/OceanTile8.asset
- DWT/OceanTilePatches8.asset
- Ocean/Meshes/OceanGrid.asset

삭제 전 전체 Scene dependency에서 참조가 없음을 확인했다. 현재 Scene의 과거 GradedGrid 참조는 실제 패치 메시로 교체했다. 과거 LOD 적용 도구 OceanLodSetup 및 8m 비교 자산 생성 도구 OceanTileBenchmark도 제거했다. 측정 보고서는 과거 기록으로 유지한다. DWT/OceanGrid.asset은 OceanOnly·ZoneStage·OceanMovementStage가 실제 참조하므로 보존했다. 기존 초기 Scene 생성기는 해당 초기 Scene 전용이다.

유지하는 현재 메시: OceanTile16(고정 격자 경로), OceanTilePatches16(테셀레이션 경로). 두 개는 서로 다른 렌더링 경로에 필요하다.

검증: 컴파일 성공. 루트 Ocean을 XZ로 임시 이동한 뒤 SnapToTarget 호출에서 Fixed 위치가 유지되고 전체 bounds도 이동함을 확인한 후 원위치 복원/Scene 저장. Play Mode 전체 회귀 및 마우스 클릭 조작은 자동 검증하지 않았다.
