# Great Voyage 3D

기준일: 2026-12-14. Unity 6000.6.4f1 / URP 17.6.0 / Input System 1.20.0. 현재 작업 상태이며 전체 게임 완성을 의미하지 않는다.

## 문서 안내

| 문서 | 책임 |
|---|---|
| [게임 설계](Documentation/Design/GameDesign.md) | 콘텐츠·시간·무역·항해·선원 등 확정 게임 규칙과 미확정 사항 |
| [기술 설계](Documentation/Design/TechnicalDesign.md) | 공간·이동·Grid·충돌·렌더링·외형 기술 계약 |
| [작업 진입점](AGENTS.md) · [프로젝트 제약](Documentation/Design/AgentHandoff.md) | 세 표준의 경로와 적용 범위, 3D 구현·검사 환경 |
| [통합 코드 색인](Documentation/CodeAtlas.html) · [교정 계획](Documentation/Design/CorrectionPlan.md) | 현행 선언·호출·Unity 연결 탐색과 전체 시스템의 묶음별 교정 순서 |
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
- LocalNavigation: ShipInstance가 모든 공간의 로컬 NavMesh를 소유하며 요청 시에만 경로를 계산한다. 변경 공간만 갱신하고 로컬 경유지·버전·유효성을 반환한다. 선원 이동은 아직 없다.
- Ocean: 공통 Wave Field, CS 맵, 타일 컬링·인스턴싱·LOD, Domain 노멀과 PS 디테일·Foam/Spray.

## 세 표준 적용과 교정 진행 상황

**A·B 묶음의 구현과 자동 검사를 마쳤다. B의 실제 장치 조작 검증이 남아 있으며 다음 교정 대상은 C다.** 교정 번호는 R5 개발 단계와 별도로 관리하며 한 번에 한 묶음씩 진행한다.

루트 [AGENTS.md](AGENTS.md)에 세 표준의 적용 범위와 경로를 정리했다. 1~3단계에서 전체 구현을 분석하고 [통합 코드 색인](Documentation/CodeAtlas.html)을 구축했다. [시스템별 교정 계획](Documentation/Design/CorrectionPlan.md)은 사용자 검토를 통과했다.

| 묶음 | 진행 상황 |
|---|---|
| A · 공통 기반과 시간 (4-1~4-2) | GameTime의 세션 시작과 종료를 분리했다. 중첩 정지·재개, 이전 세션 핸들 무효화, 편집 중 선박·파도 정지 등 14개 검사를 두 차례 통과했다. |
| B · 선박·구역·이동 (4-3~4-5) | 잘못된 공간 조회, 선박 소실 시 입력 복구, 카메라 활성화 직후 이동 방향을 교정했다. 복수 선박 격리·재시도, 구역 전환과 도착 거부, 충돌·추락 방지, 가상 장치의 8방향 이동과 카메라 회전 검사를 통과했다. |
| C · 가구 편집과 경로 (4-6~4-7) | 미착수. 가구 배치·복원과 R5-1·2의 공간별 경로 갱신을 함께 점검한다. 변경 통지는 영향 공간과 변경 종류만 남긴다. |
| D · 바다와 렌더링 (4-8) | 미착수. DWT 런타임과 셰이더의 파형·접촉·표현 및 자원 수명을 점검한다. |
| E · 제작 환경과 통합 (4-9~4-11) | 미착수. [FurnitureStructureValidation.cs](Assets/Editor/FurnitureStructureValidation.cs)를 포함한 Editor 도구, 직렬화 자산 연결, 전체 회귀를 점검한다. |

A에서 [색인 증분 갱신 도구](Tools/CodeAtlas/update.mjs)를 구축했다. B에서는 C# 파일 51개 중 변경·영향 파일 7개를 갱신했고 전체 분석과 결과가 일치했다.

A·B 검사는 격리된 Sailing 사본에서 실행했다. B 교정 후 실제 키보드와 마우스로 벽·가구 모서리, 발판 가장자리, 통로 전환 전후의 카메라 동작을 확인해야 한다. 두 묶음 모두 Unity Editor 시작 시 검색 데이터베이스에서 발생한 `ArgumentOutOfRangeException`은 미해결이다.

## R5 단계와 실제 상태

단계 번호는 아래 표를 기준으로 유지한다. 이전 작업은 R5-1과 R5-2를 함께 구현했으나 R5 1단계로 묶어 보고했으므로 이를 정정한다.

| 단계 | 범위 | 실제 상태 |
|---|---|---|
| R5-1 | 모든 공간의 로컬 경로 기반: 생성·해제, 명시적 공간 요청, 로컬 좌표·경유지·상태 | 기존 구현·에이전트 검사 완료. 재사용 경계 정리 예정, 아직 미반영 |
| R5-2 | 변경 공간만 갱신: 편집 종료 일괄 반영, 버전·경로 무효 판정 | 기존 구현·에이전트 검사 완료. 미사용 데이터 정리·변경 분류 연결 예정. 자동 재탐색 연결은 R5-4 |
| R5-3 | 통로 후보 재귀 탐색·백트래킹, 변곡점 간 거리 합 최소 경로 구성 | 최소 기능 조합으로 설계 정리, 미구현 |
| R5-4 | 경유지를 유도 목표로 사용하는 대표 선원 Context Steering·통로 실행·재탐색 연결 | 미착수 |
| R5-5 | 동적 회피·밀어내기·교착 규칙 확정과 기능 확장 | 미착수, 세부 규칙 미확정 |

다음 구현 순서는 R5-1·2의 확인된 불필요 구조·결합 정리 후 R5-3이다. 설계 수정만으로 코드 정리가 완료된 것은 아니다. R5-3 설계는 [내비게이션 문서](Documentation/LocalNavigation.md#r5-3-공간-간-경로-설계안)에 정리한다. 선내 기능 통합·애니메이션·마을 공통 이동 검증은 후속 확장 항목이며, 기존 단계 번호를 밀어 별도 R5 단계로 재정의하지 않는다. 새 기능을 한 번에 일괄 구현하지 않는다.

## 확인 상태와 보류

이동·카메라·공간 전환·편집/가구 배치는 사용자 통과 이력이 있고 바다 표현도 사용자 통과다. 이후 재정비의 Editor 검사와 빌드 시작 검사는 수행했으나 모든 기기·조작 조합의 인수를 의미하지 않는다. A·B 교정 이전의 Editor 정리는 컴파일·제작 데이터·Inspector 연결을 확인했으며 추가 게임 실행 검사는 하지 않았다.

검사 중 잘못 변경됐던 갑판 Floor Y는 -0.25로 복구했고 격자·계단 표시 복귀를 확인했다. 원본 Prefab 변경의 파생 미리보기 자동 갱신은 미해결 보류다. 패키지 자동 포함 테스트 자원의 배포 정리, 장치별 그래픽·장시간 자원 검증은 남아 있다. 게임 전체 Save/Load·선원·업무·무역·항해 진행 시스템은 현재 기반 완료와 구분한다.

편집 모드 성능 최적화는 전체적인 게임 구현 완료 후 재논의한다. 별도 검증 폴더나 단계별 보고서를 새로 만들지 않는다.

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
