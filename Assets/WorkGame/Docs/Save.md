# 저장 시스템

PlayerPrefs에 JSON으로 저장합니다. 자동 1개 + 수동 4개, 총 5칸입니다.
기존 WorkRoot와 WorkFlowRoot에 자동 저장과 복원 분기를 연결했으므로 새 컴포넌트를 붙일 필요가 없습니다.

## 저장 시점

| 시점 | 이어하기 위치 |
| --- | --- |
| 매월 업무 시작 | 해당 월의 0초. 제출·팩스 등 도중 행동은 취소 |
| 급여 정산 확인 후, 육성 첫 진입 | 급여 정산은 생략. 퇴근 반응/약속 결과부터 다시 시작 |
| 12월 육성 결과 확인 후 | 저장 당시 엔딩 후보 최대 5개. 후보 한 개면 바로 그 엔딩 |

육성 중 가구 구매·장착, 대화, 시간표 편성, 육성 결과창 표시 도중에 종료해도 육성 시작으로 돌아갑니다. 업무 스킬 구매는 즉시 공용 저장되며 되돌아가지 않습니다.
수동 저장도 **현재 루프의 시작 상태**를 복사합니다. 종료할 때 진행 중 상태로 덮어쓰지 않습니다.
엔딩을 읽거나 대화를 끝낸 기록은 별도로 즉시 저장하며, 슬롯을 불러오거나 새 게임을 시작해도 유지합니다.

## UI와 호출 연결

게임 씬 안에서 C# 코드로 호출:

```csharp
bool saved = workRoot.SaveManual(1); // 1~4
bool loaded = workRoot.LoadAuto();
bool loadedSlot = workRoot.LoadManual(2); // 1~4
string error = workRoot.SaveError;
```

타이틀에서 게임 씬으로 넘어가기 **전에** 요청합니다:

```csharp
WorkStartRequest.ContinueAuto(); // 자동 저장 이어하기
// 또는 WorkStartRequest.LoadManual(1);
// 또는 WorkStartRequest.NewRun();
SceneManager.LoadScene("02_Game");
```

요청은 게임 씬의 WorkRoot.Start가 한 번 소비합니다. 불러오기에 실패하면 새 게임으로 덮어쓰지 않습니다.
요청 없이 게임 씬을 직접 실행하면 기존처럼 새 게임을 시작하고 자동 슬롯을 갱신합니다.

슬롯 목록·삭제 등은 같은 저장 서비스로 연결합니다:

```csharp
var saves = new WorkSaveSystem(new PlayerPrefsSaveStore());
bool exists = saves.HasSave(SaveSlot.Manual1);
if (saves.TryLoad(SaveSlot.Manual1, out var info, out var error))
{
    // info.Work.Month, info.Point, info.SavedAtUtc로 슬롯 표시
}
saves.Delete(SaveSlot.Manual1); // 읽음 기록은 삭제하지 않음
```

키는 `WorkGame.Save.Auto`, `WorkGame.Save.Manual1`~`Manual4`, `WorkGame.Save.Profile`입니다. 저장 키와 버전 1을 유지합니다.
Profile에는 엔딩·대화 읽음 기록과 모든 슬롯이 공유하는 최신 구매 스킬 ID를 보관합니다.

## 새 회차 계승

- 업무 스킬 구매 성공 시 공용 프로필에 즉시 저장합니다. 새로하기와 이어하기 모두 공용 스킬을 적용하고 현재 트리 SO로 효과를 다시 계산합니다.
- 남은 숙련포인트·현금·가구·달이 스탯·친밀도는 계승하지 않습니다.
- 육성 중 아직 확정하지 않은 가구 구매 등은 기존 시작 체크포인트 복원 규칙에 따라 되돌아갑니다.
- 슬롯 불러오기는 스킬 목록만 최신 공용 기록으로 교체합니다. 숙련포인트는 해당 슬롯의 시작 값으로 복원하며 이미 구매한 스킬 비용을 다시 차감하지 않습니다.
- 이전 버전 슬롯의 구매 스킬은 최초 한 번만 공용 기록에 합칩니다. 이전 완료 후에는 과거 슬롯의 스킬 목록을 사용하지 않습니다. 저장 버전과 슬롯 키는 유지합니다.
- 스킬 계승 기록은 슬롯 삭제로 지워지지 않습니다. 엔딩·대화 읽음 기록을 갱신해도 유지됩니다.

