# Ocean 이동 발판 구성

최신 검증: 카메라 관성·45도 정렬 및 8방향 입력 매핑 수정 후 사용자가 이동 테스트 통과를 확인했다. 아래 미실행 표기는 각 구현 직후의 기록이다.

2026-11-25. 사용자가 기존 MovementStage 이동/카메라 테스트 통과를 확인했다.

## 구성

- `Assets/Scenes/OceanMovementStage.unity`: OceanOnly를 복사한 개발 Scene. 원본 OceanOnly 및 MovementStage는 보존.
- 통과한 Floor/Wall/Ramp/Player를 Wave Driven Platform의 자식으로 배치했다. Elliptical Hull을 발판으로 사용하지 않는다. 복사본의 기존 Hull과 Ocean 카메라만 비활성화했다.
- 기존 DwtWaterInteractions/WaterInteractor(Wake)를 사용한다. 5개 높이 표본에서 받은 수면 높이·기울기를 완화 추종한다. 기존 질의 범위인 기본 DWT를 사용하며, 자기 항적까지 반응하는 연성 부력 모델은 아니다.
- 발판은 기본 .8m/s 전진, 4도/s 회전한다. Inspector travelSpeed/turnSpeed를 0으로 설정하면 수면의 상하/기울기 반응만 확인할 수 있다. 개발 환경을 위한 움직임이며 게임 항해 규칙이 아니다.
- Wake 폭 12m, offset 5m의 작성 값으로 항적을 발생시킨다. 실제 선체 수선면 계산은 하지 않는다.
- 수면 mesh window는 발판을 따라 기존 4m 단위로 이동한다.
- 발판 Transform 변경을 플레이어 입력보다 먼저 수행하고 Physics.SyncTransforms 후 바닥/캡슐 질의를 수행한다.
- PlanarActor의 지지·충돌 기준을 부모 up으로 변경했다. 부모 없는 마을형 공간은 기존 world up을 사용한다. 입력 월드 8방향은 발판 접평면에 투영되어, 선박의 기울기에 따라 이동 높이만 조정된다.
- 플레이어 위치는 발판 자식 로컬 좌표로 유지되므로 입력이 없어도 발판의 이동/회전을 따라간다. 카메라는 플레이어 월드 위치를 추적한다.

## 확인

입력 정정: 카메라 45도 정렬과 이전 90도 입력 구간이 달라 대각선 시점에서 45도 오차가 있었다. 카메라→플레이어의 XZ 방향을 8구간으로 판정하고 입력의 8방향 인덱스를 합산하여 정수 월드 축 방향으로 변환한다. 회전이 끝난 후 갱신하며 자유 각도 이동을 도입하지 않는다. 이전 90도 매핑 설명은 이 규칙으로 대체한다.

카메라 추가: 오른쪽 드래그 종료 후 각속도를 지수 감쇠하고, 속도가 낮아지면 그 시점의 가장 가까운 45도 방향으로 SmoothDampAngle 정렬한다. 관성/정렬 중 이동은 잠기며 완료 시 기존 입력 축·부호 매핑을 갱신한다. 다시 드래그하면 정렬을 중단하고 직접 회전한다. Inspector의 inertiaDamping, snapStartSpeed, snapSmoothTime, maxAngularSpeed로 조정한다. scaled time 정지 중에는 회전 진행도 멈춘다. 이 추가 동작의 Play 검증은 미실행이다.

Unity 신규 코드 컴파일 및 Scene 생성 완료, Scene 누락 script=0, 발판 단위 scale/플레이어 부모 관계 확인. 원본 OceanOnly 및 Assets/Ocean diff 없음. Play Mode는 실행하지 않았다.
현재 Editor에 OceanMovementStage를 열었고 Play start Scene도 이 Scene으로 지정했다.

사용자 실행 확인 항목: 입력 없는 상태의 상대 위치 유지, 발판 회전·기울기 중 보행/정지/카메라 회전, 벽·경사·가장자리 제한, 발판 항적과 수면 반응. 이전 정적 공간의 통과 결과를 이번 동적 공간 통과로 확대하지 않는다.
