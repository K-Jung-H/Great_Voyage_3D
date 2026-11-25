# 1-2 Additive Zone·가시성·지속 시뮬레이션

2026-11-25. stage-1-space-and-movement 브랜치. **사용자 결정: 1-2 구현 완료·통과 보류.**

통과 조건은 1-3의 갑판 전환 및 실내 진입 구현 후 평가한다. 실내 진입 시 WaterShader 비활성화, 현재 공간 내부 사물의 올바른 렌더링, 정확한 영역 분리와 렌더링 최적화 적용 여부가 평가 요소다. README의 1-2 통과 조건을 따른다. 아래 미실행 기록은 검증 이력으로 유지하며 사용자 통과로 변경하지 않는다.

후속 구조 보완: 사용자가 렌더링 최적화·실내외/영역 판정은 1-3에서 검토하도록 지시했다. 아래 물리·수명 보완을 적용했으며 Play 회귀/실패 경로 검증은 아직 실행하지 않았다. 시각 확인은 사용자 확인 사항이며 지속 로직 전체의 통과 판정으로 확대하지 않는다.

## 비렌더 구조 보완

- OceanMovingPlatform은 물리 동기화 소유권을 ZoneSceneLoader에 넘긴다. Zone 환경에서는 carrier(-100) → Zone/표식 물리 pose(-50) → 한 번의 SyncTransforms → 플레이어 질의(0) 순서다. 로더가 없거나 실패/비활성화되면 발판 자체 동기화로 돌아간다. 기존 1-1 단독 Scene 동작을 보존한다.
- Zone Root에 중력·보간 없는 kinematic Rigidbody를 작성했다. 바닥·벽 4개는 2개 Zone body에 속한 compound collider다. 매 프레임 static collider Transform을 옮기는 구성을 제거했다. 표식은 별도의 kinematic body를 유지한다.
- 표식의 FixedUpdate는 논리 시간/틱만 진행한다. Zone 위치 적용 후 그 로컬 상태를 world Rigidbody pose로 변환한다. FixedUpdate의 MovePosition 목표와 Update의 선박 이동이 서로 다른 좌표 시점을 쓰던 경로를 제거했다.
- 현재는 직접 조작/질의 기반 보행과 작성된 발판 pose를 위한 구성이다. 연속적인 힘 기반 선박·물체 접촉 solver의 검증이나 성능 향상 실측으로 간주하지 않는다.
- 로더 상태를 Disabled/Loading/Ready/Failed로 구분하고 LastError 및 Retry Zone Loading 메뉴를 제공한다. 경로 중복·빌드 로드 가능 여부·초기 ID·단위 carrier scale·Zone 물리 설정을 검증한다. 아직 지원하지 않는 carrier scale을 조용히 무시하지 않는다.
- 입력은 초기 상태를 캡처해 로딩 중 잠그며, 성공 시 물리 pose 동기화 후 복원한다. 실패/비활성화 시에도 캡처했던 enabled 상태를 돌려준다. 로딩 실패 시 플레이 가능한 바닥을 보장한다는 의미는 아니며, 오류를 수정한 후 재시도한다.
- 로더가 직접 로드한 Scene만 실패/종료/비활성화 시 정리한다. 기존에 로드되어 있던 Scene은 빌려 쓰고 언로드하지 않으며 렌더링 상태도 획득 직전 snapshot으로 복원한다. 실패 시 무조건 모든 Zone을 표시하는 처리는 제거했다.
- 취소할 수 없는 비동기 로드는 세대 번호로 만료를 판정한다. 완료가 늦게 도착해도 해당 Scene을 정리하고, 재활성화는 이전 로드/언로드 완료를 기다린다. 정상 가시성 전환은 이 정리 경로에 들어가지 않는다.
- 현재 Zone 참조를 보관해 매 프레임 ID 검색용 캡처 람다를 제거했다. 새로운 로드 수명마다 구성 탐색을 한 번 수행한다.
- Report Zone Loading State 메뉴는 상태·오류·소유 Scene 수·pending 상태·물리 동기화 소유권/호출 누계를 출력한다. 정상 Zone 환경에서는 loaderSyncs가 증가하고 platformSyncs는 증가하지 않아야 한다.

정적 확인: Zone 2개, Collider 6개(Zone compound 바닥/벽 4 + 표식 2), kinematic Zone Root 2, 누락 script 0. 컴파일 실패 없음. Console의 별도 오류 2건은 Pipeline GET /api/commands 처리 중 HttpListenerResponse ObjectDisposedException으로 확인했다. Console은 지우지 않았다.

추가 실행 검증 요청 항목: 정상 이동/비가시 표식 진행 회귀, 로딩 중 로더 off/on, 준비 후 off/on, 잘못된 initial ID로 실패한 뒤 수정·Retry, 실패 전 부분 Scene 정리, 미리 Additive로 연 Scene이 종료 시 보존되는지, 동기화 카운터 소유권. 실행 전 요청이 필요한 인계 지침에 따라 아직 수행하지 않았다.

## 공간 구성

