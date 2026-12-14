# 선박·공간·통로 제작

기준일: 2026-12-13. 현재 구현의 사용법이며 새 게임 규칙이나 기능 완료 선언이 아니다.

## 원본과 연결

- 실행 씬: `Assets/Scenes/Sailing.unity`.
- 선박 원본: `Assets/Gameplay/Ships/SailingShip.prefab`.
- 선박 루트의 ShipDefinition.Spaces에 공간 타입과 공간 Prefab을 연결한다. 공간 루트에는 ShipSpaceDefinition과 SimulationZone이 있다.
- 현재 공간은 Deck/DeckPlatform(`deck`)과 LowerDeck/InteriorPlatform(`interior`)이다.
- ShipSpaceType은 공통 enum이다. Deck=10, LowerDeck=20, ThirdDeck=30, CaptainRoom=40. 기존 직렬화 값을 재번호화하지 않는다. 배 종류별 파생 클래스/enum은 현재 구현이 아니다.
- 공간마다 여러 ZonePortal을 둘 수 있다. 자신의 Portal ID, 목적 공간 타입, 목적 Portal ID를 설정한다. ID는 같은 공간 안에서 고유하며 다른 공간의 같은 ID는 허용한다.
- 연결은 방향성이다. 양방향 이동은 양쪽에 명시한다. 현재 MainStairs가 갑판과 하부 공간을 연결한다.
- 도착 위치·방향은 **도착 통로 Transform의 로컬 값**이다. 출발 통로에 목적지 좌표를 중복 작성하지 않는다.

## 수명과 좌표

ShipInstance가 ShipSpaceRuntime을 소유하고 공간별 Additive Scene 생성·통로 인덱싱·초기 가구 등록·해제를 조정한다. 목적지는 해당 선박 안에서만 해석한다. ZoneSceneLoader는 로컬 플레이어의 연결·공간 전환·현재 공간 가시성을 담당한다. 플레이어를 해제해도 선박 공간은 유지된다. ShipInstance는 movementProfile을 받아 공간별 LocalNavigation도 생성·해제한다. PlacementSession의 ship에는 같은 선박을 연결하며, 공간별 Navigation 오브젝트는 만들지 않는다.

World/Ships/Characters/LocalControl은 씬 역할 구분이다. 공간 Scene 루트를 Player 아래에 넣지 않는다. PlanarActor는 명시적인 CurrentSpace와 로컬 포즈로 선박을 따라간다. 선박의 carrier가 공통 이동 기준이며 공간의 LocalOrigin은 carrier 상대 위치다.

선박 Prefab에는 월드 Ocean·플레이어·UI의 Scene 참조를 저장하지 않는다. 씬의 선박 인스턴스에 고유 owner_id와 공통 Wave Field를 연결한다. Ship Type ID는 종류이며 owner_id를 대체하지 않는다.

## 제작 시 주의

콘텐츠는 각 공간 원본 Prefab에서 편집한다. Scene/선박 Prefab Mode의 Space Preview는 파생 메시 표시이며 수정 원본이 아니다. 저장·빌드에 포함하지 않는다. 원본 Prefab 변경의 자동 미리보기 갱신에는 알려진 문제가 남아 있으며, 갱신됐다고 가정하지 않는다. 별도 Refresh 버튼은 없다.

갑판 Floor의 로컬 위치는 (0,-0.25,0), 두께는 0.5여서 윗면이 Y=0이다. 격자·계단 표시가 바닥에 묻히지 않도록 이 기준을 유지한다.

정의 검사와 빌드 검사는 타입·Prefab·통로 누락/중복 및 도착 정의를 검증한다. 실제 TP에서는 공통 이동 처리로 도착 가능 위치를 검사하고 짧은 입력 잠금을 적용한다. 정의 검사를 NavMesh 최단 경로 검증으로 해석하지 않는다. R5-3 공간 간 경로 계획과 R5-4 선원 이동은 미구현이다. 기존 통로를 통한 재귀 탐색·백트래킹과 변곡점 간 거리 합산 기준은 [R5-3 설계안](LocalNavigation.md#r5-3-공간-간-경로-설계안)을 따른다. 새 접근점 필드는 추가하지 않았다.
