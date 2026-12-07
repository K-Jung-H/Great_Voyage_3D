# 배·공간·통로 제작 및 실행 구조

2026-12-06. 제작 정의와 2단계 공간 생성·통로 연결을 포함한다.

## Inspector 사용법

1. `Assets/Gameplay/Ships/TestShip.prefab`을 선택한다.
2. ShipDefinition의 `Spaces` 목록에서 공간 타입과 해당 공간 Prefab을 지정한다.
3. 공간 Prefab 루트의 ShipSpaceDefinition에서 같은 Space Type을 설정한다. SimulationZone과 같은 루트를 사용한다.
4. 공간 안의 ZonePortal에서 자신의 통로 ID, 목적 공간 타입, 목적 통로 ID를 지정한다.
5. 각 통로의 `Arrival Local Position/Forward`은 해당 통로 Transform의 로컬 좌표다. 목적지 좌표를 출발 통로에 중복 작성하지 않는다.
6. Unity 기본 Inspector를 사용한다. 연결 정의 검증은 실행 초기화에서 수행하며, 오류 시 초기화를 중단하고 원인을 보고한다.

현재 예제:

- Deck → DeckPlatform.prefab / MainStairs → LowerDeck / MainStairs
- LowerDeck → InteriorPlatform.prefab / MainStairs → Deck / MainStairs

같은 MainStairs ID를 다른 공간에서 사용하는 것은 허용한다. 동일 공간 내부의 중복은 오류다. 연결은 방향성이 있으며 양방향 연결은 양쪽 통로에 명시한다. 자동 역방향 링크를 생성하지 않는다. 공간마다 여러 통로를 작성하여 서로 다른 공간 또는 동일 공간의 다른 통로를 연결할 수 있다.

## 타입과 소유권

ShipSpaceType은 공통 enum이다. Unassigned, Deck, LowerDeck, ThirdDeck, CaptainRoom을 명시적 정수 값으로 정의했다. 각 타입은 한 배 내부의 공간 식별자이며 일반적인 방 분류가 아니다. 같은 역할의 공간이 여러 개라면 고유 타입을 추가한다. 타입 추가는 enum 코드 변경이 필요하며 기존 직렬화 값을 재번호화하지 않는다. 배 종류마다 enum/파생 클래스를 따로 생성하지 않는다.

ShipDefinition은 배 프리팹의 제작 데이터 컴포넌트다. Ship Type ID는 종류 식별자로, 실제 배 인스턴스 ID가 아니다. 각 ZoneSceneLoader가 자기 배의 공간 인스턴스와 통로 연결을 소유한다. Scene/월드 전체에서 이름으로 목적 통로를 검색하지 않는 계약이다.

## 검증 범위

- 빈 배 종류 ID 및 빈 공간 목록
- 미지정/알 수 없는 공간 타입, 같은 배의 공간 타입 중복
- 공간 Prefab 누락, Scene 객체 참조, 공간 루트가 아닌 참조
- 등록 타입과 Prefab의 공간 타입 불일치
- 루트 SimulationZone 구조, 비활성 공간/통로, 중첩 공간 소유권
- 자신의 통로 ID 누락/중복, 목적 타입/통로 ID 누락
- 배에 준비되지 않은 목적 공간, 목적 공간에 없는 통로 ID
- 도착 좌표·방향의 유효성 및 공간 경계 내 도착 위치

NavMesh 도달 가능성, 충돌 없는 도착 위치, 최단 경로 비용은 이번 정의 검증에 포함하지 않는다. 다음 단계에서 실제 생성된 공간과 이동 시스템을 통해 검증한다.

## 실행 연결 및 씬 확인 (2단계)

DeckTransitionStage의 `Wave Driven Platform/Ship Definition - TestShip`은 TestShip Prefab 인스턴스다. `Ship Space Loader`가 이 정의와 carrier를 참조한다. 공간 Prefab 편집은 기본 Inspector의 Spaces > Prefab 참조를 통해 원본을 열어 진행한다.

편집 상태에서는 carrier 아래 `Space Preview (Editor only - edit source Prefabs)`에 공간의 모습을 표시한다. 미리보기는 저장·빌드되지 않고 실행 전에 제거된다. 수정 원본은 각 공간 Prefab이며, 수정 후 `Great Voyage > Ship > Refresh space preview`로 갱신한다. 편집 미리보기에서는 검은 마스크를 끄고 모든 공간을 표시한다.

