# 테스트와 검증

## 전체 EditMode 테스트

Unity의 **Window > General > Test Runner > EditMode**에서 `WorkGame.Tests` 전체를 실행합니다.
테스트는 `Tests/Editor`의 기능별 폴더에 있으며 어셈블리·클래스명은 폴더 이동 전과 같습니다.
테스트 메서드 위의 한 줄 주석으로 검증 목적을 확인할 수 있습니다.

| 폴더 | 검증 대상 |
| --- | --- |
| `Work` | 시간·제출·평가·강화·배치·풀·데이터·문서 표시 |
| `Care` | 스토리·선택·약속·성장·엔딩·도입 |
| `Flow` | 회차 생성·복원·재연결·정산·화면 전환·다음 달 |
| `Save` | JSON 호환·슬롯·체크포인트·계승·실패 시 상태 보존 |
| `Audio` | 업무·육성·캐릭터 효과음, BGM 선택·세션·필터 |
| `Game` | 해상도와 화면 비율 정책 |

## 연결된 Unity 에디터에서 CLI 실행

프로젝트 루트에서 실행합니다. 로컬 Unity 에디터와 Pipeline 패키지가 연결되어 있어야 합니다.
컴파일이 실패했으면 이전 어셈블리의 테스트 결과를 현재 코드의 검증으로 사용하지 않습니다.

```powershell
unity command script recompile --caller plugin --skill unity-pipeline --project-path C:/Unity/261115 --format json
unity command script recompile_status --caller plugin --skill unity-pipeline --project-path C:/Unity/261115 --format json
unity command test run --mode editor --async-tests true --caller plugin --skill unity-pipeline --project-path C:/Unity/261115 --format json
unity command test status --detail failures --caller plugin --skill unity-pipeline --project-path C:/Unity/261115 --format json
```

재컴파일 상태가 `completed` 또는 `up_to_date`이고 `failed: false`인 것을 확인한 뒤 테스트를 실행합니다.
비동기 테스트 상태는 `completed`가 될 때까지 확인합니다. 완료 결과의 `summary.failed`가 0이어야 합니다.
일부 테스트는 의도적인 저장 실패 로그를 `LogAssert.Expect`로 검증하므로 콘솔의 빨간 로그 개수만으로 실패를 판단하지 않습니다.
콘솔을 지우지 말고 실패 결과와 스택을 확인하세요.

2026-12-09 폴더·문서 정리 후 Unity EditMode 295개와 .NET 보조 테스트 66개가 통과했습니다. 이후 변경의 결과는 해당 실행 보고서로 확인합니다.
`Logs`는 Git에서 제외되는 실행 결과 폴더이며 영구 테스트 원본은 `Tests/Editor`입니다.

## 데이터와 보조 도구

```powershell
python Tools/work_document_data.py check
dotnet run --project Tools/WorkGameCheck/WorkGameCheck.csproj
```

Python 검사는 업무 SO·CSV·JSON 스냅샷을 비교합니다. `check`는 읽기 전용이며 `export`는 데이터를 갱신합니다.
.NET 보조 도구는 `WorkSystemTests`, `WorkPresenterTests`, `WorkDeskLayoutTests`만 실행합니다.
설치된 Unity 6000.3.23f1의 관리 DLL, 프로젝트의 `Library`와 NUnit 패키지, .NET 9 SDK가 필요합니다.
Unity 에셋·씬·화면 수명·나머지 테스트를 대체하지 않습니다. 전체 검증의 기준은 Unity EditMode 실행입니다.

## 폴더 정리 후 확인할 것

- 이동한 스크립트·문서의 `.meta`와 GUID 보존.
- `.asmdef` 경계와 기존 씬·프리팹·SO 참조 유지.
- 문서 상대 링크와 도구의 파일 경로.
- 컴파일과 전체 EditMode 테스트.

이 검사는 실제 Game View의 시각·음향·입력 수동 확인과 구분합니다.

## 현재 데이터 대조 기록

2026-12-09 폴더 정리 중 `work_document_data.py check`는 15개 카테고리·675개 지표를 확인했습니다.
3번 카테고리의 20번째 지표에서 SO 단위 `m2`와 CSV/JSON 단위 `㎡`의 표기 차이 1건을 보고합니다.
폴더 정리 전후 해당 SO·CSV·JSON을 변경하지 않았으며 이 차이는 콘텐츠 정리 대상으로 남깁니다.
