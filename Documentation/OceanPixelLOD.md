# Ocean 동적 LOD — 네 번째 분할 구현

후속 변경: [다섯 번째 분할](OceanWaveField.md)에서 독립 Wave Field와 공통 OceanQuality 프로필로 연결했다. 현재 공통 품질 설정은 해당 프로필에서 변경한다. 아래 영역별 설정 설명은 프로필 도입 전 상태다.

## 적용 범위

DeckTransitionStage의 DwtOceanRegion에 CPU 거리별 품질 분류, 품질별 GPU 인스턴싱, 픽셀 효과의 연속 감쇠를 연결했다. 테셀레이션과 기존 프러스텀 컬링을 함께 사용한다.

| 품질 | 픽셀 파도 합성 | 픽셀 접촉·항적 | 거품·물보라 |
|---|---|---|---|
| High | Wave0~4 | 유지, 원거리 전환 구간에서 법선 기여 감쇠 | 상세 효과, 거리별 감쇠 |
| Medium | Wave0~2 | 유지, 원거리 전환 구간에서 법선 기여 감쇠 | 거품 유지·감쇠, 물보라 3D 샘플 제거 |
| Far | Wave0~1 | 픽셀 반복문·응답 텍스처 조회 제거 | 거품·물보라 계산 제거 |

이는 wave 슬롯 기준이다. 사용자 변경 Material에서 파장 순서가 달라지더라도 파장 크기로 자동 정렬하지 않는다. 기본 Material의 파장 순서에 맞춘 정책이다.

## 품질 결정과 전환

- CPU는 변위 여유를 포함한 타일 bounds에 대한 카메라의 최근접 거리를 사용한다. 타일 중심만으로 낮은 품질을 선택하지 않는다.
- 현재 임시 설정: 24~40m에서 Wave3/4 및 물보라를 감쇠, 64~88m에서 Wave2 및 픽셀 접촉·항적·거품을 감쇠한다. 값은 Inspector의 Pixel LOD 항목에서 조정한다. 범위 순서가 잘못되면 제출 시 유효한 순서와 최소 폭으로 보정한다. 확정 게임 규칙이 아니다.
- 셰이더는 변위 전 수면 높이와 해당 픽셀의 월드 XZ를 사용해 동일 카메라와의 3차원 거리를 평가한다. 타일 내부에서도 연속적으로 감쇠하며 타일별 상수 가중치로 갑자기 바꾸지 않는다.
- CPU는 타일 전체가 해당 감쇠 종료 거리와 guard(현재 2m)를 벗어나야 더 적은 계산을 가진 셰이더를 선택할 수 있다. 품질 하락에는 추가 hysteresis(현재 4m)를 적용한다. 가까워질 때는 안전 기준에 맞춰 즉시 높은 품질로 복귀한다.
- 히스테리시스는 비싼 superset을 더 오래 유지하는 방향으로만 작동한다. 두 품질을 항상 계산해 섞거나, 시간 지연으로 가까운 타일의 품질 복귀를 늦추는 구조가 아니다.
- 카메라마다 타일 품질 이력을 별도로 유지한다. 타일 수 변경 시 이력을 새로 만들고, 파괴된 카메라 항목과 컴포넌트 해제 시의 상태를 정리한다. 배열·작업 목록은 재사용한다.

## 셰이더와 자원 구조

