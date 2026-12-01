2026-11-30 후속 수정: 템플릿 안내만으로는 부족해 독립 템플릿 Material과 전역 커스텀 MaterialEditor를 제거했다. 현재 기준은 [재질·파고 수정](OceanMaterialAndHeight.md). 아래는 이전 작업 기록이다.

# Ocean Scene 소유권과 Material 편집 수정 — 2026-11-30

## 확인된 원인

사용자는 바다가 테스트 Platform에 종속되어 보이고, Max Height와 Color 변경이 반영되지 않는다고 보고했다.

수정 전 실제 Scene에서 Ocean Surface와 Wave Field는 Platform의 자식이 아니었다. 그러나 표시 창의 `DwtOceanPlacement.followTarget`은 Platform이었고, Platform에도 예전 `water`/`oceanWindow` 참조가 남아 있었다. 따라서 표시 창의 움직임과 Inspector 구조 모두 테스트 선박에 종속된 것으로 해석하기 쉬웠다. 공통 파도 시뮬레이션 자체는 별도 Field 소유였다.

Material은 실제 원본 `DynamicWaveTrains.mat`와 빌드/렌더 템플릿 `OceanInstancing.mat`, `OceanTessellation.mat`가 동시에 노출되어 있었다. 실제 렌더링은 품질별 내부 인스턴스에 원본의 속성을 복사하므로, 템플릿 속성은 매번 덮어써진다. 조사 당시 **OceanInstancing Max Height=2 (미저장 편집), 실제 원본/인스턴스=6**을 확인했다. 이 차이는 편집한 높이가 반영되지 않은 직접 근거다. Color 변경을 사용자가 어느 Material에서 수행했는지까지 확정한 것은 아니며, 원본 Color가 실제 GPU 출력에 반영되는지는 별도 대조 시험으로 확인했다.

## 현재 Scene과 책임

```text
Ocean
  Ocean Wave Field       공통 시간·파도·수면 질의·접촉/항적 이력
  OceanSurface_DWT        타일 표시·컬링·LOD·표시 창 추종
Wave Driven Platform     수면 질의를 소비하는 테스트 선박
Movement Camera          뷰 카메라
```

기존 객체와 참조 ID를 유지하며 Ocean 전용 루트로 묶었다. 배치·실내외 가시성·Zone/Player 구조를 다시 만들지 않았다. 공통 Field는 움직이는 표시 영역의 자식이 아니며 Ocean 루트 아래의 형제다.

- 표시 창 추종 대상은 테스트 Platform → 실제 Movement Camera로 변경했다. 기존 4m 스냅·오프셋·격자 기준은 유지했다. 이는 표시 창의 XZ 재배치이며 파도 좌표·시간·이력은 이동하지 않는다.
- 현대화된 `OceanMovingPlatform.ConfigureWaveField(field)`는 수면 Field만 참조한다. 예전 `water`/`oceanWindow` 참조를 비우고 선박의 창 이동을 끈다. 기존 Scene 호환 필드는 숨긴 채 보존했다. 구형 Scene의 `Configure(surface)` 호환 경로를 새로 이식하지 않았다.
- 관련 Scene 구성 도구도 새로운 Field 소비 및 카메라 추종을 사용한다. 고정 모드나 별도로 지정한 사용자 추종 대상은 수정 도구가 무조건 덮어쓰지 않는다.
- 실내에서 외부 수면을 숨기는 기존 Zone 가시성 연결은 유지했다.

## Material 편집

**Ocean/OceanSurface_DWT → 실제 수면 Material 열기 (높이·색상)** 또는 **Ocean/Ocean Wave Field → 같은 버튼**을 사용한다. 실제 원본은 `Assets/Ocean/DWT/DynamicWaveTrains.mat`다. Surface Inspector에는 실제 Material 속성을 펼쳐 편집하는 패널도 있다. Field의 Material 참조가 바뀌면 링크도 현재 값을 따른다.

