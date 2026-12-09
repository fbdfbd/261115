# 에디터 도구

문서의 파일 경로는 별도 표시가 없으면 `Assets/WorkGame/` 기준입니다.

메뉴는 `Work Game` 아래에 있습니다. 에디터 도구의 위치를 옮겨도 메뉴 이름은 유지합니다.

| 작업 | 메뉴 / 코드 위치 |
| --- | --- |
| 업무 설정·CSV | `Work Game > Data Editor`, `Editor/Data/` |
| 샘플 업무 데이터 | `Work Game > Create Sample Data` |
| 말풍선 CSV | `Work Game > Import Feedback CSV` |
| 문서·그래프·상세 연결 | `Editor/Document/Work/` |
| 육성 UI 생성 | `Editor/Document/Care/` |
| 타이틀·옵션·저장 슬롯 UI | `Editor/Document/Game/` |
| 캐릭터 설정 | `Editor/Character/` |

아래 프리팹 생성 절차의 기본 치수는 도구 기본값이며 실제 프리팹에서 조절할 수 있습니다.

## 문서 프리팹 생성기

`Work Game > UI > Document Prefab Tool`에서 생성합니다. 기본 크기는 1300×800입니다.
중간 그래프+하단 버튼 또는 왼쪽 그래프+오른쪽 버튼 배치를 선택해 프리팹 하나를 저장합니다.
기존 한글 TMP 폰트를 기본으로 사용하며 제목/본문 폰트를 따로 지정할 수 있습니다.
루트에 종이색 배경 Image가 있고, 문서번호·우측 정렬한 시행 달·제목·디바이더와 추천 버튼 3개를 포함합니다.

`Body/GraphArea/GraphContent`는 비어 있는 그래프 영역입니다.
상하 배치의 `Body/ChoicesArea/ChoiceHeading`에는 좌측 제목과 우측 누르기 안내가 있습니다.
좌우 배치에서는 오른쪽에 제목 → 버튼 3개 → 누르기 안내 순서로 세로 배치됩니다.
`Body/ChoicesArea/ChoiceButtons/ChoiceA`~`ChoiceC`에는 중앙에 크게 표시하는 `ChoiceName`과
`Fill`이 있습니다. Choice 자체가 Button이며 Fill은 버튼 전체 크기를 덮고
글자 뒤에서 왼쪽부터 오른쪽으로 채워집니다. Fill의 Image.fillAmount에 처리 진행률을 연결합니다.
생성한 틀의 데이터와 홀드 입력은 `Connect Selected Paper` 메뉴로 연결합니다.

글자는 고정 높이와 자동 축소를 사용하지 않고 줄바꿈/선호 높이로 배치합니다.
문서 높이를 늘리면 남은 높이는 GraphContent가 사용합니다.
루트에는 ContentSizeFitter를 사용하지 않으므로 직접 지정한 높이를 유지합니다.
매우 큰 폰트나 긴 내용으로 최소 필요 높이가 커지면 루트 높이도 늘려 주세요.
작은 화면에서 전체 문서를 스크롤하려면 외부 ScrollRect로 감싸서 사용합니다.
`생성 후 씬에도 배치`를 켜면 선택한 Canvas 아래에 넣거나, 선택한 Canvas가 없으면
CanvasScaler가 설정된 미리보기 Canvas를 새로 만듭니다. UI 입력용 EventSystem은 포함하지 않습니다.

## 그래프 내부 프리팹 생성기

`Work Game > UI > Graph Prefab Tool`에서 표현을 고르고 생성합니다.
`기본 5종 한 번에 생성`으로 세로 막대 / 가로 막대 / 원형 별점 / 등급 / 숫자 카드 틀을 저장할 수 있습니다.
숫자 카드는 도입 비용·재고량·에너지·행정절차·불량률·참여 기회·이해충돌·협업의 예시를 선택할 수 있습니다.
일괄 생성은 기존 파일을 덮어쓰지 않고 새 이름으로 저장합니다.

