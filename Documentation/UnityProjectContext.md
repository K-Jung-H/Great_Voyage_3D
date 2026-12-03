# Great_Voyage_3D 프로젝트 기준 및 현재 상태

2026-12-01 최신 기준: README에 따라 **1-1~1-3 및 바다 표현 사용자 통과**, 다음은 1-4이다. 아래 통과 보류/구현 대기 문구는 과거 기록이다. 캐릭터 외형 명세는 `Design/TechnicalDesign.md` §7에 반영했고 README 및 `Design/AgentHandoff.md`의 기반 대기 항목으로 등록했다. 사용자 확인 결과 **외형 구현 시점은 미확정**이며 기존 1-6에 자동 배정하지 않는다. `ActorSpriteView`의 단일 Renderer/8방향 선택은 존재하지만 동작·프레임 제어 및 외형 Baking/Palette/공유 캐시는 미구현이다. 검토 기준 `11c2606`; 상세 근거·미정 사항은 `DesignAlignmentReview.md` §10을 따른다. 기술·인계 문서는 이번 추가로 다운로드 원본의 동일 사본이 아닌 갱신 문서가 되었다. 이번 작업은 문서 갱신만 수행했다.

최신 사용자 판정: **1-2 구현 완료·통과 보류**. 1-3 갑판 전환/실내 진입 이후 WaterShader 비활성화, 내부 사물 렌더링, 영역 분리 및 최적화로 통과 여부를 평가한다. 루트 README의 통과 조건을 우선 참조한다.

1-2 후속 지시: 렌더링 최적화/실내외·영역 판정은 1-3에서 검토. 중복 물리 Sync 제거, Zone kinematic compound body, 표식 시간/pose 분리, 실패·재활성화·Scene 소유권/입력 복구를 보완했다. Stage1_2.md의 비렌더 구조 보완 절 참조. Play 회귀 및 실패 경로 테스트는 아직 미실행이다.

최신 구현: **1-2 Zone 기반 추가, 실행 검증 대기**. ZoneStage + ZonePort/ZoneStarboard Additive 로딩, Renderer 제외/검은 footprint, 지속 물리 표식. [Stage1_2.md](Stage1_2.md) 참조. 현재 브랜치는 stage-1-space-and-movement. TP/선원은 다음 범위.

현재 상태: **1-1 완료, 사용자 이동 테스트 통과**. 카메라 관성·45도 정렬과 입력 매핑 수정까지 반영되었다. 단계 전체 및 Zone/TP는 미완료. 최신 기준은 루트 README.md를 참조한다.

최신 추가: 사용자가 1-1 이동/카메라 실행 검증 통과를 확인했다. 다음 승인 작업으로 움직이는 Ocean 발판 환경을 구성했다. [OceanMovementStage.md](OceanMovementStage.md) 참조. 현재 개발 Scene은 OceanMovementStage이며 해당 동적 환경의 Play 검증은 미실행이다.

최신 작업: 사용자가 분할 구현을 승인했다. 현재는 **1-1 기본 이동·카메라**이며 [Stage1_1.md](Stage1_1.md)를 우선 읽는다. 아래 분석 전용 범위/미구현 목록은 최초 감사 시점의 기록이다. 수면과 선박은 사용자가 완료한 기준선이다. Elliptical Hull을 게임 공간으로 재사용하지 않는다.

분석일: 2026-11-25 (Asia/Seoul). 저장소: `D:/Great_Voyage/Great_Voyage_3D`.
분석 기준: `main`, `5d507d37d25ef8e124dddfdee14b785553863f2f`. 분석 시작 시 작업 트리 clean.

## 작업 및 설계 기준

