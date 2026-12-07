# R1-A — 구형 설치 의존 분리 및 독립 폐기물 정리

2026-12-07. R0 감사에 따른 첫 정리 단위. 런타임 재설계와 항해 씬 전환은 아직 진행하지 않았다.

## 적용 내용

- DWT 검증·Spray/Wake 데이터 생성기가 참조하던 재질 경로를 `DwtAuthoringAssets`로 분리했다. signed texture 검증은 `DwtValidation.ValidateData(Material)`로 이동했다. 데이터 생성과 GPU 검증 코드는 유지했다.
- `ShipDefinitionChecks`는 검증 대상 Prefab 경로를 직접 지정하며 구형 설치기에 의존하지 않는다.
- `FurnitureStructureSetup`은 meta GUID를 유지하여 `FurnitureBuildValidation`으로 변경했다. 일회성 Apply 마이그레이션과 수동 메뉴를 제거하고 빌드 전 카탈로그 및 씬별 식별자 검증을 유지했다.
- 다음 일회성 Editor 스크립트 11개와 meta를 AssetDatabase로 제거했다: DwtOceanSetup, ShipDefinitionSetup, FrameworkCleanup, DeckTransitionSetup, OceanSceneSetup, NavigationStageSetup, ShipPlacementSetup, PlatformPrefabMigration, OceanAuthoringFixSetup, OceanPlacementSetup, OceanReviewFixSetup.
- Unity 템플릿 `Assets/TutorialInfo`, `Assets/Readme.asset`, 빌드 목록에 없는 `Assets/Scenes/SampleScene.unity`를 제거했다. 렌더 파이프라인이 참조하는 `SampleSceneProfile.asset`은 보존했다.

## 검증 결과

- Unity: 컴파일 종료, scriptCompilationFailed=false. 현재 DeckTransitionStage 씬은 저장되지 않은 변경 없음.
- 현재 씬 및 Gameplay Prefab 5개: Missing Script 0개.
- ShipDefinitionChecks: 정상 정의, 누락 Prefab/도착지, 공간/통로 중복, 타입 불일치, 잘못된 도착 위치, Scene 참조 거부, 복수 출구 검사 통과.
- Furniture 카탈로그 검증 통과. 빌드 콜백 자체는 빌드 실행 전이므로 실행 검증하지 않았다.
- DWT signed texture 및 shader 검증 통과. Exemplar red [-1.924805, 1.892578], Profile red [-1, 0.9960938]. GPU Probe는 실행하지 않았다.
- 변경 전 기록한 비 Editor 보존 파일 및 ProjectSettings 140개: 해시 변경 0개. 현재 씬/프리팹/런타임/Ocean 리소스와 빌드 설정 보존.
- 삭제한 클래스에 대한 Assets 내 C# 참조 0개. 수정한 기존 Editor 파일의 diff whitespace 검사 통과.
- Play Mode, 실행 빌드, 기능 회귀 및 성능 측정은 이번 범위에 포함하지 않았다. 프로젝트 전체 기능 통과를 의미하지 않는다.

## 남은 작업

R1-B에서 구형 테스트 씬과 연결 자원을 정리하고 현재 사용 씬을 빌드 진입점으로 맞춘다. 제작 기능이 섞여 있는 타일/테셀레이션/픽셀 LOD/수면 필드 생성기는 필요한 기능을 먼저 분리한 후 정리한다. R1-C/R2의 런타임 소유권 및 좌표계 의존 정리는 별도 작업이다.

R0 목록은 감사 당시 스냅샷이다. 이 문서가 이번 삭제·분리 내역을 보충한다. 커밋 및 푸시는 수행하지 않았다.