- DwtPixelLod.hlsl에서 품질별 합성 반복 수를 컴파일 상수 5/3/2로 나눈다. 중·원거리에서 제외한 성분의 stochastic synthesis와 profile 텍스처 조회가 실행 경로에 남지 않도록 한다. 모든 성분을 합성한 뒤 단순히 0을 곱하는 방식만 사용하지 않는다.
- 각 품질 내에서는 높이 평가와 ddx/ddy가 모든 픽셀 lane에서 실행되도록 구성한다. 높이 합성을 픽셀 거리 분기로 감싸지 않는다. foam 패턴은 기존 explicit gradient 경로를 사용한다.
- 감쇠한 파도 성분에는 저비용의 대략적인 slope variance 보정을 사용한다. 원거리 반사광이 지나치게 매끈해지는 것을 완화하려는 조치이며 물리적으로 정확한 에너지 보존을 검증한 것은 아니다.
- runtime 소유 Material은 영역당 최대 3개다. 실제 필요한 품질을 사용할 때 생성하고, 카메라별로 한 번씩 공통 설정을 복사한다. 타일마다 Material을 생성하지 않으며 컴포넌트 해제 시 정리한다.
- 품질별 가시 타일을 별도 재사용 버퍼에 모아 제출한다. 현재 64타일 범위는 카메라당 최대 3회 API 제출이며, 실제 GPU pass/draw 수는 다를 수 있다. CPU 제출 수가 이전보다 늘 수 있다는 비용도 포함한다.
- runtime에서 선택하는 local 품질 변형은 multi_compile_local_fragment로 선언했다. OceanInstancing.mat/OceanTessellation.mat 두 템플릿을 Scene에서 참조하고 instancing을 켜 두어, 해당 셰이더의 build-time instancing 변형 보존 근거를 마련했다. 원본 DWT Material 및 프로젝트 전체 stripping 설정은 변경하지 않았다. Unity는 Strip Unused 설정에서 해당 shader를 사용하는 instancing-enabled Material 존재 여부를 사용한다([공식 문서](https://docs.unity.com/en-us/engine/6000.6/manual/unity-editor/editor-settings-reference/comp-manager-group/class-graphics-settings)). 실제 Player 빌드는 실행하지 않았다.

## 유지한 동작과 제한

- Geometry의 DWT·접촉·항적 변위와 Compute 높이 질의는 이 픽셀 품질에 영향받지 않는다. 원거리 픽셀 비용을 줄여도 mesh/Domain 상호작용 계산은 남는다.
- 원거리 법선과 거품은 의도적으로 단순화된다. 근거리와 전환 품질의 실제 외관은 아직 사용자 확인 전이다.
- `Use Pixel Lod`를 끄면 전체 가시 타일에 High를 사용하고 감쇠를 끈다. 테셀레이션 설정은 독립적으로 유지된다.
- 원본 OceanOnly 등 DwtOceanRegion이 없는 기존 Renderer의 policy uniform은 비활성 값이다. 기존 5성분·효과 경로를 유지한다. DebugView가 켜지면 Region도 High/감쇠 없음으로 표시하여 디버그 출력이 원거리 최적화로 소실되지 않도록 한다.
- 실내에서는 기존 forceRenderingOff 게이트로 모든 품질의 타일 제출을 중단한다. 수면 데이터·선박 질의는 중단하지 않는다.
- 현재는 Game/SceneView 카메라와 수평·단위 스케일 영역을 대상으로 한다. 다중 Ocean 연결 및 독립 Wave Field 소유자 분리는 아직 완료하지 않았다.

## 적용 및 확인

현재 Scene은 연결·저장 완료 상태다. `Great Voyage/Ocean/Apply pixel LOD to current stage`는 템플릿을 생성·참조하고 Pixel LOD를 활성화한다. 수치 조정과 복구는 DwtOceanRegion의 Pixel LOD 설정에서 수행한다.

- Unity C# 컴파일 실패 없음 확인.
- 기존/테셀레이션 shader 각각의 High/Medium/Far에서 Forward/Depth instancing 패스를 명시적으로 컴파일했다. 최종 진단은 6개 조합 모두 빈 배열이었다. 개발 중 발생한 미초기화 경고는 감쇠값 초기화 및 분기 구조를 보완하여 해소했다.
- 편집 모드 SceneCamera에서 High=0, Medium=20, Far=41, visible=61, API 제출=2회를 관찰했다. 카메라 위치에 따른 일시적인 값이며 실행 게임의 품질 분포나 성능 수치가 아니다.
- 사용자 지시에 따라 Play 테스트, 이동 중 품질 경계 시각 검사, GPU 성능 측정, Player 빌드는 하지 않았다. 외관 연속성·실내외 회귀 통과를 선언하지 않는다.

다음 분할은 단일 Renderer에 남아 있는 데이터 소유권을 독립 Wave Field로 분리하고, 여러 Ocean 표시 영역이 이를 공유하도록 연결하는 작업이다. 타일 재배치와 다른 Ocean 경계의 연결 규칙도 함께 정리해야 한다.
