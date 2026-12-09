using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Events;

namespace WorkGame
{
    // 씬 표시와 전환 연출을 연결합니다. 진행 조건은 WorkSceneFlow, 게임 규칙은 각 System이 맡습니다.
    public sealed class WorkFlowRoot : MonoBehaviour
    {
        [SerializeField] private WorkRoot workRoot;
        [Header("업무 중 표시할 그룹 — 부모 CanvasGroup 위주로 연결")]
        [SerializeField] private List<CanvasGroup> workGroups = new List<CanvasGroup>();
        [Header("퇴근 후 표시할 그룹 — 강화 진입 / 다음 달 버튼 등")]
        [Tooltip("대화 중 숨길 일반 Care UI만 연결합니다. 다이얼로그와 그 부모 그룹은 제외하세요.")]
        [SerializeField] private List<CanvasGroup> afterWorkGroups = new List<CanvasGroup>();
        [Header("육성 배경 — 대화 중에도 표시")]
        [SerializeField] private CanvasGroup careBackgroundGroup;
        [SerializeField] private CareWindowView careWindowView;
        [Header("Care 전용 캐릭터 — 일반 UI 그룹과 분리, 대화 중에도 표시")]
        [SerializeField] private GameObject careCharacterRoot;
        [Header("Care 장착 가구 — 대화 중에도 표시")]
        [SerializeField] private CareRoomFurnitureView roomFurniture;
        [Header("버튼 — OnClick 수동 연결 없이 필드에 연결")]
        [SerializeField] private Button upgradeButton;
        [SerializeField] private Button nextMonthButton;
        [Header("월말 정산 — 씬에 배치한 프리팹 연결")]
        [SerializeField] private WorkMonthReportView monthReport;
        [Header("정산서 종료 후 전환 — 씬의 DiagonalTransition 연결")]
        [SerializeField] private DiagonalTransitionView reportTransition;
        [SerializeField] private UnityEvent onRunFinished = new UnityEvent();
        private WorkSystem work;
        private WorkSceneFlow sceneFlow;
        private Coroutine reportTransitionRoutine;
        private DiagonalTransitionView activeReportTransition;
        private UnityAction reportCoveredHandler;

        private void OnEnable()
        {
            if (monthReport != null) monthReport.Confirmed += FinishReport;
            if (upgradeButton != null) upgradeButton.onClick.AddListener(OpenUpgrades);
            if (nextMonthButton != null) nextMonthButton.onClick.AddListener(StartNextMonth);
            if (workRoot != null)
            {
                workRoot.RunStarted += Bind;
                workRoot.GameFinished += FinishRun;
                workRoot.CareFlowChanged += RefreshCareScreen;
                if (workRoot.EndingView != null) workRoot.EndingView.SceneChanged += RefreshCareScreen;
                Bind(workRoot.System);
            }
            else ShowEmpty();
        }

        private void OnDisable()
        {
            if (roomFurniture != null) roomFurniture.SetVisible(false);
            CancelReportTransition();
            if (monthReport != null)
            {
                monthReport.Confirmed -= FinishReport;
                monthReport.Hide();
            }
            if (upgradeButton != null) upgradeButton.onClick.RemoveListener(OpenUpgrades);
            if (nextMonthButton != null) nextMonthButton.onClick.RemoveListener(StartNextMonth);
            if (workRoot != null)
            {
                workRoot.RunStarted -= Bind;
                workRoot.GameFinished -= FinishRun;
                workRoot.CareFlowChanged -= RefreshCareScreen;
                if (workRoot.EndingView != null) workRoot.EndingView.SceneChanged -= RefreshCareScreen;
            }
            if (work != null) work.Changed -= OnWorkChanged;
            work = null;
            sceneFlow = null;
        }

        private void Bind(WorkSystem system)
        {
            CancelReportTransition();
            if (work != null) work.Changed -= OnWorkChanged;
            work = system;
            sceneFlow = work == null ? null : new WorkSceneFlow(work, workRoot.CareFlow,
                monthReport != null, workRoot.Upgrades != null, workRoot.LoadedMonth, workRoot.LoadedPoint);
            if (work == null) { ShowEmpty(); return; }
            work.Changed += OnWorkChanged;
            OnWorkChanged();
        }

        private void OnWorkChanged()
        {
            if (sceneFlow?.TryUpdateWorkStage() != true) return;
            SynchronizeScene();
        }

        // 상태가 바뀐 시점에만 진행 명령을 실행합니다. 화면 갱신 자체는 게임을 진행하지 않습니다.
        private void SynchronizeScene()
        {
            workRoot.CloseUpgrades();
            RefreshWorkScreen();
            sceneFlow.EnterCareIfReady();
            RefreshCareScreen();
        }

        private void RefreshWorkScreen()
        {
            // 정산서가 업무 그룹 안에 있어도 확인할 때까지 부모를 표시합니다.
            ShowGroups(workGroups, sceneFlow.ShowWork);
            if (monthReport == null) return;
            if (sceneFlow.ShowReport) monthReport.Open(work.Run.LastResult);
            else monthReport.Hide();
        }

