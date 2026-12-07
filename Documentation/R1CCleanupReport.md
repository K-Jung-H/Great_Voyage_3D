# R1-C 잔여 진단·테스트 의존 정리

2026-12-07. R1 내부 정리 단위이며 R2/R3 완료를 의미하지 않는다.

## 적용

- 현재 씬의 NavigationPreview 컴포넌트와 전용 Navigation Status UI 제거. LocalNavigation은 유지했다. 진단 코드는 GUID를 유지하여 Assets/Editor/Diagnostics로 이동해 일반 Player 어셈블리에서 제외했다. 일반 실행의 F6/S/G 경로 진단은 이제 나타나지 않는다. 코드는 명시적 Configure를 통해 개발 검증에 재사용할 수 있으나 자동 장착 도구는 추가하지 않았다.
- 배치되지 않는 ZoneSimulationMarker와 SimulationZone/LocalNavigation의 테스트 타입 참조 제거. 비가시 시뮬레이션을 정지하는 코드는 추가하지 않았다.
- 코드 소비자가 없는 FurnitureInstance 제거. CrateFurniture/LFurniture 원본 Prefab에서 컴포넌트를 제거했고 공간 Prefab의 중첩 인스턴스도 이를 반영한다. 배치 가구의 FurniturePlacement.Definition과 기존 definition 일치를 확인했다. type_id/instance_id/배치 정보는 변경하지 않았다.
- C# 및 직렬화 호출 검색에서 소비자가 없는 FurnitureDefinition.GetBoxes, ShipCellGrid.EditBox, SimulationZone.VisibilitySnapshot/CaptureVisibility/RestoreVisibility 제거.
- 평균 파고 배율을 고정 절대 높이와 혼동하는 OceanBoundsValidation.RunLimits 및 전용 Suite 제거. Run의 실제 GPU 변위 경계 검사는 보존했다. 새 성능·파고 규칙을 정하지 않았다.

## 검사

- 컴파일 통과, Console 오류/경고 0개.
- 현재 씬 및 Gameplay Prefab의 Missing Script 0개.
- ShipDefinitionChecks 통과.
- FurnitureStructureValidation: 초기 가구 등록, JSON 왕복, 잘못된 type/ID/Cell/Zone/owner/version/점유 거부, 상태 보존, instance_id 및 로컬 좌표 유지 통과.
- LocalNavigationValidation: 기울어진 좌표계, U자 우회, 좁은/열린 통로, Collider/Cell 구분, 편집 변경 이벤트, 무변경 생략, 실패 시 기존 데이터 보존 및 재시도 검사 통과.
- Play Mode: 로더 Ready/오류 없음, 가구 2개 등록, LocalNavigation.Ready=true, NavigationPreview 인스턴스 0개. 종료 후 Edit Mode 복귀.
- 실제 Player 빌드, 모든 조작·포탈 전환 회귀, Ocean 성능 측정은 미실시. 이번 작업에서 Ocean 알고리즘/재질/파형 자원은 변경하지 않았다.

## R1 종료 판정 전 남은 항목

R1 전체 완료는 아직 선언하지 않는다. 감사 목록과 현재 파일을 마지막으로 대조하여 잔여 항목을 종료 목록에 명시해야 한다. 기능 대체 없이는 제거할 수 없는 ShipZoneSceneView(현재 공간 편집 표시), OceanMovingPlatform(수면 자세와 개발용 이동 혼합), 공간/가구의 legacy API·직렬화 fallback은 R2/R3 대체 작업의 소유자·검증 기준으로 명시한다. 이들을 미참조 자원처럼 삭제하지 않는다.

다음 작업은 R1 종료 대조와 대체 필요 항목 확정이다. R2는 그 결과를 기준으로 선박·공간 수명부터 진행한다. 커밋/푸시하지 않았다.