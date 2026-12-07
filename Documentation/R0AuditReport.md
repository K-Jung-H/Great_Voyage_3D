# R0 전수 감사 결과 및 항해 구조 전환 명세

2026-12-07. 기준 HEAD: 55bfdb21b9b683a1d84d3b663b055dd5ac69bd3d 및 현재 미커밋 작업 트리. 변경 범위는 Documentation과 README뿐이다. 런타임/Editor 소스, Scene, Prefab, 재질, ProjectSettings는 수정·삭제하지 않았다.

## 감사 결과

자체 게임 기반은 작동 사례가 있지만 실제 항해 씬의 소유권·수명·제작 원본을 중심으로 구성되지 않았다. 가장 큰 문제는 코드 서식이 아니라 테스트 구조가 게임 실행의 필수 조건으로 남아 있는 것이다. 전체 재작성 대신 기존 계산·동작을 보존하고 테스트 배선과 수명 책임을 교체해야 한다.

- C# 73개 정적 검토: Gameplay 27, Ocean 9, Editor 35, Unity Tutorial 템플릿 2. 각 파일의 처리 판정/이유/어휘 참조는 ScriptReviewInventory.md에 기록했다. 코드가 바뀌면 R0ScriptHashes.csv와 비교하여 관련 판정을 재검토한다.
- AssetDatabase 자산 156개, 자산/셰이더 include/코드 경로/ProjectSettings 참조 간선 585개 조사. 현재 Scene 의존성은 정적 API 기준 103개, include를 보완하면 106개다. Packages 경로는 별도로 포함될 수 있으므로 156과 단순 비교하지 않는다.
- Scene 10개: 파일·직렬화와 의존성 조사. 활성 Scene은 DeckTransitionStage. Play start override 없음, 프로젝트 내 BuildProfile asset 없음. Build Settings 첫 씬은 OceanOnly.
- 현재 Scene 및 Prefab 5개에서 직렬화된 객체 참조 481개 조사. 이 범위에서 Missing Script 0. 모든 nullable 필드가 적절하게 연결되었다는 의미는 아니다.
- 현재 Editor compilationFailed=false, compiling=false. 이번 감사는 컴파일을 유발하지 않았고 Play/Build/Profiler/기능 테스트를 실행하지 않았다.
- URP/입력/UGUI/Unity Pipeline은 manifest와 연동 경계를 확인했다. PackageCache와 엔진 코드는 전수 코드 검토 대상이 아니다. asmdef 없음 자체를 결함으로 판정하지 않으며 실제 의존 경계부터 정한다.

## 우선 문제와 처리 근거

