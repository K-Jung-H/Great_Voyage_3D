# Great Voyage 3D — 1단계: 선내 공간·캐릭터

## 현재 개발 상태 — 2026-12-08

현재 실행 씬은 `Assets/Scenes/DeckTransitionStage.unity`이며 Build Settings의 유일한 시작 씬이다. 실제 항해 씬의 계층 전환은 아직 완료하지 않았다. [재정비 로드맵](Documentation/SailingRestructureRoadmap.md)이 아래 과거 기록의 다음 작업 안내보다 우선한다.

| 단계 | 상태 |
|---|---|
| R0 감사 | 스크립트 73개·자원 156개 정적 감사 완료 |
| R1 정리 | 독립 폐기물·구형 씬·설치 코드·진단 구성 정리 완료. 기능 대체가 필요한 항목은 R2/R3에 남음 |
| R2-1 | 선박 공간 수명과 플레이어 연결 분리 구현·검증 완료. 재검토에서 종료 순서 오류 보완 |
| R2-2A | 명시적 공간 로컬 좌표와 공간별 충돌 검사 구현·검증 완료 |
| R2-2B 이후 | 선박 주행·수면 자세 분리 및 나머지 책임 재편 미완료 |
| R3 / R4 / R5 | 항해 씬 전환 / 통합 기능·실제 빌드 검증 / 신규 경로·선원 개발은 미완료 |

이번 저장에는 마지막 커밋 이후 누적된 전역 편집 시간 정지, 로컬 내비게이션 기반, 선박·공간 정의, R0/R1 재정비 및 R2-2A까지의 구현을 포함한다.

현재 구조:

- `ShipInstance`: 공간 생성·통로 연결·가구 등록·물리 동기화·해제 소유.
- `ZoneSceneLoader`: 로컬 플레이어의 공간 연결·전환·가시성 처리. 플레이어 연결 해제는 선박 공간을 파괴하지 않는다.
- `PlanarActor`: 명시적 소속 공간의 로컬 위치·방향으로 추종. 다른 공간의 Collider는 바닥·장애물 검사에서 제외한다. 월드 고정 8방향 입력 규칙 유지.
- 편집 모드는 전체 게임 시간 정지. Grid 점유와 실제 가구 Collider의 역할은 분리되어 있다.
- 일반 실행에서 F6 경로 진단 UI는 제거했다. 진단 코드·비교용 재질은 Editor 영역에 보존한다.

검증과 인수:

- 컴파일·Missing Script 검사, 선박 정의·가구 데이터·로컬 경로·이동 공간 검증 통과.
- 플레이어 없는 선박 생성, 연결 해제·복구, 실패 후 재시도, 부모와 무관한 공간 추종, 양방향 공간 전환 및 재생성 검사 통과.
- 플레이어 terrainMask=0 문제를 기존 Floor 레이어 30으로 복원했다.
- **최근 R2 변경의 사용자 조작 인수는 별도다.** 키보드 이동·벽 슬라이드·층 전환·카메라·편집 진입/종료 확인이 남아 있다. 실제 Player 빌드와 성능 측정은 하지 않았다. 이전 1-3 사용자 통과를 이번 변경의 전체 회귀 통과로 간주하지 않는다.

다음 작업은 **R2-2B 선박 주행과 수면 자세 반응 분리**다. R2 전체 완료나 R5 신규 기능 구현 완료 상태가 아니다.

기록: [R1 종료 대조](Documentation/R1ClosureReview.md), [파일별 처리 목록](Documentation/R1DispositionLedger.csv), [R2-1](Documentation/R2ShipLifetime.md), [R2-1 재검토·R2-2A](Documentation/R2MovementFrame.md).

## 현재 인수 상태 — 2026-12-01

**사용자 확인: 1-3 기준 통과, 바다 표현 완료.** 이번 저장은 1-2 완료 커밋 이후의 공간 전환, 구조 보완, 카메라 및 Ocean 개선을 포함한다. 아래 날짜별 기록은 개발 이력이며, 과거의 통과 대기·임시 재질·폐기된 높이 설정을 현재 상태로 해석하지 않는다.

- 1-1 기본 이동·카메라, 1-2 Additive Zone 및 지속 시뮬레이션 기반, 1-3 갑판/실내 전환은 사용자 통과.
- Ocean: 공통 Wave Field, 타일 인스턴싱·프러스텀 컬링·거리별 테셀레이션/픽셀 품질, CS 수면 캐시, Domain/Vertex 기본 노멀, 자연스러운 Detail 혼합 및 마루 중심 Foam 적용. 바다 표현 사용자 테스트 통과.
- 현재 외관 재질은 DynamicWaveTrains.mat이다. OceanFlatPixelTest.mat은 비교용 보존 자원이다. 파고는 Wave Height Scale 배율로 조절하며 수동 평균 파고 보정은 사용하지 않는다.
- 다음 작업은 1-4 대표 선원 목적지/공간 연결 이동. 1-5 통합과 1-6 애니메이션·마을 적용은 남아 있으므로 1단계 전체 완료는 아니다.
- 이번 커밋을 위한 추가 실행 테스트·빌드는 수행하지 않았다. 사용자 통과를 인수 근거로 기록하며, 대규모/다중 Ocean 등 확장 검증까지 통과했다는 의미는 아니다.

Great_Voyage_3D를 메인 프로젝트로 개발한다. 완성된 DWT 수면·선박을 보존하며, 기존 2D 구현을 이식하지 않는다. Unity 6000.6.4f1 / URP 17.6.0 / Input System 1.20.0.

## 1단계 목표

### 수면 동적 LOD 분할 구현 진행