        private void RefreshCareScreen()
        {
            if (sceneFlow == null) return;
            var care = workRoot.CareFlow;
            bool intro = care?.IsIntro == true;
            bool endingRoom = workRoot.EndingView != null && workRoot.EndingView.IsOpen && workRoot.EndingView.RoomVisible;
            if (sceneFlow.IsEnding) ShowGroups(workGroups, false);
            WorkUi.Show(careBackgroundGroup, intro || endingRoom || sceneFlow.ShowCare);
            if (endingRoom || intro) careWindowView?.Show(CareLeaveKind.OnTime);
            else if (sceneFlow.ShowCare && care != null) careWindowView?.Show(care.LeaveKind);
            if (roomFurniture != null) roomFurniture.SetVisible(endingRoom || (sceneFlow.ShowCare && care != null));
            if (careCharacterRoot != null)
            {
                bool showCharacter = endingRoom ? workRoot.EndingView.CharacterVisible
                    : intro ? care.Dialogue.IsOpen && !care.Dialogue.Line.HideCharacter
                    : sceneFlow.ShowCare && care != null;
                if (careCharacterRoot.activeSelf != showCharacter) careCharacterRoot.SetActive(showCharacter);
            }
            ShowGroups(afterWorkGroups, sceneFlow.ShowAfterWorkMenu);
            if (upgradeButton != null) upgradeButton.interactable = sceneFlow.CanOpenUpgrades;
            if (nextMonthButton != null) nextMonthButton.interactable = sceneFlow.CanAdvanceMonth;
        }

        public void OpenUpgrades()
        {
            if (sceneFlow?.CanOpenUpgrades == true) workRoot.OpenUpgrades();
        }

        public void StartNextMonth()
        {
            if (sceneFlow?.CanAdvanceMonth != true) return;
            workRoot.CloseUpgrades();
            workRoot.StartNextMonth();
        }

        private void FinishReport()
        {
            if (sceneFlow == null || !sceneFlow.ShowReport || sceneFlow.TransitionPending) return;
            if (reportTransition != null && reportTransition.isActiveAndEnabled)
            {
                if (!sceneFlow.TryBeginReportTransition()) return;
                activeReportTransition = reportTransition;
                RefreshCareScreen();
                reportTransitionRoutine = StartCoroutine(PlayReportTransition(sceneFlow, sceneFlow.Month));
                return;
            }
            CompleteReport();
        }

        private IEnumerator PlayReportTransition(WorkSceneFlow source, int month)
        {
            reportCoveredHandler = () =>
            {
                if (sceneFlow == source && source.IsCurrentReport(month))
                    CompleteReport();
            };
            activeReportTransition.Covered.AddListener(reportCoveredHandler);
            activeReportTransition.Play();
            // Assign the coroutine handle before completion, even if a listener cancels playback.
            yield return null;
            while (activeReportTransition != null && activeReportTransition.isActiveAndEnabled
                && activeReportTransition.IsPlaying)
                yield return null;

            reportTransitionRoutine = null;
            RemoveReportCoveredListener();
            activeReportTransition = null;
            sceneFlow?.EndReportTransition();
            if (sceneFlow == source && source.IsCurrentReport(month))
            {
                // Also proceed if the transition was interrupted before reaching full cover.
                CompleteReport();
                RefreshCareScreen();
            }
            else
            {
                OnWorkChanged();
            }
        }

        private void CancelReportTransition()
        {
            if (reportTransitionRoutine != null) StopCoroutine(reportTransitionRoutine);
            reportTransitionRoutine = null;
            RemoveReportCoveredListener();
            if (activeReportTransition != null) activeReportTransition.HideImmediate();
            activeReportTransition = null;
            sceneFlow?.EndReportTransition();
        }

        private void RemoveReportCoveredListener()
        {
            if (activeReportTransition != null && reportCoveredHandler != null)
                activeReportTransition.Covered.RemoveListener(reportCoveredHandler);
            reportCoveredHandler = null;
        }

        private void CompleteReport()
        {
            if (sceneFlow?.CompleteReport() != true) return;
            SynchronizeScene();
            if (sceneFlow.WorkOnlyFinished) onRunFinished.Invoke();
        }

        private void FinishRun()
        {
            WorkUi.Show(careBackgroundGroup, false);
            if (roomFurniture != null) roomFurniture.SetVisible(false);
            CancelReportTransition();
            if (careCharacterRoot != null) careCharacterRoot.SetActive(false);
            workRoot.CloseUpgrades();
            ShowGroups(workGroups, false);
            ShowGroups(afterWorkGroups, false);
            if (nextMonthButton != null) nextMonthButton.interactable = false;
            RefreshCareScreen();
            onRunFinished.Invoke();
        }

        private void ShowEmpty()
        {
            WorkUi.Show(careBackgroundGroup, false);
            if (roomFurniture != null) roomFurniture.SetVisible(false);
            if (careCharacterRoot != null) careCharacterRoot.SetActive(false);
            if (monthReport != null) monthReport.Hide();
            ShowGroups(workGroups, false);
            ShowGroups(afterWorkGroups, false);
            if (upgradeButton != null) upgradeButton.interactable = false;
            if (nextMonthButton != null) nextMonthButton.interactable = false;
            if (workRoot != null) workRoot.CloseUpgrades();
        }

        private static void ShowGroups(List<CanvasGroup> groups, bool visible)
        {
            foreach (var group in groups) WorkUi.Show(group, visible);
        }
    }
}