## 책임 분리

| 구성 | 책임 |
| --- | --- |
| [GameSaveData](../Runtime/Domain/Save/GameSaveData.cs) | 저장 DTO. 숫자·ID·기록만 포함 |
| [WorkSaveSystem](../Runtime/System/Save/WorkSaveSystem.cs) | 슬롯·시작 체크포인트·공용 기록과 계승 관리 |
| [GameSaveFormat](../Runtime/System/Save/GameSaveFormat.cs) | JSON 변환과 이전 형식의 기본값 보정 |
| [GameSaveValidator](../Runtime/System/Save/GameSaveValidator.cs) | 버전·필수 데이터·루프 시작 상태의 일관성 검사 |
| 각 System의 RestoreSave | 계획 지문·서류 ID·가구·엔딩·대화 참조와 수치 범위 검사 |
| [IGameSaveStore](../Runtime/System/Save/IGameSaveStore.cs) | 저장 매체의 읽기·쓰기·삭제 계약 |
| [PlayerPrefsSaveStore](../Runtime/System/Save/PlayerPrefsSaveStore.cs) | PlayerPrefs 접근과 디스크 반영 |
| [WorkSaveFlushScheduler](../Runtime/Presenter/Save/WorkSaveFlushScheduler.cs) | 화면 전환에 맞춘 체크포인트 디스크 저장 예약 |

체크포인트는 선택 기능인 `IGameCheckpointStore.WriteCheckpoint`를 사용합니다.
예약 저장을 지원하지 않는 저장소는 일반 `Write`를 사용합니다.
수동 슬롯 복사·공용 기록·삭제는 즉시 디스크에 반영합니다.
검증이나 쓰기가 실패하면 메모리 체크포인트를 교체하지 않습니다.

## 형식과 오류

읽음 기록 파일의 오류는 `saves.ProfileError`로 확인할 수 있습니다.
업무는 Seed로 다시 생성하며, 저장 당시와 업무 설정/생성 결과가 달라졌으면 복원을 거부합니다.
육성 가구·엔딩·대화의 저장 ID가 삭제된 경우도 복원 오류로 알려줍니다.
현재 형식 버전은 1입니다. 기존 육성 저장 JSON은 같은 DTO와 필드로 읽습니다.
Unity JsonUtility는 null인 육성·진행 참조를 빈 객체로 읽으므로 새 업무 전용 저장은
`WorkOnly: true`와 업무 데이터만 기록합니다. 읽을 때만 Care/Flow를 null로 복원합니다.
이 구분자가 없는 손상된 육성 데이터를 업무 전용 저장으로 간주하지 않습니다.
업무 전용 구분자와 실제 육성 데이터가 함께 들어 있으면 거부합니다.

과거에 구분자 없이 작성된 업무 전용 저장의 빈 육성 객체는 손상된 육성 저장과 구별할 수 없어 자동 변환하지 않습니다.
일반 게임의 기존 육성 저장·공용 기록·슬롯 키·계승 규칙은 유지합니다.

## 유닛테스트

Unity **Test Runner > EditMode > WorkGame.Tests**에서 실행합니다.
저장 테스트는 `Tests/Editor/Save`, 실제 Root 복원 테스트는 `Tests/Editor/Flow`에 있습니다.
[테스트 안내](Testing.md)에서 전체 실행 방법을 확인하세요.
실제 PlayerPrefs 대신 메모리 저장소를 써서 플레이 중 저장 파일을 건드리지 않습니다.

- 자동 저장 시점, 자동 1개/수동 4개 독립성, 타이틀의 1회 이어하기 요청
- 업무 타이머·보상·팩스 롤백, 육성 수업료·가구·스텟·대화 롤백
- 확정한 육성/강화/가구 유지, 이월 서류·분기 평가·난수 보상 복원
- 약속 결과의 중복 적용 방지, 엔딩 1개/5개/백수 복귀, 읽음 기록 유지
- 잘못된 JSON/버전/중첩 데이터/업무 원본 거부, 저장 실패 시 체크포인트 유지
- 프레임별 저장 방지, long 현금, 음수 친밀도, 주요 스텟 자동 합산

자동 검증 범위와 실행 방법은 [테스트 안내](Testing.md)를 참고하세요. 실제 플레이 화면 확인은 별도로 진행합니다.
