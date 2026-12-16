# Ocean — 현재 구현과 제작 기준

기준일: 2026-12-15. 바다 표현은 사용자 테스트를 통과한 기능이다. 과거 시점의 측정 파일·이미지는 당시 증거이며 현재 성능 수치나 실행 안내가 아니다.

## Scene과 자산

Sailing의 World 아래 Ocean과 Ocean Wave Field가 있다. Ocean은 특정 선박·플레이어의 자식이 아니다. 표시 영역은 DwtOceanRegion/DwtOceanPlacement, 파도 시간·접촉·항적은 DwtWaveField, 수면 맵은 DwtSurfaceMapCache가 담당한다.

원본 재질은 `Assets/Ocean/DWT/DynamicWaveTrains.mat`이다. 파고는 `_WaveHeightScale` 배율로 조절한다. 파형마다 상대 높이가 다르며 전 파도를 동일한 최고 높이로 자르지 않는다. 평균 파고 수동 보정 메뉴는 없다. 컬링에 필요한 보수적인 변위 경계와 사용자가 조정하는 파고 배율은 별개다.

현재 타일 자산은 `OceanTile16.asset`과 `OceanTilePatches16.asset`이다. 개별 타일 GameObject/Renderer를 만들지 않고 CPU 프러스텀 컬링 후 품질별 GPU 인스턴싱으로 제출한다. 거리별 테셀레이션과 픽셀 품질을 사용하며 테셀레이션 비활성/미지원 시 고정 격자 경로가 있다. 단일 Mesh의 여러 subMesh를 타일 인스턴스로 관리하는 구조가 아니다.

MeshRenderer는 Zone 가시성 전달용이며 실제 드로우는 DwtOceanRegion이 수행한다. MeshRenderer가 비활성이라는 사실만으로 바다가 표시되지 않는다고 판단하지 않는다. OceanRegionEditor가 씬 선택과 Frame Selected 경계를 제공한다.

## 파도 데이터 흐름

1. DwtWaveField가 공통 시간과 상호작용 데이터를 관리한다. 편집의 게임 시간 정지를 따른다.
2. DwtSurfaceMapCache가 BaseWave와 Interaction Compute Dispatch로 기본파와 접촉/항적 맵을 만든다. 두 Dispatch의 제출을 GPU 비동기 동시 실행이라고 해석하지 않는다.
3. Domain/Vertex가 맵의 높이를 합산하여 메시를 변위하고 인접 샘플로 큰 파도 노멀을 계산한다. 별도 Merge Dispatch는 없다.
4. 픽셀 셰이더는 기본 노멀 보간값, 소수 디테일 샘플, 조명·반사·Foam/Spray를 처리한다. 맵 범위 안에서 기본파 재합성과 항적 전체 순회를 반복하지 않는다. 맵 밖 fallback에는 직접 합성 비용이 남는다.
5. WaterInteractor와 선박 수면 질의는 같은 기본파 및 상호작용 체계를 사용한다. 자기 항적 제외 등 질의 정책을 시각 효과와 구분한다.

캐시는 기본 해상도 256, 범위 160m이며 texel 단위로 중심을 정렬한다. 캐시 두 맵은 같은 범위이고 멀리 떨어진 여러 Ocean을 각각 고해상도로 처리하는 clipmap은 아니다. 현재 캐시는 프레임 기준 갱신이며 정지 중 결과 재사용 최적화는 보류 중이다.

## 표시와 편집

Fixed/FollowTarget은 표시 영역 위치 정책이다. Fixed는 수동 배치, FollowTarget은 지정 대상 추종을 사용한다. 영역 좌표와 공통 Wave Field/OceanOffset이 파도 위상을 결정하므로 임의의 독립 재질·시간을 사용한 바다가 자동으로 이어진다고 가정하지 않는다. 회전·스케일·SeaLevel 제한은 Inspector의 설정 검사에 따른다.

