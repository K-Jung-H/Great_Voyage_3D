# Ocean 동적 LOD — 두 번째 분할 구현

후속 변경: 현재 Scene에는 [세 번째 분할 테셀레이션](OceanTessellation.md)을 연결했다. 아래 .5m 고정 격자는 테셀레이션을 끈 경우의 인스턴싱 경로로 보존된다.

## 이번 적용 범위

현재 DeckTransitionStage의 기존 Ocean에 DwtOceanRegion을 추가했다. OceanTile16.asset 하나를 공유하는 8×8 타일을 인스턴싱하며 표시 범위는 기존 128×128m다. 타일마다 GameObject, MeshRenderer, 시계 또는 Compute 질의를 생성하지 않는다.

- DwtWaterInteractions가 시간·파도 Material·좌표 오프셋·접촉·항적 데이터의 원본 역할을 계속 담당한다. 공통 데이터 전달 함수는 데이터를 조회하는 소비자가 접촉 수집 상태를 변경하지 않도록 보완했다. 독립적인 Wave Field 컴포넌트로의 완전한 분리는 아직 하지 않았다.
- DwtOceanRegion은 원본 데이터를 받아 Graphics.RenderMeshInstanced로 제출한다. Forward와 Depth 양쪽에 instancing shader variant와 instance transform 처리를 추가했다.
- URP beginCameraRendering에서 실제 렌더링 카메라의 cullingMatrix로 프러스텀을 계산한다. Game/SceneView 카메라마다 가시 타일을 다시 판정하고 해당 카메라에만 제출한다. 공유 작업 배열은 매 콜백에서 초기화하며 이전 카메라의 가시 목록을 재사용하지 않는다.
- 타일별 경계는 수직 변위 여유 16m를 포함한다. 제출 묶음의 worldBounds도 해당 타일 경계를 포함한다. 이 여유가 모든 향후 파도 설정에 대한 수학적 상한이라는 의미는 아니다.
- 최대 511개씩 재사용 Matrix 배열에 모아 제출한다. 현재 64타일 구성은 카메라마다 최대 1회 API 제출이다. 실제 GPU pass/draw 개수는 측정하지 않았다.
- 공유 원본 Material을 변경하지 않고 Ocean 영역당 소유한 임시 Material 하나를 사용한다. 해제 시 정리한다. 타일마다 Material을 생성하지 않는다.
- 기존 MeshRenderer는 데이터·Zone 가시성 어댑터 및 복구용으로 보존한다. 정상 인스턴싱 경로에서는 enabled=false로 기존 메시의 중복 그리기를 막는다. ZoneEnvironmentVisibility가 관리하는 forceRenderingOff=true이면 타일 제출도 중단한다. 컴포넌트를 끄면 기존 Renderer의 authored enabled 상태를 복원한다.
- ExecuteAlways로 편집 모드에서도 동일 타일 렌더링 경로를 사용한다. 편집 모드의 DWT 시간은 기존처럼 0이다. 원본 OceanOnly 및 선행 테스트 Scene에는 새 컴포넌트를 붙이지 않았다.

## 현 단계의 의도적 제한

현재 타일은 16m 정사각형, 0.5m 간격의 1,089정점/2,048삼각형 격자다. 모든 타일이 보이면 69,696정점/131,072삼각형이다. 이전 graded grid보다 정점 처리가 늘 수 있으며 이 단계가 성능 개선 완료를 의미하지 않는다. 거리별 품질을 연결하기 전에 동일한 파도 평가와 타일 경계를 구성하는 단계다.

CPU 거리별 품질 판정, 테셀레이션, 픽셀 품질 변형, 임의 경계 봉합, GPU 컬링/간접 제출은 아직 구현하지 않았다. 이 단계에서는 모든 타일의 변위 필터와 격자 간격이 동일하다.

수면은 회전 없는 수평·단위 스케일을 지원한다. 영역의 표시 높이는 데이터 원본의 수면 높이와 같아야 한다. 별도 영역이 동일 waveSource를 참조하는 데이터 경로는 마련했으나, 복수 Ocean 배치·항적 연속성은 아직 실행 검증하지 않았다. 최종 다중 Ocean 지원 완료로 간주하지 않는다.

잘못된 메시·미지원 instancing·원본 누락 등에서는 기존 Renderer 상태로 복귀한다. 중복된 수면 범위를 자동 제거하는 기능은 없다. 반사/Preview 카메라는 이번 대상에서 제외했다.

## 편집 및 복구

현재 씬은 연결·저장 완료 상태다. 저장된 DeckTransitionStage에서 `Great Voyage/Ocean/Apply instanced tiles to current stage`로 연결할 수 있다. 영역 설정은 DwtOceanRegion에서 확인한다. 기존 MeshFilter에는 OceanGradedGrid가 남아 있으며 DwtOceanRegion을 비활성화하면 기존 렌더링으로 복구된다.

이전 `Apply spatial LOD` 도구는 기존 MeshFilter의 메시만 바꾼다. 인스턴싱을 사용하는 동안에는 해당 메시가 타일 렌더링을 변경하지 않는다.

## 확인 기록

- Unity C# 컴파일 실패 상태 해제, 현재 consoleErrors=0 확인. 기존 다른 Editor 도구의 폐기 API 경고는 남아 있다.
- Scene 연결 후 SceneCamera에서 visibleTiles=61, submittedBatches=1, shaderErrors=[]를 읽었다. 이는 제출 경로의 편집 모드 관찰이며 시각·GPU 성능 통과 판정은 아니다.
- 사용자 지시에 따라 Play 테스트·프레임 성능 측정은 하지 않았다. 실내외 전환 및 수면 반응의 실행 회귀는 미확인이다.

## 다음 분할

거리별 품질 정책과 테셀레이션 분할을 연결하고, 공유 변의 분할·변위 필터를 일치시킨다. 이후 픽셀 품질 축소와 전환을 추가한다. 공통 Wave Field 소유자를 기존 Renderer에서 독립시키는 작업과 다중 Ocean 연결 검증도 남아 있다.
