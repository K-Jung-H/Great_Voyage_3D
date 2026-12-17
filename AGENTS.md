# Great Voyage 3D 작업 진입점

이 저장소 전체에 적용한다. 메인 프로젝트는 Great_Voyage_3D다. 2D 저장소의 구현·작업 지침·완료 판정은 계승하지 않는다.

작업에 해당하는 표준을 먼저 읽는다. 여러 영역을 변경하면 관련 표준을 함께 적용한다.

- [Documentation/Design/CodingStyle.md](Documentation/Design/CodingStyle.md) — C# 명명·서식·주석
- [Documentation/Design/ArchitectureRules.md](Documentation/Design/ArchitectureRules.md) — 객체 책임·구조·패턴·알고리즘·자료구조·Unity 활용
- [Documentation/Design/DevelopmentRules.md](Documentation/Design/DevelopmentRules.md) — 요구사항 추적·로드맵 이행·구현·검증·보고

[README의 진행 단계](README.md#r5-단계와-실제-상태)를 확인한다. 콘텐츠 기준은 [게임 설계](Documentation/Design/GameDesign.md), 공간·이동·표현의 계약은 [기술 설계](Documentation/Design/TechnicalDesign.md)를 따른다. 필요할 때 [통합 코드 색인](Documentation/CodeAtlas.html)에서 참조를 찾고 변경 전 실제 파일과 대조한다. 경로는 각 문서 위치를 기준으로 한다.

## 3D 프로젝트 제약

- 기존 프로젝트에서는 GameDesign에 반영한 콘텐츠와 진행 규칙만 계승한다. 문서에 남은 과거 작업 지시와 현재 요청을 구분하고 최신 사용자 요청에 따라 범위를 정한다. 커밋과 푸시는 요청된 범위에서만 수행한다.
- 단순 도형과 임시 자산으로 기능을 먼저 구현한다. 정식 그래픽은 후순위이며 캐릭터 외형 Baking·Palette·Cache의 구현 시점은 미확정이다.
- 사용자가 구조 설계와 구현을 분리하면 지정된 역할을 따른다. 설계에는 API·수명·데이터 흐름·실패 처리를 포함한다. 승인 없이 신규 시스템을 만들지 않는다.
- 선박·선원 전용 기능을 범용 관리자나 미사용 인터페이스로 감싸지 않는다. 편집 버튼 추가로 런타임 책임 분리를 대신하지 않는다. 입력·시뮬레이션·표시를 분리하고 전체 시간 정지와 Zone 렌더링 제외를 구분한다.
- 선박·가구·캐릭터의 로컬 좌표와 ID를 명시하고 씬 계층만으로 소유권을 추론하지 않는다. 원본 Transform 보존에 Bounds의 JsonUtility 직렬화를 사용하지 않는다.
- [개발 표준 6·9절](Documentation/Design/DevelopmentRules.md)에 따라 사용이 끝난 파일을 정리하고 기존 씬에서 검증한다.
- README의 R5 단계 번호와 순서를 유지한다. [내비게이션 설계](Documentation/LocalNavigation.md)에 따라 R5-1·2 정리에서 공간 변경 이력·분류별 버전·신규 공간 실행 객체를 추가하지 않는다. 선원의 접촉·밀림·정체 대응은 기술 설계 3.6절의 R5-5D~E 규칙을 따른다.