문서 프리팹을 Prefab Mode로 열고 `Body/GraphArea/GraphContent`를 선택합니다.
툴의 GraphContent 칸에 해당 객체를 넣고, 생성한 내부 프리팹을 골라 `GraphContent에 넣기`를 누르세요.
직접 GraphContent 아래로 프리팹을 드래그해도 됩니다. 루트 앵커는 Stretch, 여백은 0입니다.
단독으로 열린 내부 프리팹보다 부모 문서 안에서 크기를 확인하세요.
배치 버튼은 Undo를 지원하고 GraphContent의 최소 높이를 확보합니다. 기존 자식은 삭제하지 않으므로
다른 그래프를 시험할 때는 이전 인스턴스를 직접 빼고 한 종류씩 확인하세요.

문서별 크기는 문서 Prefab Variant를 만든 다음 문서의 크기, GraphContent의 LayoutElement / Min Height,
본문의 가로 배치 비율과 간격을 조절하면 됩니다. 내부 그래프도 별도 Variant로 만들 수 있습니다.
프리팹에는 A/B/C의 예시만 있으며 게임 데이터와의 연결은 나중에 합니다.
각 후보의 `ValueLabel` / `CandidateName`을 수정할 수 있습니다.
세로·가로 막대는 Unity 기본 `BarSlider`입니다. Inspector의 Min Value / Max Value / Value로 조정합니다.
세로는 Bottom To Top, 가로는 Left To Right이며 정수 값, 손잡이 없음, 조작 불가로 설정됩니다.
실제 데이터를 연결할 때 Slider.value와 ValueLabel을 함께 갱신하세요. 예시 라벨은 자동 연동되지 않습니다.
별점은 Unity 기본 `UI/Skin/Knob.psd` 원형 이미지 5개입니다.
원형 별점의 CandidateA/B/C 자체가 HorizontalLayoutGroup입니다.
각 Candidate 바로 아래에 CandidateName과 Dot1~Dot5 이미지만 있습니다.
Candidate의 HorizontalLayoutGroup / Spacing으로 간격을 조절하고,
라벨과 원의 크기는 각 RectTransform의 Width / Height로 직접 조절합니다.
Child Control Size와 Child Force Expand는 꺼져 있고, 별점 쪽에는 LayoutElement가 없습니다.
원의 색상으로 채운 원과 흐린 원을 표시합니다.
내부 프리팹에는 버튼이 없고 문서의 ChoiceA/B/C 버튼을 사용합니다.

## 업무 코어 보조 창

1. Unity에서 스크립트 컴파일이 끝나면 `Work Game > PoC`를 엽니다.
2. Config에 `Assets/WorkGame/Data/WorkConfig.asset`을 넣습니다. 기본값으로 자동 선택됩니다.
3. `Start / Restart`를 누르고 선택지를 0.5초간 누릅니다.
4. `+120 seconds`로 시간을 넘긴 뒤 `퇴근`, `다음 달`을 누릅니다.

Play 모드나 게임 씬 없이 에디터에서 실행됩니다. 실제 시간 진행은 `Real time`으로 조정합니다.
누르기를 멈추거나 선택지 밖으로 드래그하거나 창의 포커스를 잃으면 누르기가 취소됩니다.
실시간을 끄면 누르기 진행도 멈춥니다. 선택지를 테스트할 때는 실시간을 켜세요.
PoC 창은 숫자·단위, 별점 기호, 등급 문자를 표시합니다. 막대는 숫자와 비율로 확인합니다.
이 창은 업무 코어 확인용입니다. 전체 업무·육성·저장 흐름은 `01_Title` → `02_Game`에서 확인합니다.

기본 데이터가 없다면 `Work Game > Create Sample Data`를 실행하세요.
생성기를 다시 실행해도 기존 설정·카테고리·월 계획은 보존됩니다.
샘플 수량, 보너스, 근태 감소량은 테스트용 임시 밸런스입니다.