- 현재 사용자 요청은 문서 분석, 구현 감사, 정합성 검토 및 로드맵 보고이다. 전체 게임 구현 착수가 아니다.
- 사용자는 기존 Great_Voyage 개발 중단, Great_Voyage_3D를 메인 프로젝트로 지정하고 현재 수면 로직을 구현 완료 상태로 전달했다. 이를 기준선으로 보존한다. 이번 감사의 실행 미검증은 사용자 완료 판단을 취소하는 의미가 아니다.
- `Design/GameDesign.md`: 계승할 콘텐츠·진행 규칙. `Design/TechnicalDesign.md`: 신규 3D 기술 요구. `Design/AgentHandoff.md`: 개발 순서·검증 지침. 다운로드 원본과 동일한 사본이다.
- 인계 문서의 “구현 중”은 이전 시점 정보이고, “명확한 수정 진행”은 이번 사용자의 분석 전용 범위를 확대하지 않는다.
- 기존 2D 프로젝트는 형제 폴더 `../Great_Voyage`. 그 폴더의 AGENTS.md, 구현 구조, 완료 이력을 신규 프로젝트에 적용하지 않는다. 신규 루트 및 자산 검색에서 적용할 AGENTS.md는 발견하지 못했다.
- 테스트 실행은 인계 문서에 따라 사용자에게 명시적으로 요청한 후 진행한다. 이번에는 테스트·Play Mode·빌드·패키지 변경을 수행하지 않았다.

## 확인된 환경

| 항목 | 저장소 근거 |
|---|---|
| Unity | ProjectVersion: 6000.6.4f1 |
| 렌더링 | URP 17.6.0; QualitySettings의 PC/Mobile pipeline 할당. GraphicsSettings의 기본 pipeline은 null이므로 이 값만으로 Built-in이라고 판단하면 안 됨 |
| 입력 | Input System 1.20.0, activeInputHandler=1; 시험 컨트롤러는 Keyboard 직접 사용 |
| UI | uGUI 2.6.0 설치; 게임 UI Frame은 아직 없음 |
| 도구 | com.unity.pipeline 1.0.1 설치; Unity MCP 도구 노출 확인, 실행 중 Editor 연결 및 미저장 상태는 이번에 확인하지 않음 |
| 테스트 | lock에 Test Framework 1.8.0; 자체 test asmdef 없음; DwtValidation은 별도 Editor 검증 유틸리티 |
| 네트워크 | 자체 네트워크 게임 구현 및 관련 직접 의존성 발견하지 못함 |

## 구조와 진입점

- BuildSettings의 유일한 활성 Scene: `Assets/Scenes/OceanOnly.unity`. SampleScene은 보존됨.
- OceanSurface_DWT: MeshRenderer + MeshFilter + DwtOceanClock + DwtWaterInteractions.
- Elliptical Hull: WaterInteractor(Wake) + WakeTestHullController. Angled Drop Demo: WaterInteractor(Contact). 실제 게임 선박/플레이어로 간주하지 않는다.
- `Assets/Ocean/DWT/Runtime`: 런타임 스크립트 4개. `Shaders`: 공통 HLSL, URP Shader, 접촉·검증 Compute.
- `Assets/Editor`: Scene/데이터 생성 및 검증 도구. Setup 도구를 실행하면 자산을 변경할 수 있으므로 감사 중 실행하지 않는다.
- 자체 asmdef 및 prefab 없음. 런타임은 Assembly-CSharp, Editor는 Assembly-CSharp-Editor. 네임스페이스 GreatVoyage.Ocean / GreatVoyage.Editor, private serialized field 및 MonoBehaviour 수명주기 중심이다.
- 데이터는 Material/Texture/Mesh 자산, Inspector 설정, 런타임 Dictionary/배열/순환 버퍼 중심. 게임 상태·저장 DTO·선원·장비 점유 데이터는 아직 없음.
- DWT 높이장은 실제 GPU vertex 변위를 만든다. 접촉/항적도 vertex 변위에 합산되지만 CPU에 돌아오는 질의는 기본 DWT 높이만 포함한다.

## 근거와 한계

전체 감사·정합성·로드맵·결정 질문은 [DesignAlignmentReview.md](DesignAlignmentReview.md)를 읽는다.
주요 근거: 세 Design 문서 전체, Runtime 4개 파일, DwtSynthesis.hlsl, DynamicWaveTrains.shader, DwtContact.compute, DwtValidation.cs, DwtWakeKernel.cs, DwtOceanSetup.cs, OceanOnly Scene/Material/Mesh, Packages 및 ProjectSettings, 기존 Documentation.
과거 DWT 검증 기록은 존재하지만 이번 실행 결과가 아니다. 기존 OceanScene.md와 DWT.md 일부 설명은 현재 코드보다 오래되었다. 현재 렌더링·성능·미저장 Editor 변경은 미확인이다.
