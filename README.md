# Great Voyage 3D

기준일: 2026-12-17. Unity 6000.6.4f1 / URP 17.6.0 / Input System 1.20.0. 현재 작업 상태이며 전체 게임 완성을 의미하지 않는다.

## 문서 안내

| 문서 | 책임 |
|---|---|
| [게임 설계](Documentation/Design/GameDesign.md) | 콘텐츠·시간·무역·항해·선원 등 확정 게임 규칙과 미확정 사항 |
| [기술 설계](Documentation/Design/TechnicalDesign.md) | 공간·이동·Grid·충돌·렌더링·외형 기술 계약 |
| [작업 진입점과 프로젝트 제약](AGENTS.md) | 세 표준의 경로와 적용 범위, 3D 구현·검사 환경 |
| [통합 코드 색인](Documentation/CodeAtlas.html) | 선언·호출·의존 관계와 Unity 자산 연결 탐색 |
| [선박 제작](Documentation/ShipDefinitionAuthoring.md) | 선박·공간 Prefab·통로 연결과 수명 |
| [Grid 제작/편집](Documentation/ShipGridAuthoring.md) | 유효 영역·가구 원본·인게임 편집 조작 |
| [가구 기반](Documentation/FurnitureFoundation.md) | 상태·식별자·선택·배치 복원 API |
| [로컬 내비게이션](Documentation/LocalNavigation.md) | 공간별 경로 기반·갱신 계약과 R5 범위 |
| [Ocean](Documentation/DWT.md) | 현재 파도 데이터 흐름·자산·출처·제한 |
| [편집 성능 보류](Documentation/DeferredEditModeOptimization.md) | 전체 게임 구현 후 재검토할 최적화 후보 |

## 현재 구현

실행 씬과 Build Settings 진입점은 `Assets/Scenes/Sailing.unity`, 선박 원본은 `Assets/Gameplay/Ships/SailingShip.prefab`이다. World/Ships/Characters/LocalControl로 환경·선박·캐릭터·조작을 구분한다.

- ShipInstance/ShipSpaceRuntime: 선박별 Additive 공간·통로 생성/해제와 초기 가구 등록. ZoneSceneLoader: 플레이어 연결·전환·가시성.
- PlanarActor/ActorMovementProfile: 공간 로컬 이동, 충돌·슬라이드·추락 방지. 회전 가능한 카메라에 따라 입력을 고정 월드 8방향으로 매핑한다.
- ShipCellGrid/FurnitureState/FurnitureObjects: 배치 변경·점유 상태·실제 객체를 분리. 지정된 복수 Grid 영역, CenterCell 회전, 일반/편집 공통 선택 및 배치 복원 기반.
- GameTime/PlacementSession: 편집 중 전체 시간 정지 및 변경된 공간 Nav 갱신 후 정지 해제.
- [SpaceNavigation](Assets/Gameplay/Navigation/SpaceNavigation.cs)이 공간마다 LocalNavigation을 소유하며 요청 시에만 경로를 계산한다. 변경 공간만 갱신하고 로컬 경유지·버전·유효성을 반환한다. 대표 선원은 경유지와 실제 충돌을 기준으로 이동한다.
- Ocean: 공통 Wave Field, CS 맵, 타일 컬링·인스턴싱·LOD, Domain 노멀과 PS 디테일·Foam/Spray.

## 통합 코드 색인 갱신

Unity에서 프로젝트를 임포트해 C# 프로젝트 파일과 Library/ScriptAssemblies를 최신으로 유지한다. Node.js 24와 .NET 10 SDK로 프로젝트 루트에서 [갱신 도구](Tools/CodeAtlas/update.mjs)를 실행한다. 자동 감시는 하지 않는다.

- `node Tools/CodeAtlas/update.mjs --check`로 Assets와 설정 파일의 변경 여부를 확인한다.
- `node Tools/CodeAtlas/update.mjs`로 변경 파일과 관련 선언·참조를 갱신한다.
- `node Tools/CodeAtlas/update.mjs --full --check`로 전체 분석과 대조한다. 도구나 조건부 컴파일 설정이 바뀌거나 영향 범위가 불확실하면 `--full`로 다시 생성한다. 실제 어셈블리 경계와 Player 빌드는 Unity에서 확인한다.

## Sailing 경로 확인