| ID | 우선 / 확신 | 근거 | 조치와 확인 조건 |
|---|---|---|---|
| F01 | P1 / 확인 | ProjectSettings/EditorBuildSettings.asset의 OceanOnly 첫 항목, 이전 Transition Scene 포함 | R3에서 현재 Scene을 Sailing 진입점으로 전환. 실제 빌드 시작부터 확인 |
| F02 | P1 / 확인 | ZoneSceneLoader.ValidateConfiguration, CaptureInputAndPhysics, ResolveInitialZone가 Player/PlayerCameraMovement 필수 | 배 생성·해제를 플레이어 연결과 분리. Player 없는 선박도 공간 생성 가능해야 함 |
| F03 | P1 / 구조 위험 확인 | PlanarActor.Up은 transform.parent.up; 지지/충돌은 전역 layer 29/30만 사용 | 명시적 공간/이동 프레임 도입. 임의 부모 그룹과 다른 배의 Collider에 의존하지 않는지 검증. 다중 배 오충돌은 아직 재현하지 않음 |
| F04 | P1 / 확인 | OceanMovingPlatform은 고정 travelSpeed/turnSpeed로 이동하는 개발용 발판; legacyWindowFollow까지 보유 | 수면 자세 반응과 항해 이동 명령 분리. 현재 수면 상호작용을 삭제하거나 타 선박 시연 컨트롤러로 대체하지 않음 |
| F05 | P2 / 확인 | ShipPlacementMode→LocalNavigation, LocalNavigation→ShipPlacementMode/PlanarActor | 편집 세션의 변경 commit과 Nav 갱신을 조정하는 경계 설정. Nav는 UI 상태를 알지 않고 이동 규격 데이터를 사용 |
| F06 | P2 / 확인 | SimulationZone가 ZoneSimulationMarker를 캐시·업데이트; LocalNavigation이 해당 타입을 제외 | 테스트 동작과 본체의 역방향 의존 제거. Marker를 지우기 전에 두 호출부 정리 |
| F07 | P2 / 확인 | ShipZoneSceneView의 static preview 1개 및 FindAnyObjectByType | 한 배 임시 미리보기를 항해 제작 원본으로 사용하지 않음. Prefab 원본과 Scene 소유권을 명시하고 교체 후 제거 |
| F08 | P2 / 확인 | FurnitureInstance는 코드 소비자가 없지만 가구/공간 Prefab에 부착; FurniturePlacement도 Definition 보유 | 원본 종류/런타임 상태 역할을 단일화한 뒤 중복 컴포넌트와 meta 제거. 먼저 파일만 삭제하면 Missing Script 발생 |
| F09 | P2 / 확인 | FurnitureDefinition.GetBoxes, ShipCellGrid.EditBox, SimulationZone.CaptureVisibility/RestoreVisibility는 Assets C# 소비자 없음 | Unity 이벤트도 아닌 잔여 API. 참조 전환 여부 재확인 후 제거. size/customCells fallback은 현재 Catalog의 Prefab footprint 계약과 정리 |
| F10 | P2 / 확인 | ShipPlacementMode가 정상 플레이 선택, 입력, UI, Preview 생성, 가구 표시, 시간 정지, Nav 갱신 담당 | 배치 명령/세션과 표시·입력 분리. 컴포넌트 제거가 선택·가시성까지 끊지 않도록 소비자 전환 |
| F11 | P2 / 확인 | SimulationZone.content 배열, ShipPlacementMode.ZoneChanged, FurnitureLayout 복원이 Renderer 표시를 별도로 조절 | 현재 관찰 공간의 가시성 적용 경로 단일화. 초기/추가/복원 가구 모두 동일하게 등록·해제 |
| F12 | P2 / 확인 | PlatformGridDefinition의 Gizmo는 첫 ShipCellGrid의 cellSize 사용; LoadPlatforms는 자식 definition Transform을 반영하지 않음 | 정의가 Zone 좌표인지 자체 Transform 좌표인지 명확히 고정. 현 루트 부착 데이터는 보존하고, 허용하지 않는 계층은 검증에서 거부 |
| F13 | P2 / 확인 | ShipCellGrid.ClearFurniture가 loadedZones/cellZones/regions는 남김; loader 해제는 이 메서드 호출 | 가구 초기화와 환경 전체 해제 API 분리. 사라진 공간 조회/점유 후보가 남지 않는지 검사 |
| F14 | P2 / 확인 | DwtWaterInteractions가 구형 Field를 자동 생성; DwtOceanClock/Region/MovingPlatform에도 fallback·legacy 설정 존재 | 현재 Field 명시적 참조로 통일하되 인스턴싱·테셀레이션 미지원 fallback과 과거 Scene 호환을 구분. 하드웨어 fallback은 근거 없이 삭제하지 않음 |
| F15 | P2 / 확인 | WaterInteractorEditor는 waveField를 표시하지 않음 | 기본 Inspector 또는 최소 UI로 필드 노출. 복수 Field에서 잘못된 자동 수집 방지 |
| F16 | P1 조사 대상 / 분기 확인·영향 미측정 | DwtShading.hlsl 157~175에서 캐시 밖이면 DwtPixelHeight/InteractionWaves 호출. DwtSynthesis.hlsl에도 직접 재합성 fallback | 기존 성능 개선 범위를 정확히 기록. R2/R4에서 캐시 가장자리·다중 카메라·연결 Ocean 범위 검사 후 정책 조정. 현재 FPS 저하 재현이나 제거 승인으로 해석하지 않음 |
| F17 | P2 / 확인 | DwtSurfaceMapCache.Prepare는 exemplar.width를 null 검사 없이 읽고 커널 0/1 하드코딩, GetVectorArray/문자열 배열 생성 | 필수 데이터 검증과 kernel 명명 계약, 업로드 데이터 경계 정리. 프레임 비용은 Profiler로 확인 후 최적화 |
| F18 | P2 / 확인 | OceanBoundsValidation.RunLimits는 여전히 fullHeight==배율*2를 요구 | 폐기된 Max Height cap 테스트를 현재 진폭 배율/보수적 경계 테스트로 변경. 과거 PASS를 현 캐시 검증으로 사용하지 않음 |
| F19 | P2 / 확인 | FurnitureStructureSetup의 build callback과 과거 Scene Apply가 한 클래스, ShipDefinitionChecks→ShipDefinitionSetup.ShipPath, 생성기→DwtOceanSetup.MaterialPath | 보존할 검증/생성기에서 이전 도구 의존을 먼저 분리한 뒤 설치 도구 삭제 |
| F20 | P2 / 조사 필요 | PC_Renderer의 probeVolumeResources GUID 7개, DefaultVolumeProfile YAML의 script GUID 4개가 AssetDatabase에서 해석되지 않음 | 엔진/URP 이전 잔여 직렬화 여부 확인 후 네이티브 재직렬화 검토. 현재 VolumeProfile은 19개 모두 로드되고 null 항목 0이므로 렌더링 장애로 단정하지 않음 |

