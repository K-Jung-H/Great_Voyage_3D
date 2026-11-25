# 1-1 기본 이동·카메라

상태: **1-1 완료**. 초기 정적 공간 및 이후 Ocean 이동 환경의 카메라/입력 수정 후 사용자 이동 테스트 통과 확인. 현재 규칙과 조작법은 루트 README 및 OceanMovementStage.md를 우선 참조한다. 아래 내용은 초기 구현 기록이다.

2026-11-25. 구현 범위는 별도 MovementStage 개발 Scene의 기본 이동과 카메라다.
기존 OceanOnly·선박·수면 코드와 BuildSettings는 변경하지 않았다.

## 구현

- 단순 Cube 바닥/벽/경사와 화살표 임시 Sprite 8개를 Editor에서 저장했다.
- Player/Move 입력은 기존 InputActionAsset의 복제본을 소유하여 기존 입력 상태에 영향을 주지 않는다.
- 월드 XZ 고정 8방향. 대각선 정규화. 카메라 회전은 오른쪽 마우스 드래그.
- 회전 중 이동을 차단하고 종료 때 카메라→대상 방향과 월드 축에 따라 축/부호 매핑 갱신.
- 현재 구간은 가장 가까운 cardinal(90도), 경계는 다음 구간 귀속. 초기 구현 설정이며 사용자 확정 수치가 아니다.
- CapsuleCast 장애물 제한, 짧은 하위 이동 단계, 중심/주변 바닥 지지 검사로 추락 방지. 경사는 허용 높이/각도 안에서 추종.
- Sprite는 카메라 상대 방향의 화살표이며 이동 중 노란색, 정지 흰색이다. 애니메이션 프레임은 1-6 범위.
- terrain layer bit 30은 Scene 자체 개발 공간 격리에만 사용. 전역 layer 이름/물리 설정은 변경하지 않았다.

## 사용

`Great Voyage/Open Movement Stage` 메뉴로 단독으로 연다. 기존 Play start Scene이 OceanOnly로 지정된 환경에서도 이 Scene을 실행하도록 메뉴가 Editor Play start Scene을 MovementStage로 지정한다. Ocean을 검토하려면 같은 Editor 설정을 OceanOnly로 되돌린다.
이동은 기존 Player/Move의 키보드/게임패드 바인딩, 카메라는 마우스 오른쪽 드래그.
Move/speed/step/slope/camera 민감도는 초기 검토값이다.

## 검증과 다음 범위

Unity가 신규 스크립트를 컴파일하고 Editor 생성 메서드를 실행했다. 생성 Scene 누락 script=0, 직렬화 입력/카메라/Sprite 참조 확인. Play Mode 및 테스트는 아직 실행하지 않았다.
사용자 확인 후 벽·바닥 끝·경사 왕복, 8방향 속도, 카메라 사분면별 입력 대응, 회전/이동 배타를 검증해야 한다. 충돌 코너 처리와 가파른 지형은 실행 결과에 따라 보정한다.

Zone/masking/TP/선원/선박 부착은 이후 분할 범위다. 캐릭터 상호 밀어내기는 현재 범위에서 제외한다.
기존 감사 문서의 시험 선박 해석은 사용자 설명으로 정정되었다. 수면과 선박은 완료된 기준선으로 보존한다.