렌더 템플릿 두 개는 `OceanRenderTemplate` 라벨로 구분한다. Template Inspector에서는 사용되지 않는 외관 속성 대신 안내와 실제 원본 링크를 표시한다. 일반 Material은 Unity 기본 MaterialEditor를 유지한다. 현재 Scene에서 실제 원본으로 사용하는 Material은 템플릿 라벨이 있어도 편집을 막지 않는다. 템플릿은 인스턴싱/셰이더 변형 보존용으로 계속 참조한다.

Material 및 Field의 편집 이벤트, Undo/Redo, 파일 변경 시 편집 모드의 Player Loop와 Scene/Game 뷰 재그리기를 요청한다. 영구적인 프레임별 폴링이나 컬링 진단 시스템을 추가한 것은 아니다. 실제 렌더링 인스턴스는 기존대로 카메라 렌더 시 원본을 복사한다.

사용자가 템플릿에 입력해 두었던 **Max Height 2**와 색상을 실제 원본에 옮겼다. 독립적으로 편집 중인 원본이 있을 때는 수정 도구가 자동 덮어쓰지 않는다. 현재 값은 **Max Height=2m / Min Height=-2m**, 색상은 테스트 전의 파란색이다. 기존 6m는 앞선 작업의 임시 초기값이었다. Max Height는 상한이며 배율이 아니다. 높이는 최종 합성 뒤 이 범위로 제한되며, 값을 높였다고 매 순간 그 높이까지 파도가 증가하는 것은 아니다.

## 검증

- 수정한 코드 컴파일 및 Scene 구성 확인.
- 실제 원본의 MaterialEditor는 Unity 기본 편집 경로, Template은 안내 패널임을 API로 확인.
- 실제 Inspector 창도 캡처해 원본의 편집 가능한 Max Height=2 및 외관 속성과 Template의 안내/원본 링크 패널을 확인했다. 캡처 파일은 같은 Temp 폴더의 `source-inspector.png`, `template-inspector.png`다.
- Edit 모드에서 원본 Max Height를 0, Color를 노랑으로 변경한 뒤 별도 캡처/수동 재그리기 호출 없이 SceneCamera의 컬링 반높이 0 및 렌더 인스턴스의 동일 높이/색상 갱신을 확인했다.
- 실제 URP 카메라로 원본 Color 빨강/초록 대조를 렌더했다. 640×360의 230,400개 픽셀 모두 RGB 차이 합 30/255 초과였으며 평균 채널 절댓값 차이는 100.60/255였다. 빨강 이미지 평균 R/G=164.09/15.18, 초록 이미지=16.24/169.14로 실제 색상 반영을 확인했다. 단순한 Inspector 값 비교만 수행한 것은 아니다.
- Play에서 Platform GameObject 전체를 비활성화했다. 공통 Field 시간이 9.444s → 30.882s로 진행했고, Field/Region 활성·카메라 추종 설정 유효·Movement Camera의 가시 타일 18/인스턴싱 제출 3회를 확인했다. 실제 Game 뷰 캡처에도 수면이 보였다. 플랫폼 제거/비활성 시에도 바다 자체가 멈추는 구조가 아니다.
- Platform을 재활성화한 뒤 Play를 종료했다. 임시 카메라·색상·높이 변경을 복원하고 자동 갱신·백그라운드 실행을 해제했다. 기본 16m 8×8 구성은 유지했다.

증거 이미지는 `Temp/OceanAuthoringValidation/red.png`, `green.png`, `platform-disabled.png`에 있다. Temp 정리 시 삭제될 수 있다. 물리/Zone 전환 전체의 새 통과 판정이나 성능 개선·Player 빌드 완료를 선언하는 작업은 아니다.

최종 상태: Edit 모드 / Scene 저장 완료 / 컴파일 실패 없음 / Console 오류 0개 / Scene 누락 스크립트 0개 / 테스트 Platform 재활성 / 시험 카메라 제거 / 원본 Material 선택 상태.