추가 유지보수 사항: ShipSpaceRuntime의 부분 생성 실패 시 해제는 호출자 계약이다. Factory로 일반화하기 전에 예외 경계를 명시한다. ShipDefinition의 공간 type과 SimulationZone의 문자열 ID는 별도 식별자로 중복 검증이 필요하다. LocalNavigation은 dirty 상태에서 질의를 거부하고 이전 mesh를 보존하며, 자동 매프레임 경로 재탐색은 현재 코드에서 발견하지 않았다.

## 보존할 기반

- 고정 월드 8방향 입력, 카메라 관성/스냅/높이 제한의 계산과 테스트 이력.
- PlanarActor의 지지 검사/추락 방지/슬라이드 알고리즘. 좌표 프레임 경계만 개선.
- 희소·분리 Grid, 중심 Cell 회전, 실제 Collider와 점유 Cell 분리, type_id/instance_id, 복원 사전 검증.
- GameTime의 중첩 pause lease, 멱등 해제 및 세션 정리.
- 공간별 렌더링과 지속 시뮬레이션의 구분. 편집 시 전체 시간 정지.
- Field/Region/표시 배치 분리, CS 수면 맵, Domain/Vertex 노멀, PS 디테일, 타일 인스턴싱/LOD/컬링.
- 가구/공간 Prefab 5개, 실제 품질 Profile/Material/메시와 필요한 원본 생성기. 테스트 이름을 이유로 콘텐츠 데이터를 폐기하지 않음.

## 목표 항해 구성

논리적 소유권과 Scene/Transform 소속은 별도로 기록한다. 아래는 역할 명세이며 각 항목을 별도 Manager 클래스나 singleton으로 만들라는 의미가 아니다.

Sailing Scene:
- SailingSession: 초기 구성과 종료 순서 연결. 단일 초기화 경로.
- World: Ocean WaveField/Cache, Ocean Region/Placement, 조명·환경.
- Ships/ShipInstance: 종류 정의, instance 식별, 선박 기준 Transform, 수면 반응, 공간 런타임 소유.
- Actors: Player/향후 Crew. 각 actor는 현재 Ship/Space와 local pose/이동 프레임을 명시한다. 부모 계층을 의미 해석에 사용하지 않는다.
- Presentation: Camera rig, 로컬 입력, 선택/편집 표시, 기존 최소 UI Frame.

공간별 Additive Scene:
- Space root: 소속 ShipInstance, 공간 식별, 로컬 원점, 물리/가시성 경계.
- Geometry / PlacementAreas / Furniture / Portals: 현재 Prefab 원본을 사용. 배의 공간이 Player의 자식이 되지 않는다.