- 2026-11-30: Ocean을 독립 루트로 묶고 표시 창을 테스트 Platform 대신 실제 카메라에 연결했다. Platform의 예전 Ocean 이동 참조를 제거했다. 실제 원본 Material과 렌더 템플릿의 편집 경로를 분리하고 편집 시 화면 갱신을 보완했다. 템플릿에 입력된 Max Height 2를 실제 원본으로 옮겨 현재 범위는 ±2m다. 원본 색상 대조 렌더 및 Platform 비활성 상태의 수면 시간/렌더링 유지 확인. [구조·원인·편집 방법·검증](Documentation/OceanAuthoringFixes.md).

- 2026-11-30: 사용자 확정에 따라 공통 Material에 Max Height(m)를 정의하고 Min Height=-Max Height로 적용했다. 최종 합성 수면·선박 질의·픽셀 노멀에 같은 높이 제한을 적용하며 컬링 높이도 동일한 값을 사용한다. 임시 초기값 6m(범위 -6~+6m), 기본 16m 8×8 유지. 복잡한 경계 메타데이터·항적 상한·타일별 캐시를 제거했다. GPU 렌더 수면/선박 질의 각각 3,170,352개 표본에서 범위 초과 0개. [현재 설정·검증·성능](Documentation/OceanMaxHeight.md). 아래 기록의 경계 추정 방식은 이전 구현이다.

- 2026-11-30: 컬링 진단 시스템 제거 후 Play/Profiler 12개 캡처로 재측정했다. 현재 16m의 GPU는 pitch 30°/65°에서 20.16/19.80ms, 컬링·제출 CPU는 .40/.39ms였다. 제출 타일 수는 이전과 같았다. 대조군도 세션 간 GPU 시간이 변해 진단 제거의 성능 효과는 단정하지 않는다. 기본 16m 유지. [제거 범위와 재측정](Documentation/OceanNoDiagnosticsRetest.md).

- 2026-11-30: 사용자 요청으로 실제 Play/Profiler 비교를 수행했다. 강도별 도달 가능한 Profile 범위와 타일별 접촉·항적 범위로 컬링 높이를 수정했다. 16m/8m, 카메라 두 각도, 두 반복의 최종 12개 기록에서 8m는 CPU 비용이 증가하고 GPU 효과가 각도별로 달라 기본 16m를 유지했다. GPU 높이 대조 396,294개 표본에서 경계 초과 0개. 항적이 겹치는 타일의 큰 보수적 경계는 남아 있다. [측정 조건·수치·한계](Documentation/OceanBoundsMeasurements.md) 참조. 이전의 ‘실행 미실시’ 기록은 당시 상태다.

- 2026-11-30: 임시로 추가했던 컬링 진단 표시를 사용자 요청으로 제거했다. Scene 경계 색상·Overlay·스냅샷·설정 메뉴·Inspector 항목과 Scene 직렬화 설정을 삭제했다. 실제 컬링·LOD·상호작용 경계 계산은 유지했다.

**이전 최종 검토 기록(2026-11-30):** 사용자 확인에서 Scene/인게임 LOD는 동작하는 것으로 보이나 Profiler 성능은 이전과 유사했다. 최종 검토에서 발견한 Skybox 카메라 연결 누락, 고정 32m 컬링 경계, 비활성 Renderer 중복 업로드를 수정했다. 실제 이동 카메라를 지정하고, 텍스처·활성 이력 기반 변위 상한과 추가 .5m 여유로 별도 컬링 경계를 사용한다. 거리별 품질은 변위 전 기저 경계로 판정한다. 형상 원거리 48m, 픽셀 감쇠 14~22m/26~34m, guard 1m/hysteresis 2m를 임시 적용했다. 코드·참조 확인 및 저장 완료이며, 성능 재측정과 결과 분석은 사용자가 진행한다. [검토 수정과 변경값](Documentation/OceanReviewFixes.md) 참조. 아래 단계별 기록의 이전 수치·미수정 상태는 당시 기록이다.

최종 설계는 공통 Wave Field와 복수 Ocean 표시 영역, 공통 TileMesh GPU 인스턴싱, CPU 프러스텀 컬링, 거리별 테셀레이션·픽셀 품질 조절이다. 설계 전체의 구현 완료를 의미하지 않는다.

