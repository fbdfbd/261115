# 달이메이커 개발 안내

Unity **6000.3.23f1** 기반의 업무·육성 시뮬레이션입니다.
게임 소개와 조작은 [프로젝트 README](../../README.md), 개발 문서는 [Docs](Docs/README.md)에서 확인합니다.

## 시작하기

1. 지정된 Unity 버전으로 프로젝트를 엽니다.
2. `Scenes/01_Title.unity`에서 Play를 시작합니다. 새 게임과 이어하기는 `02_Game`으로 이동합니다.
3. 코드 변경 후 Unity Test Runner의 EditMode에서 `WorkGame.Tests` 전체를 실행합니다.

`02_Game`을 직접 실행하면 새 회차를 시작하고 자동 저장 슬롯을 갱신합니다.
저장 복원 확인은 타이틀의 이어하기를 사용하세요.

## 폴더

| 위치 | 내용 |
| --- | --- |
| `Runtime/Domain/` | 업무·육성·공통·저장 데이터와 규칙 |
| `Runtime/System/` | 게임 로직, 진행, 회차 구성, 저장·오디오 서비스 |
| `Runtime/Data/` | ScriptableObject 설정과 데이터 생성·검사 |
| `Runtime/Presenter/` | 기능별 화면 연결, 씬 Root, View·연출 |
| `Editor/` | 데이터 편집, UI 프리팹 생성, 캐릭터 설정 도구 |
| `Tests/Editor/` | 업무·육성·저장·진행·오디오별 EditMode 테스트 |
| `Docs/` | 구조, 규칙, 저장, 도구와 Inspector 연결 가이드 |
| `Scenes/`, `Prefab/`, `Data/` | 게임 씬·프리팹·실제 설정 에셋 |
| `Art/`, `Animation/`, `Audio/` | 시각·애니메이션·오디오 리소스 |
| `Samples/` | 업무 CSV·JSON, 육성·대화 편집 원본 |

코드의 계층 안에서는 `Work`, `Care`, `Game`, `Save`, `Audio` 등 기능별로 나눕니다.
`Presenter`에는 `Flow`, `Character`, `Shared`도 있으며 각 기능의 화면은 해당 폴더의 `Views`에 둡니다.
모든 기능에 같은 하위 폴더가 필요한 것은 아닙니다.

## 먼저 읽을 문서

| 목적 | 문서 |
| --- | --- |
| 시스템 책임과 코드 읽는 순서 | [구조](Docs/Architecture.md) |
| 현재 게임 진행·기본 규칙 | [규칙](Docs/GameRules.md) |
| 자동·수동 저장과 복원 | [저장](Docs/Save.md) |
| 전체 테스트·CLI 확인 | [검증](Docs/Testing.md) |
| 업무 설정·난이도·CSV | [업무 데이터](Docs/Data.md) |
| 에디터 메뉴와 프리팹 생성 | [도구](Docs/Tools.md) |
| 씬·UI 필드 연결 | [설정 가이드 목록](Docs/Setup/README.md) |

어셈블리 경계, 스크립트 클래스명, 씬·프리팹의 직렬화 필드는 유지합니다.
에셋 이동은 Unity Project 창 또는 `AssetDatabase.MoveAsset`을 사용해 `.meta`의 GUID를 보존하세요.
