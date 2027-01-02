# 룬 스매시 3D

실제 도시를 미니어처 디오라마처럼 만들고, 마법으로 무너뜨리는 3D 물리 파괴 게임입니다. Unity 6과 C#으로 만들었습니다.

![바르셀로나 에이샴플라 교차로](Images/street.jpg)

| 블랙홀 | 싱크홀 |
|---|---|
| ![벽과 바닥을 빨아들이는 블랙홀](Images/black-hole.jpg) | ![땅이 꺼져 무너지는 건물](Images/sinkhole.jpg) |

![사그라다 파밀리아에 떨어진 메테오](Images/meteor.jpg)

## 바로 플레이

1. [Releases](../../releases/latest)에서 `RuneSmash3D-Windows.zip`을 내려받아 압축을 풉니다.
2. `RuneSmashGame.exe`를 실행합니다. 설치는 필요 없습니다.

서명하지 않은 실행 파일이라 Windows가 경고 창을 띄울 수 있습니다. 64비트 Windows와 Direct3D 11 이상을 지원하는 그래픽카드가 필요합니다. 크게 무너지는 장면에서는 사양에 따라 화면이 잠깐 끊길 수 있습니다.

## 조작

| 입력 | 동작 |
|---|---|
| 왼쪽 드래그 | 그은 선대로 건물 베기 |
| 건물을 짧게 클릭 | 3초 뒤 터지는 폭탄. 같은 자리를 다시 클릭하면 강화 |
| 평평한 곳을 0.5초 누른 뒤 당겨 놓기 | 새총으로 창 발사 |
| F / G | 메테오 / 유성우 |
| C / X | 집속 미사일 / 블랙홀 |
| Z / T | 싱크홀 / 여러 건물을 묶는 연쇄 사슬 |
| 오른쪽 드래그 / 휠 / WASD | 회전 / 확대 / 이동 |
| Q / E | 사그라다 파밀리아에서 보는 높이 조절 |
| B | 다음 맵 |
| R / M / V | 처음 상태로 복원 / 소리 / 화면 흔들림 |

## 맵

| 맵 | 내용 |
|---|---|
| 에이샴플라 교차로 | 실제 건물 윤곽과 층수로 세운 교차로. 건물 36채가 벽과 바닥 17,070개로 나뉩니다. |
| 사그라다 파밀리아 | 공개된 높이에 맞춘 성당. 부재 2,422개로 나뉩니다. |
| 바르셀로나 전경 | 손그림 느낌으로 만든 도시 전체 |

창 배치, 옥상, 방의 구조는 지어낸 것이며 실제 건물의 복제가 아닙니다.

## 구현 내용

- **하중 계산**: 건물이 제 무게를 스스로 받칩니다. 한 곳이 부서지면 남은 부재가 나눠 받는 무게를 다시 계산하고, 한계를 넘은 이음부터 차례로 끊습니다. 계산은 게임용으로 단순화했습니다. ([Statics.cs](Assets/Game/Destruction/Statics.cs), [Bones.cs](Assets/Game/Destruction/Bones.cs))
- **베기와 파쇄**: 화면에 그은 선을 평면으로 바꿔 메시를 나누고 단면을 막습니다. 떨어진 덩어리는 부딪힌 자리부터 깨집니다. ([Section.cs](Assets/Game/Destruction/Section.cs), [Structure.cs](Assets/Game/Destruction/Structure.cs))
- **디오라마 화면**: 거리에 따른 흐림, 벽돌·회벽 표면, 먼지와 연기를 직접 만든 셰이더로 그립니다. ([Photo City.shader](Assets/Game/Resources/Photo%20City.shader), [PhotoLens.shader](Assets/Game/Resources/PhotoLens.shader))
- **데이터로 만드는 맵**: Python 스크립트가 건물 윤곽을 읽어 부재와 이음을 JSON으로 만듭니다. ([eixample.py](Models/eixample.py), [sagrada.py](Models/sagrada.py))
- **자동 검사**: Unity를 명령줄로 실행해 마법, 붕괴, 재시작을 확인합니다. 2027년 1월 2일 실행에서 148개 항목이 통과했습니다. ([Tests](Assets/Game/Tests))

AI 코딩 도구(Codex, Claude Code)를 함께 써서 개발했습니다.

## Unity에서 열기

1. Unity Hub에서 이 저장소의 루트를 추가합니다. 제작 버전은 **6000.7.1f1**입니다.
2. `Assets/Game/Game.unity`를 열고 Play를 누릅니다.

실행 파일은 아래처럼 만듭니다.

```text
Unity.exe -batchmode -quit -force-d3d11 -projectPath "<저장소 경로>" -executeMethod RuneSmash.Game.GameStudio.Build -gameBuildOut "<만들 exe 경로>"
```

## 해커톤 출품작

2026년 12월 20일 Campus War: AI Game Build에 팀으로 출품한 퍼즐 게임에서 시작했습니다. 출품작의 코드도 이 저장소의 `Assets/`에 있고 `Assets/RuneSmash.unity`로 실행합니다. 팀, 스테이지, 조작은 [해커톤 출품작 설명](HACKATHON.md)에 있습니다. 위의 게임은 대회 뒤에 `Assets/Game/`에서 새로 만든 것입니다.

## 사용 자료

| 자료 | 출처 | 라이선스 | 사용 범위 |
|---|---|---|---|
| 건물 윤곽과 층수 | [OpenStreetMap](https://www.openstreetmap.org/copyright), © OpenStreetMap contributors | [ODbL 1.0](https://opendatacommons.org/licenses/odbl/1-0/) | `Models/data/pau_claris_valencia.json`과 `Maps/Eixample.json`. 거리 방향으로 돌리고 윤곽·층수만 남겼습니다. 이 두 파일과 `Models/eixample.py`의 필지 표(`LOTS`)는 ODbL을 따르며, 플레이 화면 오른쪽 아래에 출처를 표시합니다. |
| 벽·바닥·나무껍질 표면 | [ambientCG](https://ambientcg.com) Plaster001, Plaster007, PaintedPlaster017, Concrete034, Asphalt031, Tiles143, Bricks097, Bricks059, RoofingTiles014A, Gravel022, Bark012 | CC0 1.0 | `Resources/Real/`의 00~04, 06~09, 11, 12번. 크기를 줄이고 색·요철·거칠기를 두 장으로 묶었습니다. |
| 나뭇잎 | ambientCG LeafSet010 | CC0 1.0 | `Resources/Real/leaves.png` |
| 성당과 주변 건물의 윤곽 | [OpenStreetMap](https://www.openstreetmap.org/copyright), © OpenStreetMap contributors | [ODbL 1.0](https://opendatacommons.org/licenses/odbl/1-0/) | `Models/data/sagrada_familia.json`과 `Maps/Sagrada.json` |

사그라다 파밀리아의 높이는 [안내 책자](https://sagradafamilia.org/documents/20142/1693659/SF_Booklet_10_20260227_digital_AF.pdf/b2061581-3ab8-b179-44b6-7825004f4162)와 [공식 블로그](https://blog.sagradafamilia.org/en/phases-construction-jesus-tower/)를 참고했습니다. 사진과 그림은 가져오지 않았습니다. Unity 기본 기능과 [URP](https://docs.unity3d.com/Packages/com.unity.render-pipelines.universal@17.7/manual/index.html), Input System은 Unity의 이용 조건을 따릅니다.