잔물결 디테일은 조명용 패턴이며 DWT 파동 자체의 대체가 아니다. 자연스러운 혼합과 시간 변화로 반복을 완화하고 Foam은 마루 가까이 진해지도록 구성한다. Domain에서 큰 파도 노멀, PS에서 작은 디테일을 결합한다.

실내 진입 시 Ocean 표시를 제외하고 카메라 배경을 검게 전환한다. 갑판에서는 Ocean과 Skybox를 표시한다. 숨김은 Wave Field의 게임 시뮬레이션 해제를 의미하지 않는다.

편집 모드에서 수면을 선택하고 `Great Voyage/Ocean/Create linked adjacent region`을 실행하면 같은 Wave Field를 쓰는 인접 영역을 만든다. 겹치는 영역은 거부한다. 생성과 외부 표시 목록 등록은 한 번의 실행 취소로 함께 되돌린다.

분무·복소 위상·심해 충격·잔물결 텍스처를 다시 만들 때 기존 자산의 GUID와 파일 ID를 유지한다. 저장 범위는 생성한 텍스처와 연결이 바뀐 재질이다. 대상 경로의 자산 형식이 다르면 덮어쓰지 않는다.

## 파형 계산과 자원 수명

- DwtWaveField가 공통 파형 변수를 접촉 질의와 맵 생성에 전달한다. 상호작용 배열은 게임 시간이 흐르는 프레임마다 한 번 준비한다. 정지 중 완료된 GPU 응답은 재사용 배열에 복사하고, 재개 후 접촉과 항적에 반영한다.
- DwtOceanRegion은 카메라 제출마다 재질의 변위 계수를 한 번 읽고 타일별로 영향 범위를 계산한다.
- 비활성화 시 영역의 재질·등록과 캐시 텍스처, 요청 버퍼를 각 소유자가 해제한다. 맵이 없는 접촉 질의는 직접 합성 경로를 사용한다.

## 남은 범위

다중 카메라·멀리 떨어진 다중 영역·장치별 fallback과 장시간 자원/성능 검증은 모든 조합이 완료된 것이 아니다. [편집 모드 최적화](DeferredEditModeOptimization.md)는 전체 게임 구현 완료 후 재검토한다. 과거 타일 크기 비교와 FPS는 현재 실행의 보장값으로 사용하지 않는다.

## 참고 알고리즘과 출처

아래는 기존 프로젝트 기록에서 보존한 출처다. 이번 문서 정리에서 외부 저장소나 라이선스를 다시 확인하지 않았다.

Reference: Fournier, Laurain, Kraemer, Gilet and Sauvage, *Dynamic Wave Trains: A Procedural Approach to Spatially Varying Ocean Synthesis*, Computer Graphics Forum, 2026. https://doi.org/10.1111/cgf.70495

Public reference: https://git.unistra.fr/igg_astex/fournier-et-al-dynamic-wave-trains

Pinned commit: `98d0644887451fc7b636b017e7d2066867fd3beb`.

Local original: `References/DynamicWaveTrains` (Godot demo, outside Unity asset import). `References/DWTSource` contains the inspected shader snapshot. No code from the former 2D project's water implementation was used.


## Data provenance

`exemplar.exr` SHA256: `2905D7EE57364C5D0510AC85FD5EF1776F44FA19D3F577F907B91D66061AAB87`

`profile.exr` SHA256: `CE1A37944149994C5B9473F7CEC4F9A21F5D432E6B035E64BE099B2C3AE89E95`

Both are imported linear, uncompressed RGBAHalf with Box-filtered MIPs; repeat for exemplar, clamp for profile. They retain negative data. Readable texture data is retained for editor validation.

`DaySky.exr` is the reference demo's HDRI.exr. Its credits identify ambientCG Day Sky HDRI 063 B under CC0: https://ambientcg.com/view?id=DaySkyHDRI063B. Imported as a specular-prefiltered cubemap, used by the sky and environment reflection.

No LICENSE/COPYING file was found in the pinned repository. The sky's CC0 credit does not establish a license for the shader code or the two generated wave-data textures. Redistribution/commercial licensing for those sources remains unverified; no release or publication has been performed.