- 첫 분할 작업: DwtOceanClock에 공통 시간 전달 API를 추가했다. DwtWaterInteractions의 접촉·항적 PropertyBlock 작성을 별도 함수로 분리하고, 추가 렌더링 소비자가 시간·좌표·접촉·항적을 받아갈 수 있는 API를 추가했다.
- 첫 분할 당시 기존 단일 Renderer도 분리한 접촉·항적 작성 경로를 사용했다. 이후 다섯 번째 분할에서 실제 데이터 소유권을 독립 Wave Field로 옮겼다.
- 두 번째 분할 작업: 현재 DeckTransitionStage에 DwtOceanRegion과 공통 OceanTile16 메시를 연결했다. 128×128m 범위를 16m 타일 8×8개로 표시하며, 카메라별 CPU 프러스텀 컬링 후 Graphics.RenderMeshInstanced로 제출한다. 개별 타일 오브젝트·Renderer는 없다. 에디터 미리보기도 같은 경로를 사용한다. 실내 수면 숨김은 기존 Zone의 forceRenderingOff 상태와 연결했다.
- 기존 MeshRenderer는 데이터·가시성 어댑터와 복구용으로 보존한다. 원본 OceanOnly는 변경하지 않았다. 두 번째 분할 당시 타일은 .5m 고정 격자였으며, 이후 테셀레이션과 픽셀 품질을 연결했다.
- Unity C# 컴파일 실패 없음과 셰이더 진단 오류 없음, SceneCamera의 61개 가시 타일/1회 API 제출을 확인했다. 실행 테스트·성능 측정은 하지 않았다. 실내외 전환·상호작용 회귀 통과는 아직 선언하지 않는다.
- 세 번째 분할 작업: 현재 Ocean에 거리 기반 동적 테셀레이션을 연결했다. 4m 기본 패치 메시에서 카메라 거리에 따라 목표 간격을 .5m→2m로 조절한다. 공유 변의 월드 좌표로 분할 계수를 계산하고, Domain 변위의 필터도 공통 월드/카메라 함수로 처리한다. Forward와 Depth에 같은 경로를 사용하며 두 인스턴싱 패스의 명시적 컴파일 진단 오류 없음 확인. 실시간 폴리곤 수·경계 외관·성능은 미측정이다. [테셀레이션 적용 기록](Documentation/OceanTessellation.md) 참조.
- 테셀레이션 미지원/비활성화 시 .5m 고정 격자 인스턴싱으로 복귀한다. 근·원거리와 분할 상한은 임시 그래픽 조정값이다. 기존 수면 Compute 질의와 픽셀 계산 품질은 유지한다.
- 네 번째 분할 작업: CPU가 카메라마다 타일의 최근접 거리로 High/Medium/Far를 분류하고 품질별로 인스턴싱 제출한다. 픽셀 파도 합성을 5/3/2성분으로 분리했으며 중거리 물보라, 원거리 픽셀 접촉·항적·거품 계산을 제외한다. 월드 위치의 연속 감쇠, 타일 guard 거리, 품질 하락 히스테리시스를 연결했다. 선박 Compute 질의와 geometry 변위는 유지한다. [픽셀 LOD 적용 기록](Documentation/OceanPixelLOD.md) 참조.
- 두 셰이더×세 품질의 Forward/Depth instancing 패스 최종 컴파일 진단 오류·경고 없음 확인. 편집 모드 SceneCamera에서 Medium 20/Far 41 타일을 2회 API 제출한 것을 관찰했다. Play/시각 경계/성능/빌드는 미검증이다. 픽셀 LOD는 Inspector에서 독립적으로 끌 수 있다.
- 다섯 번째 분할 작업: 현재 호스트에 Renderer 없는 DwtWaveField 하나를 배치했다. 시간·접촉·항적·Compute 질의를 이 필드로 옮기고 Ocean·선박·접촉 객체를 연결했다. 여러 표시 영역이 같은 Field와 OceanQuality 프로필을 공유할 수 있게 했다. 기존 DwtWaterInteractions/Clock은 호환 어댑터로 보존한다. 이전 Scene 파일은 변경하지 않았으며 해당 호환 경로의 Play 회귀는 미실행이다.
- 인접 Ocean 영역 생성 도구와 경계 검사, 같은 바다의 중복 배치 방지, Zone 외부 가시성 목록 연결을 추가했다. 서로 다른 Mesh도 같은 경계 격자를 갖추면 연결할 수 있지만 임의 위상의 자동 봉합은 포함하지 않는다. 현재 씬에는 추가 영역을 만들지 않았고, 다중 영역의 실제 시각·상호작용 테스트도 하지 않았다. [Wave Field와 다중 영역 기록](Documentation/OceanWaveField.md) 참조.
- 현재 편집 모드에서 Field 1개/Renderer 없음 및 Ocean·선박·접촉의 동일 Field 참조, 기존 테셀레이션·품질별 제출 유지, C# 컴파일 실패 없음/콘솔 오류 0개를 확인했다. 공통 품질 설정은 OceanQuality 프로필에서 조정한다.
- 여섯 번째 분할 작업: DwtOceanPlacement에 고정/대상 추종·오프셋·격자 이동을 구현하고, 현재 호스트의 기존 4m 창 추종을 이 컴포넌트로 이관했다. 선박의 중복 창 이동은 비활성화했다. 같은 그룹의 하위 영역은 함께 이동하며 서로 다른 추종 그룹의 지속 연결은 인정하지 않는다.
- UI Toolkit Inspector에서 공통 품질 프로필·영역·배치·리소스·호환 설정을 구분했다. 설정 오류와 마지막 카메라의 제출 상태를 표시하고, 다른 Ocean과의 경계 조건 확인 및 편집용 창 위치 맞춤을 제공한다. [배치·Inspector 기록](Documentation/OceanPlacement.md) 참조.
- 주요 설계 요소의 코드와 현재 호스트 연결은 마련했다. 배치/영역 참조, 선박 legacy 이동 비활성, Wave Field 독립성, 컴파일 실패 없음/콘솔 오류 0개를 확인했다. Play·Inspector 조작·시각·성능·다중 영역 회귀는 미검증이며 최종 통과를 선언하지 않는다. 기존 단계 문서는 당시 상태의 기록이다.

선박과 마을에 공통 적용할 2.5D 캐릭터 이동 기반을 만들고, Additive Scene + Zone-based Rendering Culling with Persistent Simulation 구조로 확장한다. 배경은 3D Mesh, 캐릭터는 2D Sprite이며 직접적인 Y 이동 입력은 없다. 경사 등 공간 구조에 따른 높이 변화는 허용하고 추락은 막는다.

현재 Zone만 렌더링하고 다른 공간은 검은색으로 masking하되 비가시 공간의시뮬레이션은 계속 진행한다. 1-2에서 Zone 기반을 추가했고, 1-3에서 상호작용/영역 진입에 따른 지정 도착 위치·방향 TP, 짧은 입력 잠금과 중복 전환 방지를 구현했다. 선원 AI·생활 전체가 구현되었다는 의미는 아니다.

## 마지막 커밋 이후 진행 상황 (2026-11-26)

기준 커밋은 `42ff68b` (`feat: 1-2 구현 완료 - Additive Zone 및 지속 시뮬레이션 기반`)이다. 아래는 해당 커밋 이후 현재 작업 트리에 반영한 내용이며, 아직 새 커밋으로 저장하지 않았다.