Editor 또는 Development Build에서 키보드 상단 숫자 1로 선원을 추가하고 2로 목적지를 지정한다. 3은 현재 위치에서 재계산, 4는 이동·재개, 5는 정지, 6은 커서로 선원 선택, 7은 선택 제거, 8·9는 전체 이동·정지, 0은 전체 초기화다. V로 방향 표시를 전환한다. 갑판에서 A·B, 2층에서 C·D 계단으로 접근해 E를 누르면 내려간다. 올라갈 때도 계단에서 E를 눌러야 한다. [경로 표시와 실조작 방법](Documentation/LocalNavigation.md#game-view-경로-확인)을 참고한다.

## R5 단계와 실제 상태

| 단계 | 범위 | 실제 상태 |
|---|---|---|
| R5-1 | 모든 공간의 로컬 경로 기반: 생성·해제, 명시적 공간 요청, 로컬 좌표·경유지·상태 | SpaceNavigation 분리와 공간별 수명·질의 검사 완료 |
| R5-2 | 변경 공간만 갱신: 편집 종료 일괄 반영, 버전·경로 무효 판정 | 변경 분류와 Dirty 합산·갱신·실패 복구 검사 완료. 자동 재탐색 연결은 R5-4 |
| R5-3 | 통로 후보 재귀 탐색·백트래킹, 변곡점 간 거리 합 최소 경로 구성 | 구현 및 Sailing Play Mode 검증 완료 |
| R5-4 | 경유지를 유도 목표로 사용하는 대표 선원 Context Steering·통로 실행·재탐색 연결 | A~E 검증 반영. 경로 단절 시 목적지 유지 및 갱신 후 자동 재개 |
| R5-5 | 캐릭터 접촉·밀어내기·정체 대응 | A~F 완료. R5-5F 통합 검증·성능 측정 통과 |

**R5 완료 (2026-12-17)** — Sailing에서 다층 경로 탐색, 선원 이동, 캐릭터 접촉과 개별 정체 대응을 검증했다. 예상 최대 선원은 40명, 부하 검증 상한은 60명이다. 같은 층 40명의 일반 이동 처리 평균은 약 2.05ms였다. [측정 조건과 결과](Documentation/LocalNavigation.md#r5-5f-성능-측정)

극단적인 밀집에서 순간적인 프레임 저하를 허용한다. 좁은 통로의 장기 교착과 도착 후 밀림에 따른 위치 이탈은 잔여 제약으로 수용한다. 자체 공간 분할과 추가 물리 최적화는 보류하고 실제 콘텐츠에서 플레이에 지장이 생기면 재검토한다.

선내 기능 통합, 애니메이션, 마을 공통 이동 검증은 후속 확장 항목이다.

## 보류 사항

원본 Prefab 변경의 파생 미리보기 자동 갱신은 미해결 보류다. 패키지 자동 포함 테스트 자원의 배포 정리, 장치별 그래픽·장시간 자원 검증은 남아 있다. 게임 전체 Save/Load·선원·업무·무역·항해 진행 시스템은 현재 기반 완료와 구분한다.

편집 모드 성능 최적화는 전체적인 게임 구현 완료 후 재논의한다.

## Editor 도구

| 파일 | 역할 |
|---|---|
| `OceanRegionEditor.cs` | Ocean Inspector, 씬 선택 및 포커스 경계 |
| `OceanAssetUpdates.cs` | 재질 변경 반영 및 메시 변경 시 경계 캐시 갱신 |
| `OceanRegionAuthoring.cs` | 같은 Wave Field를 사용하는 인접 Ocean 영역 생성 메뉴 |
| `DwtWaveAssetGeneration.cs` | DWT Spray·Phase·Wake 자원 생성 메뉴와 공통 자산 경로 |
| `WaveDetailTextureSetup.cs` | 잔물결 디테일 텍스처 생성 메뉴 |
| `ShipZoneSceneView.cs` | 선박 공간의 Edit Mode 파생 미리보기 |
| `FurnitureBuildValidation.cs` | 빌드 시 가구 Catalog·선박·공간·통로 데이터 검사 |
| `FurnitureStructureValidation.cs` | 메뉴에서 실행하는 가구 배치·복원 데이터 검사 |

`Editor/Diagnostics/OceanFlatPixelTest.mat`은 수면 픽셀 비용 비교용 재질이다. Editor 코드는 일반 게임 실행 코드와 분리한다.
