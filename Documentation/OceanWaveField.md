# Ocean 동적 LOD — 다섯 번째 분할 구현

후속 변경: [여섯 번째 분할](OceanPlacement.md)에서 고정/추종 배치와 Inspector 구분을 연결했다. 아래 테스트 미실행 기록은 유지하며, 배치 소유권은 현재 DwtOceanPlacement에 있다.

## 데이터 소유권과 현재 Scene

DeckTransitionStage에 Renderer 없는 `Ocean Wave Field` 오브젝트를 추가하고 Ocean·이동 발판·WaterInteractor를 연결했다. 표시 영역은 기존 하나를 유지한다. 자동으로 바다 표시 범위를 확장하거나 두 번째 영역을 Scene에 생성하지 않았다.

| 구성 | 책임 |
|---|---|
| DwtWaveField | 시간, Material 파도 설정 참조, 기준 수면 높이, 논리 좌표 오프셋, 접촉·항적 이력, Compute 높이·기울기 질의 |
| DwtOceanQualityProfile | 같은 바다의 공통 테셀레이션·픽셀 LOD 정책 |
| DwtOceanRegion | 표시 범위, 타일 메시, 카메라별 프러스텀 컬링·품질 분류·인스턴싱 |
| DwtWaterInteractions / DwtOceanClock | 기존 Scene 및 선박 참조와 MeshRenderer 복구 경로의 호환 어댑터 |
| WaterInteractor | 접촉 형상·항적 표본과 소속 Wave Field 참조 |

DwtWaterInteractions에 있던 접촉·항적 생성 및 질의 알고리즘을 DwtWaveField로 옮겼다. 수치·발생 간격·이력 한도·기본 높이 평가 알고리즘은 유지했다. Wave Field에는 Renderer/GetPropertyBlock 의존성이 없다. 표시 영역마다 시뮬레이션이나 Compute 질의를 만들지 않는다.

현재 Scene의 OceanMovingPlatform은 Wave Field를 직접 조회한다. 기존 water 참조는 이전 Scene의 호환 및 움직이는 표시 창 참조로 보존한다. 기존 수면 창 추종의 4m 정렬 동작은 유지한다.

## 시간·상호작용·자원 수명

- Wave Field 하나가 시간을 한 번 진행한다. 호환 Clock은 공통 시간이 있으면 그 시간을 전달하며 별도 시간을 누적하지 않는다.
- Wave Field마다 ComputeShader 인스턴스 하나와 positions/heights 버퍼 한 쌍을 소유한다. 다른 바다와 Compute 바인딩 상태가 섞이지 않도록 분리한다. 영역 추가는 이 자원을 추가하지 않는다.
- 비동기 질의 시점의 수면 높이·좌표 오프셋을 기록하여, 응답 해석에 다른 시점의 기준을 사용하지 않도록 한다.
- 필드를 끄면 진행 중인 readback을 정리하고 버퍼·Compute 인스턴스를 해제한다. 영역만 끄거나 실내에서 숨기는 동작은 필드의 시간·이력·질의를 중단하지 않는다.
- 별도 Field가 없는 기존 Scene은 호환 어댑터가 Play 시작 시 전용 필드를 한 번 생성하고 종료 시 해제한다. 기존 OceanOnly/선행 테스트 Scene의 파일을 일괄 이관하지 않았다. 이 호환 경로의 Play 회귀는 미실행이다.
- WaterInteractor의 소속 Field를 지정할 수 있다. 미지정 객체는 활성 바다가 하나일 때만 기존 자동 수집을 유지한다. 서로 다른 바다가 여러 개이면 명시적으로 지정해야 하며 임의로 가까운 바다를 선택하지 않는다. 현재 호스트의 접촉 객체에는 공통 Field를 지정했다.

## 여러 Ocean의 연결

동일 Scene에서 여러 DwtOceanRegion이 같은 DwtWaveField를 참조할 수 있다. 모두 같은 시간·파도 설정·논리 좌표·수면 높이·접촉·항적을 사용한다. 필드에 연결된 표시 영역 목록을 사용해 형상 필터의 분할 상한 보정도 공통 기준으로 계산한다.

여러 영역의 품질 정책은 `Assets/Ocean/DWT/OceanQuality.asset`에서 공유한다. 기존 영역의 현재 설정을 처음 한 번 복사해 만들었다. 이후 설정은 이 프로필에서 변경한다. DwtOceanRegion의 legacy 기본값은 프로필이 없는 호환 경로에만 사용된다. 서로 다른 프로필을 수시로 적용하여 경계의 파도 필터가 달라지는 구성을 기본 연결 경로로 사용하지 않는다.