- **1-3 구현 및 사용자 통과:** DeckTransitionStage와 TransitionDeck/TransitionInterior Additive Scene을 추가했다. 단순 도형으로 갑판·실내를 구성하고, 갑판 계단에서 E로 진입, 실내 계단 영역 진입으로 갑판에 복귀한다. 동일 캐릭터를 지정 위치·방향으로 TP하며 0.35초 입력 잠금과 재진입 방지를 적용한다. 영역 진입은 로컬 Bounds 판정이다. 사용자가 1-3 통과 및 1-2 구현이 의도와 일치함을 확인했다.
- **실내외 렌더링 연결:** 실내 진입 시 Ocean 및 외부 Renderer를 제외하고 현재 공간의 사물을 표시한다. DWT 시간·수면 질의·움직이는 발판과 비가시 Zone 시뮬레이션은 유지한다. 복층 개발 Scene에서는 다른 층을 가리는 기존 검은 바닥 proxy 대신 비현재 공간 렌더링 제외와 검은 배경을 사용한다.
- **전환 구조 보완:** TP 도착점의 바닥 지지·장애물 확인, 공통 actor 이동 진입점, 환경 해제 시 외부 가시성 복원, 활성화 시 현재 Zone 반영을 추가했다. 기존 Zone 물리 설정의 검증·복구도 보완했다. 이 후속 정리 전체의 실행 회귀 통과를 별도로 선언하지 않는다.
- **개발 자원 정리:** 현재 호스트에서 Angled Drop Demo, Elliptical Hull, 비활성 기존 Main Camera, 빈 NearbyObjects를 제거했다. 원본 Ocean 작업은 보존했다. BuildSettings는 OceanOnly와 현재 갑판/실내 개발 Scene 중심으로 정리했으며 이전 개발 Scene 파일은 보존했다. 공통 Prefab 통합은 미완료다.
- **카메라 높이 드래그:** 오른쪽 드래그의 세로 입력으로 높이 각도를 조절한다. 플레이어보다 낮아지거나 플레이어와 같은 XZ 위치에 도달하지 않도록 높이·수평 거리·각도를 제한한다. 기존 회전 관성·45도 정렬을 유지하며 사용자가 카메라 동작 테스트 통과를 확인했다.
- **셰이더 및 수면 LOD:** 반사 강도가 0이면 환경반사 샘플을 생략하도록 수정했다. 현재 호스트에 128×128m 연속 격자 LOD를 적용했다. 중앙 32×32m의 0.5m 간격을 유지하고 외곽 간격을 최대 2.5m까지 늘려 정점 66,049→16,641개, 삼각형 131,072→32,768개로 줄였다. 원본 메시와 수면 상호작용 질의는 보존했다. UV2 격자 간격을 vertex DWT 필터링에 사용한다.
- **LOD 평가 및 남은 성능 문제:** 사용자가 LOD 적용 후 성능 변화가 미미하다고 보고했다. 픽셀별 DWT·접촉·항적·거품·물보라 계산량은 이번 geometry LOD로 줄지 않는다. 픽셀 계산의 거리별 품질 조절은 후속 검토 대상이며 아직 구현하지 않았다. GPU 개선량이나 병목 비율을 수치로 확정하지 않았다.
- **야외 Skybox 수정:** 갑판에서도 검은 단색 배경이 적용되는 문제 보고에 따라 Zone 전환 시 야외는 Skybox, 실내는 검은 배경으로 전환하도록 수정했다. 비활성화·환경 해제 시 기존 카메라 설정을 복원한다. 수정 후 사용자 실행 확인은 대기 중이다.

사용자가 직접 프로파일러로 확인했고 추가 테스트가 필요 없다고 지시했으므로 이후 Play 테스트·성능 재측정은 진행하지 않았다. LOD는 Editor에서 생성·적용·Scene 저장을 완료했으며, 성능 체감에 대한 사용자 보고와 Skybox 수정 후 미검증 상태를 구분한다. 상세 기록: [1-3](Documentation/Stage1_3.md), [구조·자원 검토](Documentation/FrameworkResourceReview.md), [수면 LOD](Documentation/OceanLOD.md). 상세 문서의 초기 통과 대기 표기는 아래 최신 사용자 판정으로 갱신해 해석한다.

## 분할 진행

| 작업 | 범위 | 상태 |
|---|---|---|
| 1-1 | 기본 이동·카메라 | **완료, 사용자 이동 테스트 통과** |
| 1-2 | Additive Zone·렌더링 제외·검은 masking | **사용자 통과 확인** |
| 1-3 | 상호작용/Trigger 공간 전환·TP·입력 잠금 | **사용자 통과 확인 — 2026-12-01 현재 기준 인수** |
| 1-4 | 동일 이동 기반의 선원·목적지/공간 연결 이동 | 예정 |
| 1-5 | 선박 상대 위치·공간 연결 통합 | Ocean 이동 발판 선행 구현; 단계 전체 완료 아님 |
| 1-6 | 임시 8방향 애니메이션·마을 적용·통합 확인 | 예정 |

### 캐릭터·렌더링 기반 추가 대기 항목 — 2026-12-01

