# 판정 말풍선

대사 CSV·임포터·설정 SO·선택 로직·View가 연결되어 있습니다.
경로는 `Assets/WorkGame/` 기준입니다.

## 데이터와 단계

`Samples/Feedback.csv`에는 성공 5단계 각 10개, 실패 3단계 각 10개로 총 80개 대사가 있습니다.
열은 `Id`, `Result`(Success/Failure), `Tier`, `Text`입니다. 문구 수정 시 Id를 유지합니다.
`Work Game > Import Feedback CSV`로 대사 SO를 갱신하며 기존 단계 설정은 유지합니다.

| 설정 | 현재 시작 횟수 |
| --- | --- |
| 성공 1~5단계 | 1, 2, 4, 6, 10 |
| 실패 1~3단계 | 1, 3, 5 |

기준은 `Data/WorkFeedbackSettings.asset`에서 변경합니다.
이번 달 정답·오답 횟수를 따로 사용하고 방금 제출한 결과를 반영한 뒤 단계를 선택합니다.
같은 대사 풀에서는 가능한 경우 직전 대사를 피합니다. 분기 평가 등급과는 별개입니다.

## 연결

1. WorkSystem이 제출 결과를 확정하고 `PaperSubmitted` 이벤트를 보냅니다.
2. WorkPresenter가 WorkFeedback에 결과를 전달해 문구를 선택합니다.
3. WorkFeedbackView가 연결된 말풍선 풀에 표시하고 효과음을 요청합니다.
4. 풀에 표시할 자리가 없으면 대기열에 넣고 먼저 표시한 말풍선의 종료를 앞당깁니다.

판정을 매 프레임 Changed/Refresh에서 추측하지 않습니다.
WorkRoot의 Feedback View / Feedback Lines / Feedback Settings를 연결합니다.
상세 생성·씬 연결은 [도구](../Tools.md)와 [씬 설정](../Setup/SceneSetup.md)을 참고하세요.

## 표시와 차단

- View는 연결된 중복 없는 말풍선을 최대 3개 사용합니다.
- 성공·실패 배경색과 등장·이동·퇴장 시간은 View에서 조절합니다.
- 말풍선을 좌클릭하면 종료 연출을 앞당깁니다. 본문 Graphic의 입력은 끄고 배경에서 클릭을 받습니다.
- 방해 금지를 켜면 표시 중인 말풍선과 대기열을 비웁니다. 해제해도 이전 알림을 다시 재생하지 않습니다.
- 월 변경·연결 해제 시 표시와 트윈을 정리합니다.
- 정오 판정·근태·월 진행은 말풍선 연출 완료를 기다리지 않습니다.

검증은 [업무 효과음 테스트](../../Tests/Editor/Audio/WorkSfxTests.cs)와
[업무 스킬 테스트](../../Tests/Editor/Work/WorkSystemTests.cs)를 참고하세요.