현재 지원하는 연결 조건은 다음과 같다.

- 수평, 단위 스케일, 같은 기준 수면 높이.
- 동일 타일 크기와 완전한 변을 맞댄 배치. 중첩·틈·부분 변 접합은 제외한다.
- 공유 변의 참조 정점 위치가 맞는 규칙적인 평면 삼각형 격자. 테셀레이션 및 고정 격자 복구 경로를 모두 검사한다.
- 서로 다른 Mesh 리소스도 경계 분할 위치가 같으면 이 검사에 통과할 수 있다. 내부 밀도 차이는 공통 변위 함수와 공통 필터 기준을 사용한다.

`DwtOceanRegion.ValidateConnection`은 이 조건을 확인하는 authoring 진입점이다. 임의의 복잡한 메시 위상·구멍·퇴화 삼각형을 모두 증명하는 검증기나 자동 봉합 기능은 아니다. 서로 다른 경계 분할을 가진 메시의 자동 stitching은 구현하지 않았다.

## 에디터 사용

현재 호스트의 Field 연결은 완료·저장했다. `Great Voyage/Ocean/Apply shared Wave Field to current stage`는 기존 참조를 이관한다. 이미 생성된 필드를 매번 재생성하거나 품질 프로필을 초기화하지 않는다.

추가 표시 영역은 기존 Ocean 오브젝트를 선택하고 `Great Voyage/Ocean/Create linked adjacent region`으로 만든다.

- 선택 영역의 오른쪽에 같은 크기의 영역을 배치하고 공통 Mesh 리소스와 Field·프로필을 공유한다.
- 타일별 오브젝트는 생성하지 않는다. 추가된 Ocean 영역에만 표시 컴포넌트와 복구용 Renderer 바인딩이 있다. 복구용 Clock/어댑터도 공통 Field를 참조하므로 독립된 시간·접촉 이력·Compute 자원을 만들지 않는다.
- 선택 영역의 자식으로 배치하여 기존 추종 창이 이동할 때 연결 위치도 유지한다. 고정된 별도 영역을 원하는 경우 부모 및 배치 정책을 명시적으로 편집해야 한다.
- 기존 같은 바다 표시 영역과 중첩되는 위치의 중복 생성은 막는다.
- 연결 조건을 확인하고 해당 Scene의 ZoneEnvironmentVisibility 외부 Renderer 목록에 추가한다. 실내 진입 시 새 영역도 제출을 중단할 수 있도록 한다.
- 생성 도구는 Scene을 수정 상태로 남긴다. 저장 여부는 사용자가 결정한다. 이번 작업 중 이 생성 도구를 실행하여 실제 추가 영역을 만들지는 않았다.

과거 픽셀 LOD·테셀레이션 설정 도구도 같은 Field의 복수 영역을 처리하고 공통 프로필을 활성화하도록 보완했다.

## 확인 상태와 남은 사항

- Unity C# 컴파일 실패 없음, 현재 콘솔 오류 0개 확인. 기존 다른 Editor 도구의 폐기 API 경고는 남아 있다.
- 편집 모드에서 Field 수=1, Field의 Renderer 없음, Ocean/호환 어댑터/선박/접촉 객체의 동일 Field 참조를 확인했다.
- 기존 SceneCamera의 tessellation 활성, 가시 타일 61개, Medium 20/Far 41, API 제출 2회 관찰. 수면 업데이트가 실제로 진행되었다거나 GPU 성능을 측정했다는 의미는 아니다.
- Play 테스트, 별도 영역 생성 도구의 실행 테스트, 두 영역의 경계 외관·항적 통과·비동기 질의·실내외 복귀 및 이전 Scene의 회귀는 사용자 지시에 따라 실행하지 않았다.

후속 구현·정리 대상은 영역 배치/추종 설정의 일반화, 다른 격자의 경계 연결을 어디까지 지원할지 정리하는 것, Inspector에서 호환 기본값과 공통 프로필의 표시를 명확히 하는 것이다. 서로 다른 Field 사이의 선박 소속 전환은 이번 작업에서 게임 규칙으로 확정하지 않았다. 최종 수면 작업의 통과 판정은 아직 선언하지 않는다.
