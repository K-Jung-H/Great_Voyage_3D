# Ocean 제작 도구 정리 — 2026-12-07

R1-B 후속 작업. 기존 제작 기능을 보존하면서 완료된 마이그레이션 코드를 제거했다.

## 변경

- OceanTileSetup/OceanTessellationSetup의 중복 메시 생성 코드를 OceanTileMeshGenerator로 통합. CreateMissingFineTile / CreateMissingPatchTile은 기존 자원을 재사용하며, 없는 경우에만 생성한다.
- OceanPixelLodSetup의 재질 subasset 생성 기능을 OceanInstancingMaterialFactory.GetOrCreate로 분리. 인스턴싱 변형 보존용 숨김 재질 처리 유지.
- OceanWaveFieldSetup의 인접 영역 생성 기능을 OceanRegionAuthoring으로 분리. 기존 메뉴, 연결 검증, Undo, 실내외 렌더 게이트 등록 유지.
- 특정 DeckTransitionStage를 대상으로 컴포넌트·품질 설정을 변경하고 씬을 자동 저장하던 Apply 메뉴 4개와 마이그레이션 구현 제거.
- 파일 이동은 AssetDatabase로 수행해 3개 스크립트의 meta GUID 유지. 통합된 OceanTessellationSetup 및 meta 제거.
- 이번 세 클래스의 공백·들여쓰기·문장 분리·초기화 목록 서식 정리. 사용하지 않는 using 제거.

## 검증

- 컴파일 완료, scriptCompilationFailed=false. 현재 씬 dirty=false.
- 임시 자원으로 생성 경로 검사: fine 1089정점, patch 25정점. 기존 자원과 vertices/uv2/triangles 일치, 재호출 시 기존 Mesh 재사용. 검사 자원 및 meta 제거 완료.
- 씬·프리팹·런타임·Ocean 자원·ProjectSettings 등 보존 파일 126개 해시 변경 0개.
- Assets/Editor 내 삭제된 Setup 클래스와 특정 작업 씬 경로 참조 없음.
- 재질 생성과 인접 영역 생성은 기존 구현을 분리했으며 이번에는 실제 제작 동작을 재실행하지 않았다. Play/빌드/성능 측정 미실시.

## 범위와 다음 작업

런타임 코드나 수면 알고리즘은 변경하지 않았다. 인접 영역 생성의 기존 부모 배치 및 렌더 게이트 연결 방식도 그대로다. 이를 포함한 실제 소유권·다중 영역 계약은 R2에서 검토한다.

다음은 R1-C/R2의 선박·공간 초기화/해제 책임 재편이다. 플레이어 조작에 종속된 공간 로더, 명시적인 선박/공간 소유권 및 잔여 API를 해당 대체 경로와 함께 정리한다. 전체 코드 서식 통일은 각 영역 재편 시 이어서 진행한다. 커밋/푸시는 수행하지 않았다.