`CharacterAppearanceDesign.txt`를 [기술 설계 §7](Documentation/Design/TechnicalDesign.md#7-캐릭터-외형-커스터마이징-및-렌더링)에 반영했다. **사용자 결정: 외형 시스템의 구현 시점은 미확정으로 유지한다.** 다음 1-4, 이후 1-5 및 기존 1-6 순서를 유지하며 1-6에 외형 기능을 자동 배정하지 않는다. 이번 문서 갱신은 진행 작업 중단이나 구현 착수 지시가 아니다.

| 대기 작업 | 구현·검증 범위 | 착수 조건/상태 |
|---|---|---|
| 캐릭터 외형 및 렌더링 기반 | 외형 데이터·파츠 라이브러리·Palette Swapping·Runtime Sprite Baking·공유 캐시·단일 SpriteRenderer 및 애니메이션 제어 연계 | 미구현. 사용자와 구체 시점·미정 구현 정책을 확인한 뒤 착수 |
| 임시 자산 기능 검증 | 파츠/색상 변경, 8방향·동작·프레임 정렬/합성 순서, cache hit 재사용/miss Baking, 동일 외형 공유, 이동·방향·애니메이션 중 재합성 없음 | 외형 구현 단계의 인수 기준. 현재 통과 이력 없음 |
| 정식 아트 적용 | 확정 공통 규격의 파츠 교체로 적용 | 최후 순위 유지. 기능 구현을 이 단계까지 연기하지 않음 |

현재 `ActorSpriteView`는 8방향 정지 Sprite 선택만 제공하며 동작·프레임 Animation Controller는 아직 없다. 첨부의 기존 Controller 연계 전제와 실제 구현 차이를 사용자에게 확인했고, 함께 구현할 단계는 확정하지 않았다. 세부 미정 사항과 정합성 근거는 [추가 검토 기록](Documentation/DesignAlignmentReview.md#10-캐릭터-외형-추가-정합성-검토--2026-12-01)을 참조한다.

## 1-2 구현 완료 및 통과 조건

2026-11-26 업데이트: 사용자가 1-3 통과 및 1-2 의도 일치를 확인했다. 아래 보류 내용은 이전 평가 기준의 기록이다. 이후 구조·자원 정리는 [FrameworkResourceReview.md](Documentation/FrameworkResourceReview.md)에 기록한다. GPU 성능 수치를 측정했다는 의미는 아니다.

당시 사용자 결정은 **1-2 구현 완료, 통과 판정 보류**였으며, 이후 1-3 사용자 통과와 함께 보류가 해제되었다. 다음 항목은 당시 평가 기준을 보존한 기록이다.

구현 범위는 복수 Additive Zone, 현재 Zone의 렌더링과 비현재 Zone의 검은 masking, 지속 시뮬레이션 기반이다. 물리 동기화 단일화, kinematic Zone Collider 구성, 로딩 실패·중단·재활성화 및 입력/Scene 소유권 복구도 반영했다.

**통과 여부는 1-3의 갑판 전환과 실내 진입 구현 후 다음 항목으로 평가한다.**

- 갑판과 실내의 공간 전환 및 영역 구분이 올바르게 동작하는가.
- 실내 진입 시 WaterShader가 비활성화되는가.
- 현재 공간의 내부 사물들이 누락이나 잘못된 가림 없이 올바르게 렌더링되는가.
- 공간 전환에 따른 렌더링 제외와 최적화가 실제로 적용되는가. 검은 masking의 외관만으로 최적화 통과를 판단하지 않는다.

렌더링 최적화·실내외 판정·정확한 영역 분리는 1-3에서 함께 검토한다. 비가시 Zone의 시뮬레이션 지속 원칙은 유지한다. 상세 구현·확인 기록은 [Stage1_2.md](Documentation/Stage1_2.md)를 참조한다.

## 1-1 완료 내용

- Editor에 저장한 단순 도형 바닥·벽·경사 및 임시 8방향 Sprite.
- 월드 XZ축에 고정된 8방향 이동과 대각선 속도 정규화.
- 카메라→주시 대상의 XZ 방향을 8구간으로 판정하여 입력 방향 매핑.
- 오른쪽 드래그 카메라 회전, 해제 후 관성 감속 및 가장 가까운 45도 각도로 부드러운 정렬.
- 드래그·관성·정렬 중 이동 차단, 정렬 완료 후 입력 매핑 갱신.
- 바닥 지지 및 캡슐 질의로 벽 제한·경사 추종·추락 방지.
- 별도 Ocean 이동 발판: 기존 DWT 높이·기울기 질의로 수면 반응, 작성된 항적, 시험 전진/회전, 발판 위 상대 위치 유지.
- 발판 기준 지지/충돌 판정. 기존 Ocean·선박 원본은 보존.

현재 캐릭터는 방향 화살표 Sprite로 표현하며 이동 시 노란색이다. 대기/보행 애니메이션 프레임과 정식 아트는 아직 구현하지 않았다. 캐릭터 간 밀어내기는 현재 범위 밖이다.

## 실행과 조작

- `Assets/Scenes/DeckTransitionStage.unity`: 1-3 갑판/실내 개발 공간. 갑판 중앙 계단에서 E 진입, 실내 중앙 계단 영역에서 자동 복귀. [1-3 기록](Documentation/Stage1_3.md) 참조.

- `Assets/Scenes/MovementStage.unity`: 정적 공간 이동 기준 Scene.
- `Assets/Scenes/OceanMovementStage.unity`: 수면 위 움직이는 발판 Scene.
- `Assets/Scenes/OceanOnly.unity`: 기존 수면·선박 작업.
- `Assets/Scenes/ZoneStage.unity`: 1-2 개발 Host. ZonePort/ZoneStarboard를 런타임 Additive 로드한다. [1-2 기록](Documentation/Stage1_2.md) 참조.
- 이동: 기존 `Player/Move` 바인딩(WASD/게임패드).
- 카메라: 마우스 오른쪽 버튼 드래그.
- Ocean 발판의 travelSpeed/turnSpeed를 0으로 설정하면 수면 상하·기울기 반응만 확인할 수 있다. 자동 전진·회전 값은 개발 확인용이며 게임 항해 규칙이 아니다.

Scene을 단독으로 연다. Editor에 Play 시작 Scene이 명시되어 있으면 실행할 Scene으로 지정한다. `Great Voyage/Open Movement Stage` 메뉴는 정적 Scene과 Play 시작 Scene을 함께 지정한다. BuildSettings의 기존 OceanOnly 목록은 유지했다.

## 검증 기록

- Unity 컴파일 및 Scene 연결 확인, 누락 스크립트 0개.
- 사용자: 초기 이동 테스트 통과.
- 사용자: Ocean 이동 환경 구성 및 카메라 관성·8방향 입력 수정 이후 이동 테스트 통과.
- 사용자: 1-2 구현 완료. 통과는 보류하며 위 조건에 따라 1-3에서 평가.
- 사용자: 이후 1-3 통과, 1-2 의도 일치 확인으로 보류 해제.
- 사용자: 카메라 높이 드래그 동작 테스트 통과.
- 사용자: 수면 LOD 적용 후 성능 변화 미미 및 야외 Skybox 문제 보고. Skybox 수정은 반영했으나 실행 확인 대기.
- 자동 PlayMode 테스트나 빌드 통과를 의미하지 않는다. 후속 실행 테스트는 인계 지침에 따라 사용자에게 요청한다.

## 문서와 브랜치

1단계 브랜치: `stage-1-space-and-movement`. 이 브랜치에서 분할 진행하며 완료 단위를 main에 반영한다.

- [게임 규칙](Documentation/Design/GameDesign.md)
- [기술 설계](Documentation/Design/TechnicalDesign.md)
- [개발 인계 지침](Documentation/Design/AgentHandoff.md)
- [1-1 구현 기록](Documentation/Stage1_1.md)
- [Ocean 이동 발판](Documentation/OceanMovementStage.md)
- [프로젝트 현황](Documentation/UnityProjectContext.md)
- [수면 공간 LOD 적용 기록](Documentation/OceanLOD.md) — 카메라 높이 드래그 사용자 통과 후 적용. LOD 실행 검증은 미실시.

설계 원문 이후 사용자가 확정한 규칙은 README와 최신 작업 기록을 우선 참조한다. 초기 정합성 감사는 당시의 정적 분석이며, 이후 완료된 구현과 사용자 설명으로 정정된 선박 상태를 대체하지 않는다.

- 2026-11-30: Max Height를 실제 파고에 비례하도록 수정. 편집용 수면 Material을 하나로 통합하고 독립 템플릿/전역 MaterialEditor 제거. GPU 파고·조회 일치 및 실제 색상 렌더 확인. [상세](Documentation/OceanMaterialAndHeight.md).

- 평균 파고 구조 적용: 골–마루 평균의 GPU 보정, 선형 높이 배율, 독립 컬링 경계. 기존 Max Height 포화 방식 대체. [현재 기준](Documentation/OceanAverageWaveHeight.md).

- 현재 확정: Wave Height Scale로 기준 DWT 높이에 배율만 적용. 평균 파고 측정·보정 메뉴 제거. [현재 높이 설정](Documentation/OceanAverageWaveHeight.md).

- Ocean 배치 루트 통일, 현재 Fixed 배치 적용, 전체 영역 선택 Gizmo 및 Frame bounds 추가. 미사용 과거 메시 4개와 구형 LOD/비교 도구 제거. [상세](Documentation/OceanSceneAuthoring.md).

- 2026-12-01: 이동 레이어 복구, Zone 초기 판정 직전 위치 동기화, 수면 조회의 컬링 경계 의존 제거, 타일별 항적 경계 적용. [검증과 남은 측정](Documentation/OceanRegressionFixes.md).

- 픽셀 비용 비교: 현재 Scene에 OceanFlatPixelTest.mat 적용. _DWT_FLAT_TEST 변형은 Fragment에서 WaterColor 단색만 반환하며 기존 정점/테셀레이션/Depth/파도 변위 및 LOD 제출 구조를 유지한다. 원본 DynamicWaveTrains.mat 보존. 복원은 Ocean Wave Field의 Material과 Ocean MeshRenderer의 Material을 원본으로 변경한다. 세 품질 tier의 테스트 keyword 활성 및 Shader 오류 없음 확인. 성능 수치는 사용자 측정 예정.

- CS 수면 캐시 첫 적용: 기본파/상호작용 2개 논리 맵, 렌더링 및 선박 기본파 조회 공유. 현재 160m/256 해상도, 범위 밖 기존 계산. 품질·성능 최종 검증 미완료. [현재 구현과 제한](Documentation/OceanComputeMaps.md).

- Domain/Vertex 기본 노멀 + PS Wave Detail Normal 2회 샘플링 적용. 기존 DWT 잔물결 및 Foam 판정 유지. [설정·검증](Documentation/OceanWaveDetail.md).

- Foam 발생 분포 첫 단계 및 유기적 Detail 혼합 적용. Detail 조회 2회 유지, alpha 혼합 마스크 재사용. [설정·검증](Documentation/OceanFoamDistribution.md).

- Foam 밀도 역전 수정: 경사 강조를 제거하고 swell 마루 중심의 양방향 감쇠 적용. 불필요한 경사 임계값 제거, Density/Spread로 조절. [상세](Documentation/OceanFoamDistribution.md).

- 공통 Grid 첫 분할 정정: Unity Scene 편집 도구를 제거하고 인게임 선내 편집 진입/종료, 선박 고정, 현재 Zone Grid 표시와 Cell 선택 미리보기를 적용했다. Tab/화면 버튼으로 진입, Tab/Esc로 종료. 사용자 실행 검증 대기. 장비 배치·점유·충돌은 다음 분할. [사용법](Documentation/ShipGridAuthoring.md).


## 2026-12-03 — 가구 식별·공통 선택·복원 기반

- `FurnitureDefinition.TypeId`로 종류를 식별한다. 기존 `furnitureId` 직렬화 데이터는 `FormerlySerializedAs`로 유지한다. `FurniturePlacement.InstanceId`는 신규 배치 시 생성하며 이동·회전·복원 시 유지한다. 현재 Scene의 초기 배치 두 개에는 개별 ID override를 저장했다.
- `FurnitureCatalog.asset`에 Crate/L 가구를 등록하고 ShipCellGrid에 연결했다. Q/E 목록도 Catalog를 사용한다. 종류 ID/Prefab/Footprint/중복 Cell/CenterCell을 검증하며, 빌드 시 Catalog와 Scene의 owner_id/instance_id 누락·중복을 거부한다.
- 일반 플레이와 편집모드는 `FurnitureSelection.Pick/Select`를 공유한다. 일반 플레이에서는 클릭으로 선택, 편집모드에서는 선택 후 기존 이동·회전·제거 명령을 실행한다. 비가시 Zone은 선택에서 제외하고 현재 Zone의 앞쪽 지형은 선택을 차폐한다. 배치면 계산은 선택 판별과 분리했다. 선택 변경 이벤트가 이후 UI/사용 명령의 연결점이며, 사용 UI나 선택 강조 표현은 이번 범위가 아니다.
- `CaptureLayout/ValidateLayout/TryRestoreLayout` 경로를 추가했다. version/owner_id 및 가구별 type_id/instance_id/zone_id/로컬 Anchor/회전만 기록한다. 월드 위치와 점유 Cell은 저장하지 않는다. 복원은 전체 검증→비활성 객체 준비→기존 배치 교체 순서다. 미등록 종류, 중복 ID, 잘못된 Zone/Cell/회전, 점유 충돌은 기존 배치를 유지하고 오류를 반환한다.
- 배치 가능 판정은 유효 Cell·소속 Zone·점유만 사용한다. Collider 겹침 및 플레이어 겹침 제한은 추가하지 않았다. 복원 시 편집 중 상태와 선택을 해제하고, 복원 가구의 Zone 가시성과 로컬 부모를 적용한다.
- 검증: Unity 컴파일 오류 없음. 임시 객체를 이용한 Edit Mode 데이터 검증에서 초기 등록, JSON 왕복, 잘못된 종류/ID/Cell/Zone/owner/version/겹침 거부, 검증 실패 시 기존 데이터 유지, 자기 점유 재배치, ID 및 로컬 좌표 유지 통과. 실제 Play Mode 조작과 객체 교체 복원은 사용자 검증 대기. 디스크 Save/Load·슬롯 UI·개별 가구 사용 기능은 이후 단계다.
- 재검증 메뉴: `Great Voyage > Furniture > Validate Catalogs`, `Validate Placement Data`. 구현 계약은 `Documentation/FurnitureFoundation.md` 참조.

## 2026-12-03 — 마지막 커밋 이후 구현 저장 및 설계 확정

기준 커밋: `11c2606` (1-3 통과). 이번 저장 범위:

- 인게임 가구 편집 진입/종료, 현재 공간 Grid 표시, 배치 Preview, Q/E 종류 선택, 배치·집기·90도 회전·제거.
- Platform Prefab별 복수 분리 Grid 영역과 베이크된 유효 Cell, 공통 선박 로컬 좌표, 가구 Prefab별 CenterCell/Footprint/Collider.
- Cell만을 이용한 배치 가능 판정, 자기 점유 제외, 플레이어 겹침 허용, 기울어진 선박의 배치 좌표 및 초기 가구 등록 정리.
- 플레이어 벽 슬라이드, 장비 충돌 레이어, 편집 입력 잠금, Scene View의 플랫폼 확인 도구.
- Zone Transform 동기화 및 초기 다중 Scene 로딩 시 중복 Zone/고립된 가구 발생 수정.
- type_id/instance_id, Catalog, 공통 선택 및 배치 데이터 검증/일괄 복원 기반. 현재 구조 반영에 대한 **사용자 테스트 통과** 확인. 앞선 절의 사용자 검증 대기는 이번 확인으로 갱신한다. 에이전트가 모든 Play Mode 복원 예외를 직접 검증했다는 의미는 아니다.
- 함께 보존하는 기존 문서 변경: 캐릭터 외형 설계와 구현 시점 미확정 기록.

새 설계만 반영한 항목: 편집모드 전체 게임 시간 정지, 실제 Collider 기반 길찾기, 공간 연결 경로/경유지/Context Steering, 배치 변경 이벤트와 편집 종료 시 내비게이션 갱신. 이 기능들은 아직 구현 완료가 아니다. 상세 계약은 TechnicalDesign §3.3~3.7을 따른다.

이번 저장 작업에서는 런타임 코드를 추가 변경하지 않았으며, 기존 컴파일·데이터 검증과 사용자 테스트 통과를 인수 근거로 사용한다. 다음 단계는 1-4 선원 이동을 위한 공통 정지/변경 기록 기반 및 한 공간 내비게이션 검증이다.

## 2026-12-04 — 편집모드 공통 시간 정지 적용

- GameTime.Pause()의 소유별 IDisposable 정지 토큰으로 편집 진입/종료를 연결했다. 중첩 정지는 마지막 소유자가 해제될 때 이전 배율로 돌아간다. 진입 전 이미 timeScale=0이었다면 종료 후에도 정지를 유지한다. 후속 정지 기능은 timeScale 직접 대입 대신 이 공통 API를 사용한다.
- GameTime.DeltaTime으로 플레이어·선박·Ocean 시간을 연결했다. Unity의 배율 시간/FixedUpdate 물리도 정지한다. 수면 GPU 조회 결과의 시뮬레이션 반영은 재개까지 보류하고, 파도/항적 시간은 고정한다. 카메라 회전·관성은 unscaledDeltaTime을 사용해 편집 중 동작한다. 렌더링/편집 입력/Preview는 유지한다.
- Trigger와 공간 이동 명령은 정지 중 진행하지 않는다. 편집 종료·비활성화·진입 실패 시 편집 소유 토큰을 해제하고, Play 종료/스크립트 재로드 시 정지 토큰을 정리한다.
- 기존 PlayerCameraMovement/OceanMovingPlatform의 PlacementEditing 속성, 이전 개별 잠금 저장값, ShipPlacementMode의 플랫폼 참조 및 설정 도구 인자를 제거했다. 사용하지 않는 Preview box 계산/Cell 집합도 제거했다.
- 경로 재탐색·NavMesh·변경 이벤트는 이번 작업에 추가하지 않았다. 현재 편집 종료는 편집 상태를 닫고 자신의 정지 토큰을 해제한다.
- 검증: Unity 컴파일 오류 없음. Edit Mode에서 중첩 정지, 중복 해제, 이전 배율 복원, 기존 정지 유지 통과. 실제 인게임 편집/카메라/파도 정지·재개는 사용자 실행 검증 대기다.

## 2026-12-04 — 갑판 내비게이션·경유지 생성

- 공통 시간 정지 수정은 사용자 테스트 통과.
- 갑판 한 공간에 Collider 기반 로컬 NavMesh와 경유지 질의를 연결했다. 가구 Cell은 이동 장애물로 변환하지 않는다. 플레이어 신체 규격을 사용한다.
- 배치 변경 이벤트, 변경 없는 재배치/종료의 갱신 생략, 편집 종료 시 정지 상태에서 갱신, 실패 시 편집 유지와 이전 데이터 보존을 적용했다. 복원도 동일한 변경 경로에 연결했다.
- F6으로 이동 영역 표시, 마우스 위치에서 1/2로 시작점/목적지 지정. 경로 상태와 순서가 있는 경유지를 표시한다. 선박 이동·기울기 때문에 재생성하지 않는다.
- Unity 컴파일 및 임시 플랫폼에서 네이티브 NavMesh 경로 검증 통과: U자 우회, 좁은 통로, Collider/Cell 분리, 로컬 좌표 유지, 기울어진 상태 재생성, 변경 이벤트/실패 복구/자원 해제. 인게임 표시·편집 종료 동작은 사용자 검증 대기.
- 선원 이동, Context Steering, 공간 연결 경로는 아직 구현하지 않았다. 이번 단계는 1-4 전체 완료가 아니다. 사용법과 제한: [갑판 내비게이션](Documentation/LocalNavigationStage.md).

- 2026-12-04 경로 미표시 수정: NavMeshPath를 MonoBehaviour 필드 초기화에서 생성해 Unity 예외가 발생하던 것을 OnEnable 초기화로 변경했다. 실제 Play Mode의 경로 계산과 Game 카메라 경로선 표시를 확인했다. 상세는 LocalNavigationStage.md 참조.

## 2026-12-06 — 배·공간·통로 제작 정의 1단계

- ShipDefinition 컴포넌트를 가진 TestShip.prefab에 공간 타입 → 공간 Prefab 목록을 구성했다. ShipSpaceDefinition은 각 공간 타입을 선언한다.
- ZonePortal에 자신의 ID, 목적 공간 타입, 목적 통로 ID와 자기 도착 위치·방향을 추가했다. UI Toolkit Inspector에서 배 전체 연결 검증과 오류 목록을 제공한다.
- 예제는 Deck/MainStairs ↔ LowerDeck/MainStairs. 기존 실행 설정은 별도 Foldout에 구분했으며 2단계 런타임 전환 때 제거한다. 아직 새 배 정의로 로딩하거나 이동하지 않는다.
- 컴파일 및 누락/중복/타입 불일치/잘못된 도착 위치/Scene 참조 거부, 복수 통로 연결 검증 통과. 제작 UI 사용자 확인 대기.
- 사용법: [배 정의 제작](Documentation/ShipDefinitionAuthoring.md). 다음은 2단계 실제 공간 생성·포탈 연결 전환이다.

## 2026-12-06 — 제작 정의의 런타임 전환 (2단계)

- ZoneSceneLoader가 ShipDefinition의 공간 Prefab별 Additive Scene을 생성하고, 같은 배 안에서 목적 공간 타입 + 통로 ID를 연결한다. 기존 Scene 경로 로딩과 포탈 목적 좌표 필드를 제거했다.
- DeckTransitionStage의 carrier 아래 TestShip 정의 Prefab을 배치하고 로더와 연결했다. 이전 갑판/실내 씬을 닫고, 편집 전용 공간 미리보기로 교체했다. 미리보기는 저장/빌드하지 않으며 Play 진입 전에 제거한다.
- GetInstanceID 사용으로 발생했던 컴파일 오류는 GetEntityId 사용으로 해소했다. Unity 컴파일 및 Play 초기화 Ready, 공간/가구 중복 없음, 양방향 층 전환 API 확인 완료. 키 입력·배치 회귀의 사용자 테스트는 대기한다.
- 공간 Prefab과 미리보기 사용법: [배 정의 제작](Documentation/ShipDefinitionAuthoring.md). 모든 공간 NavMesh 및 공간 간 경로 탐색은 다음 단계다.
## 2026-12-06 — 배·공간 코드 책임 정리

- ShipDefinition/ZonePortal의 Custom Inspector와 버튼 제거. Unity 기본 Inspector를 사용한다.
- ShipDefinitionValidator로 제작 검증을 분리하고, ShipSpaceRuntime이 배별 Scene 수명 및 Zone/통로 인덱스를 소유하도록 변경했다. 로더는 초기화·이동·표시 전환을 조정한다.
- 반복 통로 검색과 목적 Zone 탐색을 인덱스/캐시로 변경하고 일회성 ShipRuntimeSetup을 제거했다. 최근 배·공간 영역을 정리했으며 전체 게임 코드의 리팩터링은 아니다.
- 검증: Unity 컴파일/정의 검사, 배별 통로 분리, 양방향 층 전환 API, 비활성화→즉시 재활성화 시 기존 공간 유지 및 중복 없는 재생성 통과. 최종 Console 오류 0.

## 2026-12-07 — R0 정적 전수 감사

- C# 73개 파일별 판정, 자산 156개와 참조 간선 585개, 현재 Scene/Prefab 5개의 컴포넌트 참조 481개 조사. 현재 Scene/Prefab Missing Script 0. 코드·Scene·자원 수정/삭제 및 Play/Build/Profiler 실행 없음.
- [감사 결과·목표 구조·회귀 검사표](Documentation/R0AuditReport.md), [파일별 판정](Documentation/ScriptReviewInventory.md), [자원 처리 목록](Documentation/R0AssetDecisions.csv).
- 다음은 R1-A: 유지할 검증/생성기의 구형 Setup 의존부터 분리하고 독립 폐기물을 정리한다. 현재 수면/이동 기능의 재구현 또는 신규 선원 기능 착수는 아니다.