생성 순서: World 준비 → Ship 인스턴스 준비 → 공간 생성/정의 및 연결 검증 → Grid/초기 가구 등록 → 공간별 서비스 준비 → actor 소속/위치 연결 → camera/input 연결. 플레이어가 없어도 앞 단계는 성립한다. 실패하면 준비된 자원을 역순 정리하고 부분적으로 조작 가능한 상태를 남기지 않는다.

해제 순서: 조작 차단 → 편집 세션/정지 lease 반환 → actor/관찰 연결 해제 → 공간 서비스/Nav 자원 해제 → 가구/공간 인덱스 해제 → Additive Scene unload → 선박/World 소유 자원 정리. World 공유 Field는 배 하나의 삭제로 제거하지 않는다.

통로 정의는 배 내부 목적 space type + portal ID를 유지한다. 통로 통과는 actor를 매개로 요청하며 Player 입력 처리는 별도 caller가 담당한다. Nav 경로 질의/Steering은 이 경계를 사용하고 새 이동 규칙을 만들지 않는다.

편집 종료는 변경 집합을 확정하고 해당 공간의 지오메트리 갱신 성공 후 정지를 해제한다. Nav가 편집 UI의 IsEditing을 조회하거나 UI가 단일 갑판 Nav에 직접 종속되는 구조를 제거한다. 구현체가 하나인 경계에 추상 factory/interface를 기계적으로 추가하지 않는다.

제작 원본은 공간 Prefab이다. 합성 배치 표시가 필요한 경우 정상 게임 객체의 복제·실행과 격리된 Editor 표시만 사용한다. 현재 static 한 배 preview를 그대로 일반화하지 않는다. R3에서 실제 Scene 보기/실행 일치 여부를 인수 조건으로 검사한다.

## 삭제 및 전환 순서 (R1 분할)

### R1-A: 독립 폐기물과 검증 코드 의존 정리

1. TutorialInfo/Readme.asset, SampleScene을 제거 대상으로 처리하되 SampleSceneProfile은 RPAsset 참조가 있으므로 보존.
2. 유지할 데이터 생성기/검증기가 참조하는 DwtOceanSetup 경로·ValidateData, ShipDefinitionSetup.ShipPath를 먼저 분리.
3. FurnitureStructureSetup에서 빌드 검증을 보존하고 Apply 이전 기능 제거.
4. 참조 전환 후 독립적인 구형 Setup/Migration 코드를 제거하고 컴파일. 이 단계에서 현재 게임 Scene을 대규모 변경하지 않음.

### R1-B: 구형 Scene 묶음 제거 및 테스트 격리

- ZoneStage/ZonePort/ZoneStarboard, MovementStage/OceanMovementStage, 이전 TransitionDeck/TransitionInterior, OceanOnly와 해당 설치 경로 제거/필요 테스트만 독립 이전.
- OceanOnly가 Build Settings 진입점이므로 삭제와 동시에 현재 작업 Scene을 임시 진입점으로 맞춘다. Sailing 최종 전환은 R3에서 수행.
- 구형 Scene만 참조하던 EllipticalHull.mat, DWT/OceanGrid.asset, BlackMask.mat의 역참조가 사라진 뒤 삭제.
- 테스트용 OceanFlatPixelTest.mat과 DwtProbe/OceanBoundsProbe는 재현 검증 가치가 있으므로 런타임 자원과 분리. 진단 UI/NavigationPreview 제거는 관측 수단을 테스트로 이전한 뒤 진행.

### R1-C: 본체에 얽힌 잔여 구조 제거

- FurnitureInstance 컴포넌트를 Prefab에서 제거하고 원본 정의 연결 확인 후 스크립트 제거.
- marker 타입을 SimulationZone/Nav에서 분리하고 테스트 전용으로 이동.
- 무호출 API, legacy Grid 편집, 과거 이동 창 추종 등을 소비자 전환과 함께 제거.
- DwtWaterInteractions/Clock/Region 호환 경로와 ShipZoneSceneView는 실제 대체 연결을 만든 뒤 제거한다. R2/R3와 연동되는 대상은 독립 삭제 완료로 표기하지 않는다.

