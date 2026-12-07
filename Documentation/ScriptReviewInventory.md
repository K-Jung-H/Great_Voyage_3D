# R0 스크립트 전수 검토 판정

2026-12-07. Assets의 C# 73개 정적 코드 검토 완료. 런타임/빌드 회귀 통과를 뜻하지 않는다. 호출 근거 열은 파일명과 같은 타입 이름의 어휘 참조이며 완전한 C# 호출 그래프가 아니다. Unity 이벤트/직렬화 참조는 별도 TSV를 함께 본다. 제거 판정은 R1의 의존 제거·검증 후 실행한다.

| 파일 | 처리 판정 | 책임 | 근거 및 조치 | 코드 참조 파일 |
|---|---|---|---|---|
| Assets/Editor/DeckTransitionSetup.cs | 제거 | 구형 층 전환 씬 설치 | ZoneStage 복사와 구형 공간 Scene 생성; 현 포탈 필드도 설정하지 않음 |  |
| Assets/Editor/DwtOceanSetup.cs | 분리 후 제거 | 초기 Ocean 설치와 데이터 검사 | MaterialPath/ValidateData를 생성기·검증기가 사용하므로 먼저 이관 | DwtSprayExemplar, DwtValidation, DwtWakeKernel |
| Assets/Editor/DwtSprayExemplar.cs | 수정·보존 | 위상 및 Spray 원본 생성 | 활성 자산 재생성 필요; DwtOceanSetup 상수 의존 해소 | DwtOceanSetup |
| Assets/Editor/DwtValidation.cs | 테스트 분리 | GPU 파형 불변식 검사 | DwtOceanSetup 검사/경로 의존 이관; 실제 캐시 경로 검사는 별도 |  |
| Assets/Editor/DwtWakeKernel.cs | 수정·보존 | 항적 impulse 텍스처 생성 | Bessel 적분 원본 유지; 설치 도구 상수 의존 제거 | DwtOceanSetup |
| Assets/Editor/FrameworkCleanup.cs | 제거 | 과거 이름 기반 객체 삭제 | 현재 항해 구성에서 다시 실행할 정상 제작 절차가 아님 | DeckTransitionSetup |
| Assets/Editor/FurnitureStructureSetup.cs | 분리 후 제거 | 빌드 검증과 일회성 가구 이전 | 빌드 검증 보존; Apply와 구형 Scene 경로 제거; 동적 공간 Prefab 검증 보완 |  |
| Assets/Editor/FurnitureStructureValidation.cs | 테스트 분리 | Catalog/배치/복원 데이터 검사 | 불변식 유지; 실제 TryRestoreLayout 성공/실패 실행 검증 추가 필요 |  |
| Assets/Editor/LocalNavigationValidation.cs | 테스트 분리 | 로컬 NavMesh·충돌 회귀 검사 | U자/기울기/실패 보존 유지; 현재 콘텐츠 경로 의존 제거 |  |
| Assets/Editor/MovementStageSetup.cs | 분리 후 제거 | 단일 이동 테스트 씬 제작 | 방향 Sprite 생성 원본 필요 시 독립 보존; 테스트 씬 설치 제거 | OceanMovementSetup |
| Assets/Editor/NavigationStageSetup.cs | 제거 | 갑판 전용 Nav·진단 UI 설치 | deck 및 테스트 Scene 하드코딩; 실제 구성으로 대체 |  |
| Assets/Editor/OceanAuthoringFixSetup.cs | 제거 | Ocean 참조 일회성 보정 | 현재 구조 이전 완료 후 반복 실행 기능 불필요 |  |
| Assets/Editor/OceanBoundsValidation.cs | 수정·테스트 분리 | 변위 경계 GPU 검사 | RunLimits가 여전히 경계==heightScale*2 검사; 현재 배율 모델과 충돌 |  |
| Assets/Editor/OceanGeometryBoundsWatcher.cs | 보존 | 메시 변경 시 경계 무효화 | Editor projectChanged 이벤트이며 프레임 연산 아님 |  |
| Assets/Editor/OceanHeightScaleValidation.cs | 테스트 분리 | 높이 배율·질의 일치 검사 | 1024점 비례 검사 보존; 캐시 활성 경로 추가 필요 |  |
| Assets/Editor/OceanInspectors.cs | 축소·수정 | Ocean 사용자 정의 Inspector | 선택/중첩 Inspector/진단 버튼 정리; 영역 프레이밍 등 필요한 제작 기능 보존 |  |
| Assets/Editor/OceanMaterialRefresh.cs | 수정·보존 | 재질 반영 및 파형 최대치 메타데이터 | 컬링 bound가 Peak에 의존; 무조건 삭제 금지; 열린 Field 검색/빌드 전 검증 보완 |  |
| Assets/Editor/OceanMovementSetup.cs | 제거 | OceanOnly와 MovementStage 합성 | 현재 발판 중심 구조의 생성 원인; 구형 씬 의존 | ZoneStageSetup |
| Assets/Editor/OceanPixelLodSetup.cs | 분리 후 제거 | LOD 이전과 빌드 재질 템플릿 | 내부 Material subasset은 보존; Template 작성 기능만 필요 범위 검토 |  |
| Assets/Editor/OceanPlacementSetup.cs | 제거 | 추종 배치 일회성 이전 | 플랫폼 하나/카메라 하나 전제; 실제 Scene 직렬화 연결로 대체 |  |
| Assets/Editor/OceanReviewFixSetup.cs | 제거 | 이전 LOD 튜닝 적용 | 재실행 시 사용자 품질 값 덮어쓰기 |  |
| Assets/Editor/OceanSceneSelection.cs | 보존 | 인스턴싱 수면 선택 Gizmo | 전체 Ocean 선택 요구를 충족; 타일 Collider 생성하지 않음 |  |
| Assets/Editor/OceanSceneSetup.cs | 분리 후 제거 | 준비용 Ocean 씬 생성 | Build Settings 교체; DwtOceanSetup.ScenePath 의존부터 제거 | DwtOceanSetup |
| Assets/Editor/OceanTessellationSetup.cs | 분리 후 제거 | 패치 메시 생성 및 적용 | 활성 패치 메시 보존; 원본 생성 기능과 Scene 설치 분리 |  |
| Assets/Editor/OceanTileSetup.cs | 분리 후 제거 | fallback 타일 생성 및 적용 | 활성 fallback mesh 보존; 설치 코드와 원본 생성 분리 |  |
| Assets/Editor/OceanWaveFieldSetup.cs | 분리 후 제거 | Wave Field 이전과 인접 영역 제작 | Apply 이전 제거; 연결 제작 필요 기능만 분리 판단 |  |
| Assets/Editor/PlatformPrefabMigration.cs | 제거 | 과거 공간 Scene의 Prefab 이전 | Prefab 원본이 이미 존재; 기존 영역 값을 고정 크기로 생성하는 이전 코드 |  |
| Assets/Editor/ShipDefinitionChecks.cs | 테스트 분리 | 배 공간/통로 정의 검증 | ShipDefinitionSetup.ShipPath 의존 제거 후 유지 |  |
| Assets/Editor/ShipDefinitionSetup.cs | 제거 | TestShip 정의 일회성 생성 | 기존 Prefab에도 포탈 ID/도착 위치를 다시 기록함 | ShipDefinitionChecks |
| Assets/Editor/ShipDefinitionValidation.cs | 보존 | Prefab asset 참조 검증 | Editor 전용 검사 유지; 빌드 검증 경로와 통합 | ShipDefinitionChecks, ShipDefinitionSetup |
| Assets/Editor/ShipPlacementSetup.cs | 제거 | Grid·UI·Preview 설치 | 기존 씬·정해진 자원 경로·캐리어 배치에 의존 |  |
| Assets/Editor/ShipZoneSceneView.cs | 대체 후 제거 | 편집용 공간 복제 | 단일 FindAnyObject와 static preview; 다중 배·실행 구조와 불일치 |  |
| Assets/Editor/WaterInteractorEditor.cs | 제거 또는 최소화 | 접촉/Wake Inspector | waveField 필드 미노출; 기본 Inspector로 명시적 소유권 설정 가능하게 수정 |  |
| Assets/Editor/WaveDetailTextureSetup.cs | 보존 | 잔물결 디테일 원본 생성 | 활성 텍스처 재생성 코드; 설치/테스트 코드가 아님 |  |
| Assets/Editor/ZoneStageSetup.cs | 제거 | 좌우 Zone 테스트 설치 | 구형 Scene 경로와 marker 생성; TestShip 참조로 일부만 수정된 불완전한 이전 코드 |  |
| Assets/Gameplay/GameTime.cs | 보존·경계 검토 | 전역 정지 lease | Dispose 멱등/세션 정리 유지; 시간 직접 수정 주체와 계약 명시 | ShipPlacementMode, OceanMovingPlatform, PlanarActor, PlayerCameraMovement, LocalNavigation, ZonePortal, ZoneSceneLoader, ZoneSimulationMarker, DwtOceanClock, DwtWaveField, WakeTestHullController |
| Assets/Gameplay/Grid/FurnitureCatalog.cs | 보존 | type_id 조회와 검증 | 중복 ID/footprint 검사 및 OnValidate 캐시 무효화 있음 | FurnitureStructureSetup, FurnitureStructureValidation, LocalNavigationValidation, ShipCellGrid |
| Assets/Gameplay/Grid/FurnitureDefinition.cs | 수정 | 종류 정의와 점유 계산 | Prefab footprint 외 size/customCells fallback 및 무호출 GetBoxes 잔존; 원본 단일화 | FurnitureStructureSetup, FurnitureCatalog, FurnitureInstance, FurnitureLayout, FurniturePlacement, ShipCellGrid, ShipPlacementMode |
| Assets/Gameplay/Grid/FurnitureFootprint.cs | 보존 | 중심 Cell과 회전 점유 | Collider와 별도 점유 규칙 유지; GetCells 중복 제거 비용은 측정 전 미세최적화 보류 | FurnitureCatalog, FurnitureDefinition |
| Assets/Gameplay/Grid/FurnitureInstance.cs | 통합 후 제거 | 구형 definition 보관 | 코드 소비자 없음; Prefab에는 부착됨; FurniturePlacement/종류 정의와 중복 |  |
| Assets/Gameplay/Grid/FurnitureLayout.cs | 분리·보존 | 배치 DTO와 복원 구현 | DTO 파일에 ShipCellGrid partial 구현 혼재; 사전 검증/준비 후 commit 유지 | FurnitureStructureValidation |
| Assets/Gameplay/Grid/FurniturePlacement.cs | 보존·수정 | instance_id와 배치 상태 | OnDestroy 등록 해제 유지; 배 종류 데이터와 인스턴스 ID 수명 구분 | FurnitureStructureSetup, LocalNavigationValidation, FurnitureLayout, FurnitureSelection, ShipCellGrid, ShipPlacementMode |
| Assets/Gameplay/Grid/FurnitureSelection.cs | 보존·수정 | 공통 Picking/선택 상태 | owner/zone 필터와 NonAlloc 유지; 고정 layer 29/30 계약 명시 | FurnitureStructureSetup, ShipPlacementMode |
| Assets/Gameplay/Grid/PlatformGridDefinition.cs | 수정 | 제작 영역과 baked Cell | ShipCellGrid.Cell 타입 의존; Gizmo가 전역 첫 Grid 크기 사용; 다중 배에서 불명확 | PlatformPrefabMigration, ShipCellGrid |
| Assets/Gameplay/Grid/ShipCellGrid.cs | 분리·수정 | 점유·공간·가구·복원 소유 | 폐기 EditBox 및 release 후 공간 인덱스 정리; 배 소유권/좌표 명시 | FurnitureStructureSetup, FurnitureStructureValidation, LocalNavigationValidation, NavigationStageSetup, ShipPlacementSetup, FurnitureLayout, FurniturePlacement, FurnitureSelection, PlatformGridDefinition, ShipPlacementMode, LocalNavigation, ZoneSceneLoader |
| Assets/Gameplay/Grid/ShipPlacementMode.cs | 분리·수정 | 편집 명령·입력·UI·Preview·정지 | Nav와 양방향 참조; 가구 렌더링까지 제어; 정상 선택도 이 컴포넌트에 묶임 | FurnitureStructureSetup, NavigationStageSetup, ShipPlacementSetup, LocalNavigation |
| Assets/Gameplay/Movement/ActorSpriteView.cs | 보존·수정 | 8방향 Sprite 표현 | 실제 애니메이션 아님; 이동 시 노란색 진단 표시 분리 | MovementStageSetup |
| Assets/Gameplay/Movement/OceanMovingPlatform.cs | 분리·수정 | 정해진 전진/회전과 수면 자세 | Development platform; 파도 추종 보존, 테스트 항해 명령/legacyWindowFollow 제거 | DeckTransitionSetup, OceanAuthoringFixSetup, OceanMovementSetup, OceanPlacementSetup, OceanWaveFieldSetup, ZoneStageSetup, ZoneSceneLoader |
| Assets/Gameplay/Movement/PlanarActor.cs | 수정·보존 | 2.5D 지지/충돌/슬라이드 | 부모 up 암묵 의존과 전역 layer 질의; 명시적 이동 프레임 필요 | DeckTransitionSetup, FrameworkCleanup, LocalNavigationValidation, MovementStageSetup, NavigationStageSetup, ZoneStageSetup, FurnitureLayout, FurnitureSelection, ShipCellGrid, ShipPlacementMode, ActorSpriteView, PlayerCameraMovement, LocalNavigation, ZoneSceneLoader |
| Assets/Gameplay/Movement/PlayerCameraMovement.cs | 분리·수정 | 입력·회전 카메라·전환 잠금 | 카메라와 이동 입력의 수명 결합; 고정 8방향 매핑/관성 유지 | DeckTransitionSetup, FrameworkCleanup, MovementStageSetup, OceanAuthoringFixSetup, OceanPlacementSetup, OceanReviewFixSetup, ZoneStageSetup, ZoneSceneLoader |
| Assets/Gameplay/Navigation/LocalNavigation.cs | 분리·수정 | 로컬 NavMesh 소유·질의·갱신 | 편집 모드/플레이어 규격/marker 타입 결합; 공간별 서비스와 갱신 정책 분리 | LocalNavigationValidation, NavigationStageSetup, ShipPlacementMode, NavigationPreview |
| Assets/Gameplay/Navigation/NavigationPreview.cs | 테스트 분리 | F6/1/2 경로 진단 | 정상 Scene/UI에서 제외; 전역 triangulation 필터는 다중 공간 표시 정확성 추가 검사 | NavigationStageSetup |
| Assets/Gameplay/Ships/ShipDefinition.cs | 보존·경계 검토 | 배 종류별 공간 목록 | 직렬화 필드 유지; 공간 원본 데이터 계약 단일화 | DeckTransitionSetup, ShipDefinitionChecks, ShipDefinitionSetup, ShipDefinitionValidation, ZoneStageSetup, ShipDefinitionValidator, ShipSpaceRuntime, ZoneSceneLoader |
| Assets/Gameplay/Ships/ShipDefinitionValidator.cs | 보존·보완 | 공간/통로 정의 검사 | Zone ID 중복/physics는 런타임에서 별도 검사; 제작·빌드 검증 보완 | ShipDefinition |
| Assets/Gameplay/Ships/ShipSpaceDefinition.cs | 보존 | 공간 타입과 Zone 참조 | GetComponentsInChildren 기반 초기 탐색; 프레임 호출 아님 | ShipDefinitionChecks, ShipDefinitionSetup, ShipDefinition, ShipDefinitionValidator |
| Assets/Gameplay/Ships/ShipSpaceRuntime.cs | 보존·수정 | 배별 공간 Scene/포탈 인덱스 | Player 없는 생성 책임은 올바른 방향; 부분 생성 해제 계약과 항해 배 소유자 연결 | ZoneSceneLoader |
| Assets/Gameplay/Ships/ShipSpaceType.cs | 보존 | 공간 식별 enum | 직렬화 값 유지; 동일 역할 여러 방은 고유 타입 필요라는 현 제한 명시 | ShipDefinitionChecks, ShipDefinitionSetup, ShipDefinition, ShipDefinitionValidator, ShipSpaceDefinition, ShipSpaceRuntime, ZonePortal, ZoneSceneLoader |
| Assets/Gameplay/Zones/SimulationZone.cs | 분리·수정 | 공간 pose/physics/visibility | 진단 marker 직접 의존 제거; 무호출 visibility snapshot 제거; 동적 Renderer 등록 경계 정리 | DeckTransitionSetup, FurnitureStructureValidation, LocalNavigationValidation, PlatformPrefabMigration, ZoneStageSetup, FurnitureLayout, FurniturePlacement, FurnitureSelection, ShipCellGrid, ShipPlacementMode, LocalNavigation, NavigationPreview, ShipDefinitionValidator, ShipSpaceDefinition, ShipSpaceRuntime, ZoneEnvironmentVisibility, ZonePortal, ZoneSceneLoader, ZoneSimulationMarker |
| Assets/Gameplay/Zones/ZoneEnvironmentVisibility.cs | 수정·보존 | 실내외 외부 렌더링/카메라 | 로더 대신 현재 관찰 공간 이벤트를 소비; 다중 배가 전역 카메라를 경쟁 제어하지 않게 함 | DeckTransitionSetup, FrameworkCleanup, OceanReviewFixSetup, OceanWaveFieldSetup |
| Assets/Gameplay/Zones/ZonePortal.cs | 분리·수정 | 진입 감지와 TP 요청 | 현재 PlayerInput/ZoneSceneLoader 직접 참조; 연결 데이터와 캐릭터별 통과 처리 분리 | DeckTransitionSetup, ShipDefinitionChecks, ShipDefinitionSetup, ShipDefinitionValidator, ShipSpaceDefinition, ShipSpaceRuntime, ZoneSceneLoader |
| Assets/Gameplay/Zones/ZoneSceneLoader.cs | 분리·수정 | 배 생성·플레이어·Grid·물리 조정 | ValidateConfiguration이 Player 필수; 선박 생성과 로컬 플레이 제어 분리 | DeckTransitionSetup, FrameworkCleanup, NavigationStageSetup, ShipPlacementSetup, ShipZoneSceneView, ZoneStageSetup, ShipPlacementMode, NavigationPreview, ZoneEnvironmentVisibility, ZonePortal |
| Assets/Gameplay/Zones/ZoneSimulationMarker.cs | 테스트 분리 | 비가시 지속 시뮬레이션 표식 | 본체 Follow/Nav 제외 로직부터 제거; 테스트에만 보존 | ZoneStageSetup, LocalNavigation, SimulationZone |
| Assets/Ocean/DWT/Runtime/DwtOceanClock.cs | 통합 후 제거 검토 | 구형 Renderer 시간 어댑터 | 현 WaveField 시계 중복 경로; DwtWaterInteractions RequireComponent 해소 선행 | DwtOceanSetup, DwtWaterInteractions |
| Assets/Ocean/DWT/Runtime/DwtOceanPlacement.cs | 보존 | 수면 표시 창 배치 | 월드 WaveField와 독립 유지; 실제 Camera 참조로 설정 | OceanAuthoringFixSetup, OceanInspectors, OceanPlacementSetup, OceanMovingPlatform, DwtOceanRegion |
| Assets/Ocean/DWT/Runtime/DwtOceanQualityProfile.cs | 보존 | 공유 형상/픽셀 품질 데이터 | 지역 legacy 값 제거 후 단일 품질 원본으로 사용 | OceanInspectors, OceanWaveFieldSetup, DwtOceanRegion, DwtWaveField |
| Assets/Ocean/DWT/Runtime/DwtOceanRegion.cs | 분리·수정 | 타일 컬링/LOD/제출 | 현재 GPU 인스턴싱 보존; legacy 품질/어댑터/제작 검사 책임 정리 | OceanAuthoringFixSetup, OceanBoundsValidation, OceanGeometryBoundsWatcher, OceanInspectors, OceanMaterialRefresh, OceanPixelLodSetup, OceanReviewFixSetup, OceanSceneSelection, OceanTessellationSetup, OceanTileSetup, OceanWaveFieldSetup, DwtWaveField |
| Assets/Ocean/DWT/Runtime/DwtSurfaceMapCache.cs | 수정·보존 | CS 베이스/상호작용 캐시 | 필수 texture null 검증 없음; 프레임별 string/array/MPB 복사 비용 측정; 경계 fallback 검사 | DwtOceanRegion, DwtWaveField |
| Assets/Ocean/DWT/Runtime/DwtWaterInteractions.cs | 대체 후 제거 검토 | 구형 수면 어댑터 | 자동 Legacy WaveField 생성 분기와 현재 참조 양립; 참조 전환 전 삭제 금지 | OceanMovementSetup, OceanPlacementSetup, OceanTileSetup, OceanWaveFieldSetup, OceanMovingPlatform, DwtOceanClock, DwtOceanRegion, WakeTestHullController |
| Assets/Ocean/DWT/Runtime/DwtWaveField.cs | 분리·보존 | 공통 시간/접촉/항적/GPU 질의 | 전역 interactor 수집·수학·readback 책임 집중; 수면 데이터와 질의 일치 보존 | OceanAuthoringFixSetup, OceanHeightScaleValidation, OceanInspectors, OceanMaterialRefresh, OceanReviewFixSetup, OceanWaveFieldSetup, OceanMovingPlatform, DwtOceanPlacement, DwtOceanRegion, DwtSurfaceMapCache, DwtWaterInteractions, WaterInteractor |
| Assets/Ocean/DWT/Runtime/WakeTestHullController.cs | 테스트 분리 | 키 조작 항적 시연 선박 | 옛 Ocean 씬에서 참조; 실제 항해 컨트롤러로 재사용하지 않음 | OceanMovementSetup |
| Assets/Ocean/DWT/Runtime/WaterInteractor.cs | 보존·보완 | 접촉 형상/Wake 등록 | 전역 registry 및 암묵 field 선택 조건; 실제 Field 명시적 연결 | OceanAuthoringFixSetup, OceanMovementSetup, OceanPlacementSetup, OceanWaveFieldSetup, WaterInteractorEditor, OceanMovingPlatform, DwtWaterInteractions, DwtWaveField, WakeTestHullController |
| Assets/TutorialInfo/Editor/ReadmeEditor.cs | 제거 | Unity 템플릿 소개 UI | 자동 선택 및 템플릿 삭제 버튼; 게임 제작 코드 아님 |  |
| Assets/TutorialInfo/Readme.cs | 제거 | Unity 템플릿 데이터 | 게임 기능 아님; Readme.asset과 TutorialInfo 묶음 제거 | ReadmeEditor |
