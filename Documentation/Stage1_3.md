# 1-3 갑판·실내 전환

2026-12-01 최신 판정: **사용자 1-3 기준 통과.** 1-2의 의도 일치 및 바다 표현 완료도 사용자 확인되었다. 아래 내용은 2026-11-26 구현 당시 기록으로, 통과 대기 문구는 당시 상태다. 현재 인수 상태는 README 상단을 따른다.

- 개발 Host: DeckTransitionStage. TransitionDeck과 TransitionInterior를 Additive 로드한다.
- 두 구획은 carrier 공통 좌표에서 Y=0/-5에 배치되어 Collider가 겹치지 않는다. 단순 바닥·벽·상자 도형을 사용한다.
- 갑판 중앙 계단 영역에서 E(Player/Interact)로 실내 진입. 실내 중앙 계단 영역에 진입하면 갑판 복귀.
- Trigger는 로컬 Bounds 진입 판정으로 구현했으며 Unity OnTriggerEnter 콜백을 사용하지 않는다. 기존 플레이어에 불필요한 물리 몸체를 추가하지 않고 같은 공간 진입 의미를 제공한다.
- 동일 플레이어를 목적 Zone의 로컬 도착 위치/방향으로 TP한다. 도착점은 계단에서 2.5m 떨어져 있다. 0.35초 입력 잠금, 잠금 중 감지한 영역은 완전히 벗어나기 전 재사용 금지.
- 카메라는 TP 위치를 추종하고 회전 관성을 종료한다. 잠금 종료 시 입력 매핑을 갱신한다.
- 실내에서는 WaterShader를 실행하는 Ocean Renderer 및 외부 Renderer를 forceRenderingOff로 제외한다. DWT clock/compute 질의/발판 동작은 유지된다. 외부 Shader draw 제외와 GPU 전체 수면 연산 정지는 서로 다르다.
- 실내 이외 공간은 렌더링 제외되고 카메라 검은 배경을 사용한다. 기존 1-2의 인접 구획용 검은 바닥 proxy는 복층에서 현재 공간을 가리지 않도록 이 개발 구성에서는 사용하지 않는다.
- 가시성은 Zone 전환 이벤트에서 갱신한다. 실제 draw/CPU/GPU 감소는 미측정이다.

정적 확인: Unity가 신규 Editor 생성 코드를 컴파일/실행했고 Host 누락 script=0. Play Mode 진입하지 않았다. 기존 1-2 통과 보류를 유지한다.

사용자 확인: 갑판 E 진입 → 내부 상자/벽 표시 및 Ocean 숨김 → 계단 자동 복귀 → 입력 잠금/재진입 방지 → 비가시 시뮬레이션 지속. Frame Debugger/Profiler의 실내 Ocean draw 제외 및 비용은 별도 실행 승인 후 확인한다.
