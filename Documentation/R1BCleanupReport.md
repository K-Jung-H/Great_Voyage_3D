# R1-B — 구형 테스트 씬 및 연결 자원 정리

2026-12-07. 현재 DeckTransitionStage를 보존하면서 구형 테스트 씬과 설치 경로를 제거했다. 실제 Sailing 계층/런타임 소유권 전환은 R2/R3에서 진행한다.

## 변경 내용

- 구형 씬 8개 제거: MovementStage, OceanMovementStage, OceanOnly, TransitionDeck, TransitionInterior, ZonePort, ZoneStage, ZoneStarboard.
- 구형 씬 설치기 OceanMovementSetup, ZoneStageSetup 및 해당 씬만 사용하던 WakeTestHullController 제거.
- MovementStageSetup의 방향 스프라이트 생성 함수는 DirectionSpriteGenerator.CreateMissing으로 분리했다. 기존 meta GUID를 유지하며 씬 생성·열기·Play 시작 씬 변경·재질 생성 코드는 제거했다. 기존 방향 이미지 자원은 변경하지 않았다.
- 참조가 없는 전용 자원 5개 제거: OceanPreparation.mat, OceanSky.mat, EllipticalHull.mat, DWT/OceanGrid.asset, BlackMask.mat. 삭제 전 AssetDatabase의 외부 참조가 없음을 확인했다. 현재 Ocean 타일 메시·재질은 보존했다.
- ProjectSettings/EditorBuildSettings.asset의 시작 씬을 DeckTransitionStage 하나로 정리했다. Input 설정 참조는 유지했다. 별도 BuildProfile 및 Play 시작 씬 override는 없었다.
- 삭제와 파일 이동은 Unity AssetDatabase로 수행하여 meta까지 처리했다.

## 근거 및 검증

현재 ShipSpaceRuntime은 ShipDefinition의 공간 Prefab을 인스턴스화하고 SceneManager.CreateScene으로 독립 공간 씬을 만든다. 따라서 구형 TransitionDeck/Interior 씬 자산 및 Build Settings 등록은 현재 실행에 필요하지 않다.

- Unity 컴파일 완료, 컴파일 실패 없음, Console 오류/경고 0개.
- 현재 씬 및 Gameplay Prefab 5개: Missing Script 0개.
- ShipDefinitionChecks 통과.
- Play Mode 시작 확인: ZoneSceneLoader=Ready, LastError=null, 현재 공간 deck. DeckPlatform과 InteriorPlatform이 각각 ShipSpace Additive 씬에 생성됨. 구형 씬은 로드되지 않음.
- Play Mode 종료 후 작업 씬으로 복귀했다.
- 정리 대상으로 제외한 변경 파일 외 보존 파일 148개: 변경 전후 해시 일치. 현재 씬·프리팹·Ocean 및 런타임 코드는 그대로 유지했다.
- 삭제된 설치 클래스/씬 경로/전용 자원에 대한 Assets 내 C# 참조 0개.

이번 검사는 실행 초기화 확인이다. 이동·편집·포탈 전환 전체 회귀, 실제 Player 빌드, 성능 측정은 수행하지 않았다. 커밋/푸시는 하지 않았다.

## 다음 작업

남아 있는 OceanTileSetup/OceanTessellationSetup/OceanPixelLodSetup/OceanWaveFieldSetup은 제작 기능과 과거 마이그레이션이 섞여 있으므로 필요한 기능을 분리한 후 정리한다. 이후 R1-C/R2에서 실제 참조가 남은 잔여 API와 런타임 소유권을 대체하며 정리한다. 현재 테스트 계층이 실제 항해 구조로 전환 완료된 것은 아니다.