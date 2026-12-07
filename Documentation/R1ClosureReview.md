# R1 종료 대조 — 2026-12-07

## 판정

R0 자산 156개를 현재 파일과 대조한 결과는 R1DispositionLedger.csv에 기록했다. 원래 판정과 이유를 보존하고 삭제/이동/유지/후속 단계 상태를 추가했다. 이 목록의 보존은 R2 설계 검토 통과를 뜻하지 않는다. R0 원본 문서는 당시 스냅샷으로 유지한다.

독립적으로 제거 가능한 R1 정리는 종료했다. 기능 대체가 필요한 구형 구조는 아래 미결 항목으로 남는다. 따라서 모든 폐기 구조가 사라졌다는 의미의 R1 전체 완료로 표시하지 않는다. 다음 R2 작업에서 대체 경로를 만들고 관련 R1 미결 항목도 함께 닫는다. 추가 테스트 씬/기능 확장은 진행하지 않는다.

## 이번 마감 수정

- WaterInteractorEditor 제거: 기본 Inspector에서 waveField를 포함한 직렬화 참조가 보이도록 복원. 런타임/데이터 변경 없음.
- ActorSpriteView의 이동 여부에 따른 노란색/흰색 덮어쓰기 제거. 방향 Sprite와 카메라 추종은 유지하고 제작된 Renderer 색상을 존중한다.
- OceanFlatPixelTest.mat, DwtProbe.compute를 Assets/Editor/Diagnostics로 이동. GUID 유지. Probe include와 DwtValidation의 로딩 경로 갱신.
- exemplar.exr는 DWT 출처 해시의 참고 원본으로 보존. 현재 씬 런타임에 사용하지 않는다는 이유로 원본 자료를 삭제하지 않는다.

## 대체가 필요한 잔여 항목

| 항목 | 담당 단계 | 대체/종료 조건 |
|---|---|---|
| ZoneSceneLoader의 Player 필수 의존 | R2-1 | 배의 공간 생성/해제가 플레이어 부재에도 성공. 조작 연결 실패가 배의 수명을 소유하지 않음 |
| ShipZoneSceneView의 단일 static 미리보기 | R2-1/R3 | 공간 Prefab 원본을 편집/실행에서 일관되게 표시하고 다중 배를 구분. 대체 후 미리보기 복제 코드 제거 |
| OceanMovingPlatform의 개발용 주행과 수면 자세 결합 | R2-2/R3 | 수면 자세 반응 보존, 이동 의도와 기준 프레임 분리 후 개발용 자동 주행 정리 |
| FurnitureDefinition의 size/customCells 및 Grid 잔여 상태 | R2-3 | footprint 원본/복원 계약 정리와 자산 이전, 공간 해제 후 인덱스 정리 검증 |
| ShipPlacementMode/LocalNavigation 양방향 의존 | R2-4 | 전체 시간 정지·변경 반영 순서 보존, 편집 입력과 경로 서비스 분리 |
| DwtOceanClock/DwtWaterInteractions의 legacy 경로 | R2-5 | 시계·질의·GPU 자원 소유자 명시, RequireComponent/직렬화/렌더 게이트 참조 전환 후 불필요 경로 제거 |
| OceanInspectors의 중복 표현/버튼 | R2-5/6 | 실제 재질·품질 원본 접근과 영역 프레이밍을 보존하면서 중복 입력/진단 표현 축소 |
| Editor 검증 코드의 현재 콘텐츠 경로/캐시 경로 미포함 | R4 준비 | 테스트 fixture 경계와 검사 대상 명시, 실제 캐시 및 복원·빌드 경로 회귀 보완 |

이는 삭제 누락을 완료로 처리한 목록이 아니다. 각 항목은 R2/R3 작업 기록에서 대체·참조 전환·검증 증거가 생길 때 종료한다.

## 최종 정적 확인

- Unity compiling=false, scriptCompilationFailed=false.
- 현재 씬 및 Gameplay Prefab: Missing Script 0개, 작업 씬 dirty=false.
- 이동한 Probe 커널 발견, Compute shader 메시지 0개.
- 현재 씬 의존성 중 Editor/Diagnostics 자원 0개.
- 빌드 목록 DeckTransitionStage 한 개. 항해 씬 계층 전환 완료를 뜻하지 않음.
- 직전 R1-C의 가구/로컬 경로/선박 정의 검사와 실행 초기화는 통과. 이번 마감에서는 Player 빌드·성능 측정·전체 조작 회귀를 실행하지 않았다.
- URP 설정의 기존 GUID 잔여 의심 건은 R0 지적대로 R2/R4에 남아 있다. Missing Script 0을 모든 설정 참조의 정상 판정으로 확대하지 않는다.

다음은 R2-1 선박·공간 생성/해제 책임과 플레이어 연결 분리. R3 전체 씬 재구성 및 R5 신규 기능은 아직 착수하지 않는다. 커밋/푸시하지 않았다.