## 회귀 검사표 — 아직 실행하지 않음

| ID | 조건/행동 | 기대 결과 |
|---|---|---|
| V01 | 실제 빌드 시작, 종료, 재진입 | Sailing 진입, 객체/씬/이벤트 구독 중복 없음 |
| V02 | Player 없음/교체, 두 배 같은 종류 생성 | 각 배 공간 생성 성공, 통로·가구 인스턴스 소유권 분리 |
| V03 | 잘못된 공간/포탈 정의, 부분 생성 실패 | 명확한 오류, 이미 만든 Scene/인덱스/정지 lease 정리 |
| V04 | 선박 이동/기울기, 벽·모서리·경사·바닥 경계 | 로컬 상대 위치 유지, 슬라이드, 추락/다른 공간 지지 없음 |
| V05 | 카메라 회전/스냅/높이 드래그와 이동 입력 | 기존 월드 고정 8방향 계약, 회전 중 이동 차단 |
| V06 | 계단 상호작용/Trigger, 여러 통로, 역방향 귀환 | 올바른 목적 통로, 입력 잠금, 반복 TP 방지 |
| V07 | 실내·실외와 비가시 공간 전환 | Ocean/Skybox/가구 표시 정상, 비가시 시뮬레이션 유지 |
| V08 | 여러 고립 Grid, L가구 4회전, 이동/제거/선택 | Cell 점유만 배치 판정; 실제 Collider는 이동 제약; instance_id 유지 |
| V09 | 편집 중 기울어진 배의 낮은 쪽 배치 | 바닥/세계 Y 때문에 잘못 거절되지 않음 |
| V10 | 편집 진입/종료·취소·객체 해제·중첩 정지 | 전체 시간 정지와 적절한 해제; 카메라/편집 표현만 허용 |
| V11 | 무변경 종료/배치 변경/갱신 실패 | 무변경 rebuild 0회, 변경 공간 일괄 1회, 실패 시 안전한 정지/재시도 |
| V12 | 가구 layout 복원 정상/중복/잘못된 type·zone | 사전 검증, 실패 시 기존 상태 유지, 성공 시 단일 상태 반영 |
| V13 | 높이·색상·품질 Material 변경, 표시 창 이동 | 수면/질의 반영, 월드 파형 연속, 수면 상호작용 유지 |
| V14 | 캐시 경계/복수 Camera/인접 Ocean·멀리 있는 배 | 표시-질의 차이/PS fallback 범위 측정; 분기 삭제 전 품질 확인 |
| V15 | 전환 반복과 Ocean/Field enable-disable | RenderTexture/ComputeBuffer/Material/NavMesh 수명 정상, 누수/오래된 참조 없음 |
| V16 | 같은 씬·해상도·카메라·파도 조건 비교 | CPU/GPU/GC 및 제출 비용 비교; 숫자 측정 없이 최적화 완료 선언 금지 |

## 자원 감사 해석 및 제한

R0AssetReferences.tsv는 각 자산의 현재 Scene/설정/빌드 도달 여부와 역참조, R0ReferenceEdges.tsv는 참조 종류, R0SceneComponentReferences.tsv는 실제 연결을 담는다. 코드 경로는 직접 문자열 외에 상수·문자열 조합도 수동 검토했다(예: OceanSceneSetup의 Root + 경로, 테스트의 이름 기반 Prefab 검색). 모든 reflection/엔진 내부 로딩을 포괄하는 정적 도구라고 주장하지 않는다.

미참조가 삭제 확정은 아니다. Shader include 4개, ProjectSettings의 RP/Volume 자산, 빌드용 숨김 Material subasset, 텍스처 생성 원본은 별도 보존 조건을 확인했다. 패키지 GUID 잔여 11개는 R1에서 원인 확인 후 처리하며 현 시점에 손상/렌더링 실패로 단정하지 않는다. 과거 Scene은 실행하지 않았으며 현재 동작을 보존할 기준선의 실제 측정은 R4 및 각 변경 검증에서 남겨야 한다.