- ZoneStage: 기존 OceanMovementStage를 복사한 개발 Host. Ocean 수면·움직이는 발판·플레이어·카메라를 보존하고 복사본의 바닥/벽/경사를 두 Additive Zone의 단순 도형으로 대체했다.
- ZonePort / ZoneStarboard: 선박 공통 로컬 좌표에서 X=-3/+3에 있는 인접 구획. 로컬 원점/좌표 체계는 공통 carrier에서 유도한다. Zone의 offset은 구획 배치값이며 별도의 선박 좌표계를 만들지 않는다.
- 각 Zone은 자신의 Scene Root를 유지하며 선박 위치·회전을 따른다. Cross-Scene 부모 관계에 의존하지 않는다. 플레이어는 기존 발판의 자식이다.
- Unity 기본 공유 PhysicsScene을 사용한다. 두 공간은 실제 인접한 구획이며 Scene 분리로 충돌이 격리된다고 가정하지 않는다.
- Scene과 Zone을 일대일로 제한하는 데이터 모델이 아니다. 현재 대표 구성은 Scene마다 Zone 하나다. 장비 Region/Grid는 도입하지 않았다.

## 런타임 흐름

1. Host의 ZoneSceneLoader가 플레이어 입력을 잠시 비활성화한다.
2. 필요한 두 Scene을 Additive로 로드한다. 이미 로드된 Scene은 중복 로드하지 않는다.
3. Zone ID 중복 및 초기 위치를 확인하고 carrier 상대 위치를 적용한다.
4. 현재 Zone만 표시한 뒤 입력을 복구한다.
5. 발판 이동 후, 플레이어 이동 전에 Zone Transform과 물리 질의를 동기화한다.
6. 플레이어 이동 후 LateUpdate에서 포함 영역을 검사하여 현재 Zone을 갱신한다. 공유 경계에서는 기존 소속을 유지한다. 정의된 Zone 밖이면 마지막 Zone을 유지한다(현재 개발 공간에서는 추락 방지가 이탈을 제한한다). 실내외·복층의 실제 소속 정책은 사용자 지시에 따라 1-3에서 검토한다.

## 렌더링과 masking

- SimulationZone에 콘텐츠 Renderer와 검은 대체 Mesh를 별도로 작성했다.
- 비현재 Zone의 콘텐츠는 forceRenderingOff로 렌더링에서 제외하며, 원래 렌더러 비활성 상태를 강제로 켜지 않는다.
- 검은 Unlit footprint Mesh는 숨겨진 구획의 바닥 면적을 덮어 아래 바다가 뚫려 보이지 않게 한다. 검은 Mesh에는 Collider가 없다.
- 바다·외부 환경은 공통 표시를 유지한다. 검은 masking 적용 범위는 작성된 비현재 구획 영역이며 화면 전체 바다를 검게 칠하는 후처리가 아니다. 정식 실내의 벽/천장·입체 공간 형태에 맞춘 mask proxy는 실제 공간 제작 때 작성한다.
- Root 활성화 상태, Collider, Rigidbody, 스크립트는 가시성 때문에 변경하지 않는다. 가시성 전환 때 Scene을 언로드하지 않는다. 환경 종료 시에만 이 loader가 소유한 Scene을 정리한다.
- 런타임 신규 콘텐츠를 생성하는 시스템은 아직 없으며, 현재는 Scene에 작성된 Renderer 목록을 대상으로 한다. 후속 동적 엔티티는 소속 Zone 렌더링 목록에 등록하는 연결이 필요하다.

## 지속 시뮬레이션 확인용 표식

각 Zone의 Persistent Physics Marker는 kinematic Rigidbody와 Collider를 가진 단순 Cube다. FixedUpdate로 경과 시간/틱 수를 증가시키고, Zone 로더가 발판의 최신 위치를 적용한 후 표식 위치를 갱신한다. 보이지 않아도 같은 컴포넌트가 계속 동작하는지 확인하기 위한 표식이며 선원 AI 구현을 대체하지 않는다.
런타임 컴포넌트 메뉴 `Report Simulation State`를 선택하면 소속 Zone, 가시성, 틱 수, 경과 시간, Collider enabled를 Console에 출력한다.

## 실행과 확인 요청

현재 Editor에는 ZoneStage가 열려 있고 Play start Scene도 지정했다. 런타임 로드를 위해 BuildSettings에 Host와 두 Zone을 추가했으며 기존 첫 Scene인 OceanOnly는 유지했다. 원본 OceanOnly/OceanMovementStage/MovementStage와 Ocean 코드는 변경하지 않았다.

실행 전 정적 확인: Unity 컴파일 오류 없음, 두 Zone 자산의 누락 스크립트 0, Collider 합계 6, 마스크 Collider 제외. Play Mode 테스트는 실행하지 않았다.

사용자 실행 확인 항목:

1. 시작 후 좌측 구획만 표시되고 우측 바닥 영역이 검게 표시되는지.
2. Hierarchy에 ZonePort/ZoneStarboard가 동시에 로드되어 있고 Root가 활성 상태인지.
3. 두 공간 사이를 걸어 이동하면 표시/검은 영역이 교대하는지. 이번 개발 구획 경계 통과는 TP가 아니다.
4. 숨겨진 Zone의 표식에 두 차례 Report를 실행하면 틱 수가 증가하고 Collider가 유지되는지.
5. 다시 돌아왔을 때 표식 시간이 초기화되지 않는지.
6. 발판 전진·회전·수면 기울기 중 공간/캐릭터의 상대 위치 및 기존 카메라·입력이 유지되는지.

1-3의 계단/상호작용/Trigger TP와 잠금, 1-4의 선원 업무·경로는 미구현이다. 자동 테스트나 실제 실행 통과로 기록하지 않는다.