실행 시 정의를 검증한 다음 공간마다 독립 Additive Scene을 생성한다. Hierarchy의 `ShipSpace-<소유 로더 ID>-Deck/LowerDeck`에 실제 공간과 가구가 나타난다. 각 공간은 기존 carrier 로컬 위치와 회전을 따라가며, 현재 공간에 따른 렌더링/마스킹을 유지한다. 통로의 목적 공간 타입과 통로 ID는 해당 로더가 소유한 공간 내에서 해석한다. ZonePortal.activation/triggerBounds/lockSeconds는 계속 사용하며, 구형 destinationId/arrival/facing 필드는 제거했다.

이전 TransitionDeck/TransitionInterior 씬은 현재 테스트 배의 실행·미리보기에 사용하지 않는다. 런타임 공간과 동시에 열어 사용하는 구조가 아니다.

## 확인 결과

- Unity 컴파일 오류 없음.
- 정의 검증: 누락 Prefab/목적 공간, 중복 공간/통로 ID, 타입 불일치, 잘못된 도착 위치, Scene 객체 참조 거부 및 복수 통로 연결 확인.
- DeckTransitionStage Play Mode: Ready, 두 공간만 생성, 편집 미리보기 잔류 없음, 갑판/실내 가구 각각 하나씩 소속 공간에 존재.
- 실제 생성된 목적 통로의 도착 좌표로 갑판 → 하층 → 갑판 전환 API 성공.
- 키 입력으로 하는 층 전환과 배치 등 사용자 인게임 회귀 테스트는 별도 확인 대상.
- 모든 공간의 NavMesh, 공간 간 최단 경로, Context Steering은 이후 단계이며 이번 변경에 포함하지 않는다.
## 책임과 의존성

- ShipDefinition / ShipSpaceDefinition: 직렬화된 배·공간 제작 데이터. 기존 필드명과 Prefab 연결을 보존한다.
- ShipDefinitionValidator: 공간과 통로 정의의 유효성 검사. Editor UI를 참조하지 않는다.
- ShipSpaceRuntime: 배 하나의 공간 생성·Scene 해제·Zone/통로 인덱스를 소유한다. 플레이어, 입력, Grid를 참조하지 않는다. 생성 중 실패한 부분 자원도 Release 경로에서 해제한다.
- ZoneSceneLoader: 위 객체를 합성하여 초기화, carrier 동기화, 기존 이동/Grid 시스템과의 연결, 현재 공간 전환을 조정한다. 초기화 작업을 목적별 메서드로 분리했다.
- ZonePortal: 진입 조건과 전환 요청을 처리한다. 목적 통로는 초기화 시 연결하고 목적 Zone을 캐시한다.
- ShipZoneSceneView: 편집 시 표시 전용 코드이며 런타임 생성에 사용하지 않는다.

검증/Prefab 선택/미리보기용 Custom Inspector 버튼과 일회성 ShipRuntimeSetup은 제거했다. 합성을 통한 명시적 소유권과 사전 인덱싱을 사용하며, 대체 구현이 없는 인터페이스나 범용 프레임워크를 추가하지 않는다. 이 정리는 최근 배·공간·통로 영역에 한정하며 프로젝트 전체 정리를 완료했다는 의미는 아니다.
리팩터링 확인: Unity 컴파일 통과, 정의 검증 사례 통과, Play Ready, 다른 ShipSpaceRuntime의 동일 타입/통로 ID가 별도 인스턴스로 분리됨, 갑판↔하층 전환 API 성공, 로더를 비활성화 후 즉시 재활성화해도 하층 위치를 유지하고 공간이 두 개만 재생성됨을 확인했다. 최종 Console 오류 0. 실제 입력/배치의 사용자 회귀 테스트는 별도다.

개발 기준: 제작 도구 추가를 유지보수성 개선으로 대체하지 않는다. 메서드는 의도가 드러나는 이름과 단일 작업 흐름을 갖게 하고, 직렬화 데이터·검증·수명 관리·게임 동작의 책임을 구분한다. 디자인 패턴과 인터페이스는 실제 변경 경계나 대체 구현이 있을 때만 도입한다. 기존 기능을 보존하고 변경한 책임의 실패·해제 경로까지 검증한다.
