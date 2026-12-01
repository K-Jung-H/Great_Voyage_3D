후속 변경: 패턴 생성과 혼합 방식은 [Foam·Detail 개선](OceanFoamDistribution.md)으로 갱신되었다. 아래의 사인파 기반 텍스처 설명은 초기 구현 기록이다.

# Domain 노멀과 Wave Detail

2026-12-01 현재 DynamicWaveTrains Material에 적용했다.

- 기본 노멀: DwtWorldVertex에서 기본파+상호작용 합산 높이의 중앙 차분을 계산한다. Domain과 일반 Vertex가 공유하고, PS에서는 보간된 값을 정규화한다. PS의 기본 노멀용 4방향 높이 조회를 제거했다. CS 맵 밖에는 기존 직접 합성 기반 차분을 사용한다.
- 디테일: WaveDetailNormal.asset, 256×256 linear RGBA32, Repeat, trilinear, MIP, anisotropy 4. 정수 주파수의 주기 함수 18개를 seed 7129로 합성한 높이 기울기에서 생성한 RGB 노멀이다. Unity 압축 노멀 인코딩이 아닌 명시적인 RGB 인코딩이다.
- PS는 디테일 활성 거리에서 두 번 샘플한다. 월드 Ocean XZ 좌표에 대해 서로 다른 크기(1 및 1.37), 회전(cos=.6/sin=.8), 이동 속도를 사용한다. 회전한 UV에서 얻은 노멀 방향도 원래 좌표로 되돌린다.
- 보간된 수면 노멀의 접평면에 디테일을 합성한다. 거품·항적 발생 입력 및 수면 높이, 선박 조회, 컬링 경계는 디테일로 변경하지 않는다. DWT 잔물결 대체가 아니다.
- 기본 Strength .18, Repeat 3m, Drift .08, Fade 45m. Fade의 절반 거리부터 감쇠한다. Strength=0으로 디테일만 끌 수 있다. 시간은 공통 OceanTime이다.
- Flat test 변형은 기본 노멀 계산을 생략하도록 전 단계 keyword로 변경했다. Depth에서는 사용하지 않는 노멀 출력은 컴파일러의 dead code 제거 대상이다.

확인: 실제 카메라의 테셀레이션/고정 격자 출력을 모두 캡처했고 원래 테셀레이션 설정으로 복원했다. 두 Shader 메시지 없음. 초기 경고는 DwtSurfaceHeight 반환 경로를 명시적으로 초기화해 해결했다. 출력은 Temp/OceanWaveDetail.png 및 OceanWaveDetailFallback.png.

현재 작은 패턴은 조명 디테일이며 별도 색상 텍스처는 추가하지 않았다. 시간 변화의 장시간 시각 평가, LOD 경계 및 GPU 성능 재측정은 미완료다. CS 맵 밖 직접 합성의 Domain 차분 비용은 맵 내부보다 크며 기존 캐시 범위 제한은 여전히 남아 있다. Foam/Spray의 생성 빈도·지속 상태 개선은 이번 변경 범위가 아니다.
