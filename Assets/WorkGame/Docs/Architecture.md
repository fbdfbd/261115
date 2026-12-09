# 코드 구조와 책임

## 계층과 기능 폴더

| 계층 | 책임 | 주요 기능 폴더 |
| --- | --- | --- |
| `Runtime/Domain` | Unity에 의존하지 않는 모델·규칙·저장 DTO | `Work`, `Care`, `Game`, `Save` |
| `Runtime/System` | 업무·육성·대화·회차·저장·오디오 처리 | `Work`, `Care`, `Game`, `Save`, `Audio` |
| `Runtime/Data` | SO 설정, 생성, 검사 | `Work`, `Care`, `Audio` |
| `Runtime/Presenter` | 시스템과 입력·화면 연결, 씬 수명 관리 | `Work`, `Care`, `Game`, `Save`, `Flow`, `Audio`, `Character`, `Shared` |
| `Editor` | 데이터 편집과 에디터 도구 | `Data`, `Work`, `Audio`, `Character`, `Document` |
| `Tests/Editor` | 기능별 EditMode 테스트 | `Work`, `Care`, `Game`, `Save`, `Flow`, `Audio` |

위 경로는 `Assets/WorkGame/` 기준입니다. `Presenter`의 각 기능 안에 관련 `Views`를 둡니다.
`WorkDocumentStyleSO`는 화면 스타일을 다루므로 `Presenter/Work`에 둡니다.

## 회차 생성과 화면 연결

| 클래스 | 소유하는 책임 |
| --- | --- |
| [WorkRoot](../Runtime/Presenter/Flow/WorkRoot.cs) | 씬 참조, 외부 UI 입력, 시간 전달, 시작·종료 조립 |
| [WorkRunSession](../Runtime/System/Game/WorkRunSession.cs) | 업무·강화·육성·대화 시스템의 생성·복원·종료 |
| [WorkPresentationSession](../Runtime/Presenter/Flow/WorkPresentationSession.cs) | Presenter 생성·연결·해제·종료. 게임 시스템은 소유하지 않음 |
| [WorkSaveSession](../Runtime/System/Save/WorkSaveSession.cs) | 업무 시작·육성 진입·엔딩 선택 전의 저장 이벤트 연결 |
| [WorkSaveFlushScheduler](../Runtime/Presenter/Save/WorkSaveFlushScheduler.cs) | 화면 전환 이후 디스크 저장 예약, 비활성화·종료 시 반영 |

복원 대상 시스템을 먼저 새로 만들고 검증에 성공한 뒤 현재 회차를 교체합니다.
검증 실패 시 새 시스템만 정리하며 현재 회차와 체크포인트를 유지합니다.
SO 설정과 서류는 실행용 데이터로 복사하므로 플레이가 원본 SO를 변경하지 않습니다.

## 진행과 표시

| 클래스 | 책임 |
| --- | --- |
| [WorkSystem](../Runtime/System/Work/WorkSystem.cs) | 업무 시간, 홀드 제출, 이월, 퇴근, 월급·분기 평가 |
| [CareSystem](../Runtime/System/Care/CareSystem.cs) | 편성·수업료·성장·가구·엔딩 조건 |
| [CareFlowSystem](../Runtime/System/Care/CareFlowSystem.cs) | 도입·귀가·대화·결과·스토리·약속·다음 달·엔딩 순서 |
| [WorkSceneFlow](../Runtime/Presenter/Flow/WorkSceneFlow.cs) | 정산 확인, 전환 대기, 화면 표시·버튼 활성 조건 |
| [WorkFlowRoot](../Runtime/Presenter/Flow/WorkFlowRoot.cs) | 화면 그룹과 전환 연출 연결. 화면 갱신만으로 게임을 진행하지 않음 |

`WorkPhase.Finished`는 12월 업무가 끝났다는 뜻입니다. 육성 결과와 엔딩은 `CareFlowSystem`에서 이어집니다.
정산 확인과 전환 완료는 중복 호출되어도 같은 달의 육성 효과를 반복 적용하지 않습니다.
기존 읽음 기록, 저장 형식, UI 입력 연결은 [저장 문서](Save.md)와 각 [설정 가이드](Setup/README.md)를 참고하세요.

## 어셈블리 경계

| 정의 파일 | 포함 범위 |
| --- | --- |
| `Runtime/WorkGame.asmdef` | Domain·System·Data |
| `Runtime/Presenter/WorkGame.Presentation.asmdef` | Presenter와 View |
| `Editor/WorkGame.Editor.asmdef` | 일반 에디터 도구 |
| `Editor/Document/WorkGame.DocumentEditor.asmdef` | UI 프리팹 생성·연결 도구 |
| `Tests/Editor/WorkGame.Tests.asmdef` | EditMode 테스트 |

기능별 하위 폴더는 새 어셈블리를 만들지 않습니다. 같은 어셈블리의 partial 클래스도 기능별 위치에서 합쳐집니다.
`System/Save`의 `WorkSaveState`, `CareSaveState`, `CareFlowSaveState`는 각 시스템의 캡처·복원 구현입니다.

## 코드 읽는 순서

1. [WorkRoot](../Runtime/Presenter/Flow/WorkRoot.cs) → [WorkRunSession](../Runtime/System/Game/WorkRunSession.cs): 씬 시작과 생성·복원.
2. [WorkPaper](../Runtime/Domain/Work/WorkPaper.cs) → [WorkRules](../Runtime/Domain/Work/WorkRules.cs) → [WorkSystem](../Runtime/System/Work/WorkSystem.cs): 업무 규칙.
3. [CareSystem](../Runtime/System/Care/CareSystem.cs) → [CareFlowSystem](../Runtime/System/Care/CareFlowSystem.cs): 육성과 진행 순서.
4. [WorkSceneFlow](../Runtime/Presenter/Flow/WorkSceneFlow.cs) → [WorkFlowRoot](../Runtime/Presenter/Flow/WorkFlowRoot.cs): 정산·화면 전환.
5. [WorkSaveSystem](../Runtime/System/Save/WorkSaveSystem.cs) → [GameSaveFormat](../Runtime/System/Save/GameSaveFormat.cs) → [GameSaveValidator](../Runtime/System/Save/GameSaveValidator.cs): 저장 처리.
6. [기능별 테스트](Testing.md): 정상 동작과 오류 경계의 실제 예제.
