# Ocean 동적 LOD — 세 번째 분할 구현

후속 변경: [네 번째 분할](OceanPixelLOD.md)에서 CPU 픽셀 품질 분류와 셰이더 품질 변형을 연결했다. 아래 픽셀 품질 유지·다음 작업 표기는 세 번째 분할 당시 상태다.

[다섯 번째 분할](OceanWaveField.md) 이후 공통 형상/픽셀 설정은 Wave Field의 OceanQuality 프로필에서 변경한다. 기존 영역별 기본값은 프로필이 없는 호환 경로에 사용한다.

## 적용 범위

DeckTransitionStage의 DwtOceanRegion에 동적 geometry tessellation을 연결한다. CPU 프러스텀 컬링과 공통 메시 인스턴싱은 두 번째 분할 경로를 유지한다.

- 별도 셰이더 `GreatVoyage/DynamicWaveTrainsTessellated`에 Control Vertex / Hull / Domain 단계를 추가했다.
- CPU가 현재 렌더링 카메라 위치와 거리 정책을 전달한다. GPU는 공유 변의 월드 중점에서 거리를 평가하여 연속적인 목표 격자 간격을 계산한다. 이번 단계는 CPU의 품질별 가시 목록 분류가 아니라 GPU의 연속적인 형상 분할 정책이다.
- 16m 타일의 4m 기본 격자(25개 제어 정점, 32개 기본 삼각형)를 사용한다. 실제 생성 정점·삼각형 수는 GPU 분할 결과이며 기본 메시 수와 다르다.
- 현재 임시 조정값은 근거리 16m, 원거리 80m, 목표 간격 .5m→2m, 분할 상한 16이다. Inspector에서 조절하는 그래픽 설정이며 확정 게임 규칙이 아니다. 거리는 카메라와 변 중점 사이의 3차원 거리다.
- `fractional_even` 분할로 분할 계수 변화에 대응한다. 인접 패치는 동일한 두 끝점·중점·카메라로 공유 변의 계수를 계산한다. 타일별 별도 등급이 공유 변에 영향을 주지 않는다.
- Domain 단계는 분할된 월드 위치에서 기존 DWT 및 접촉·항적 변위를 평가한다. 파도 필터 폭도 월드 위치·카메라의 연속 함수로 계산하여 양쪽 패치가 같은 경계 위치를 서로 다르게 변위시키지 않도록 구성했다.
- Authoring에서 기본 삼각형의 최장 변을 기록한다. 분할 상한으로 달성할 수 없는 세밀한 목표 간격은 보수적으로 제한하여 필터 폭이 과도하게 작아지지 않도록 한다. 이 폭은 목표/보수적 필터 기준이며 생성된 모든 삼각형의 실제 간격을 측정한 값은 아니다.
- Forward와 Depth가 동일한 Hull/Domain 함수를 사용한다. instance transform은 Control Vertex에서 월드 좌표로 변환하여 이후 단계가 인스턴스 ID를 잃어도 잘못된 타일 위치를 사용하지 않도록 했다.
- 기존 fragment 코드는 DwtShading.hlsl로 추출하여 기존/테셀레이션 셰이더가 공유한다. 픽셀 DWT·거품·항적 알고리즘의 품질 축소는 이번에 하지 않았다.

## 기존 경로 및 지원 제한

테셀레이션을 끄거나 하드웨어·셰이더 지원이 없으면 기존 OceanTile16의 .5m 고정 격자 인스턴싱으로 돌아간다. 인스턴싱 경로 전체를 끄면 보존된 기존 MeshRenderer로 복귀한다. 원본 Material 및 OceanOnly Scene에는 테셀레이션 셰이더를 직접 지정하지 않았다.

수면 Compute 높이 조회는 기존 고정 정밀도를 유지한다. 원거리 형상은 필터링되므로 세밀한 Compute 표면과 완전히 동일한 메시 높이를 보장하지 않는다. 선박 질의는 카메라에 따라 바뀌지 않는다.

현재는 수평·단위 스케일·동일 크기·동일 경계 격자의 타일 연결을 대상으로 한다. 서로 다른 패치 배치나 품질 설정을 가진 Ocean 간 자동 봉합, XR, 반사 카메라는 아직 구현/검증 대상에 포함하지 않았다.

기존 OceanMovingPlatform의 4m 단위 수면 창 이동은 아직 유지한다. 월드 격자의 안정적인 재사용/추종 개편은 이번 범위가 아니다. 격자 이동과 카메라 품질 전환이 겹치는 외관은 미검증이다.

## 설정·복구

현재 Scene에 연결한다. 저장된 DeckTransitionStage에서 `Great Voyage/Ocean/Apply geometry tessellation to current stage`로 재연결할 수 있다. DwtOceanRegion의 Geometry LOD 항목에서 설정한다. `Use Tessellation`을 끄면 두 번째 분할의 고정 격자 인스턴싱으로 복귀한다.

## 검증과 남은 작업

- Unity C# 컴파일 실패 없음, 현재 장치의 tessellation shader 지원 확인.
- 테셀레이션 Forward/Depth의 INSTANCING_ON 패스를 명시적으로 컴파일하고 ShaderUtil 진단 오류 없음 확인.
- SceneCamera 콜백에서 TessellationActive=true, 기본 메시 25정점, visibleTiles=61, 제출=1회 관찰. 실제 생성 폴리곤 수나 GPU 시간 측정은 아니다.
- 사용자 지시에 따라 Play 테스트, 경계 시각 검사, 성능 측정은 하지 않았다. 경계 틈 제거·수면 반응·실내외 전환의 실행 통과를 선언하지 않는다.

다음 작업은 CPU의 거리별 픽셀 품질 목록·전환 상태와 shader 품질 변형을 연결하는 것이다. 기존 ddx/ddy 법선, 파도 위상, 거품 전환이 안정적으로 이어지도록 함께 처리해야 한다. 독립 Wave Field 및 다중 Ocean 연결은 여전히 남아 있다.
