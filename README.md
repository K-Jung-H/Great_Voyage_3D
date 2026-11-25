# Great Voyage 3D — 1단계: 선내 공간·캐릭터

Great_Voyage_3D를 메인 프로젝트로 개발한다. 완성된 DWT 수면·선박을 보존하며, 기존 2D 구현을 이식하지 않는다. Unity 6000.6.4f1 / URP 17.6.0 / Input System 1.20.0.

## 1단계 목표

선박과 마을에 공통 적용할 2.5D 캐릭터 이동 기반을 만들고, Additive Scene + Zone-based Rendering Culling with Persistent Simulation 구조로 확장한다. 배경은 3D Mesh, 캐릭터는 2D Sprite이며 직접적인 Y 이동 입력은 없다. 경사 등 공간 구조에 따른 높이 변화는 허용하고 추락은 막는다.

현재 Zone만 렌더링하고 다른 공간은 검은색으로 masking하되 비가시 공간의 이동·AI·물리·생활은 계속 진행한다. 1-2에서 Zone 기반을 추가했다. 상호작용/Trigger 공간 이동은 지정 도착 위치·방향으로 TP하고 짧은 입력 잠금과 중복 전환 방지를 적용할 예정이며, TP는 1-3 범위다.

## 분할 진행

| 작업 | 범위 | 상태 |
|---|---|---|
| 1-1 | 기본 이동·카메라 | **완료, 사용자 이동 테스트 통과** |
| 1-2 | Additive Zone·렌더링 제외·검은 masking | **구현 완료·통과 보류 — 1-3에서 평가** |
| 1-3 | 상호작용/Trigger 공간 전환·TP·입력 잠금 | 예정 |
| 1-4 | 동일 이동 기반의 선원·목적지/공간 연결 이동 | 예정 |
| 1-5 | 선박 상대 위치·공간 연결 통합 | Ocean 이동 발판 선행 구현; 단계 전체 완료 아님 |
| 1-6 | 임시 8방향 애니메이션·마을 적용·통합 확인 | 예정 |

## 1-2 구현 완료 및 통과 조건

사용자 결정에 따라 **1-2는 구현 완료이며 통과 판정은 보류**한다. 시각적으로 문제가 없어 보인다는 확인을 기능·성능 전체의 통과로 기록하지 않는다.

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
- 자동 PlayMode 테스트나 빌드 통과를 의미하지 않는다. 후속 실행 테스트는 인계 지침에 따라 사용자에게 요청한다.

## 문서와 브랜치

1단계 브랜치: `stage-1-space-and-movement`. 이 브랜치에서 분할 진행하며 완료 단위를 main에 반영한다.

- [게임 규칙](Documentation/Design/GameDesign.md)
- [기술 설계](Documentation/Design/TechnicalDesign.md)
- [개발 인계 지침](Documentation/Design/AgentHandoff.md)
- [1-1 구현 기록](Documentation/Stage1_1.md)
- [Ocean 이동 발판](Documentation/OceanMovementStage.md)
- [프로젝트 현황](Documentation/UnityProjectContext.md)

설계 원문 이후 사용자가 확정한 규칙은 README와 최신 작업 기록을 우선 참조한다. 초기 정합성 감사는 당시의 정적 분석이며, 이후 완료된 구현과 사용자 설명으로 정정된 선박 상태를 대체하지 않는다.
