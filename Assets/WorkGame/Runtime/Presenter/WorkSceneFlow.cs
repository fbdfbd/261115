using System;

namespace WorkGame
{
    // 정산 확인과 화면 전환의 진행 조건만 관리합니다. 씬 객체와 연출은 WorkFlowRoot가 맡습니다.
    public sealed class WorkSceneFlow
    {
        private readonly WorkSystem work;
        private readonly CareFlowSystem care;
        private readonly bool hasReport;
        private readonly bool hasUpgrades;
        private int completedReportMonth = -1;
        private int shownMonth = -1;
        private WorkPhase shownPhase;

        public int Month => work.Run.Month;
        public bool TransitionPending { get; private set; }
        public bool IsAfterWork => work.Run.Phase == WorkPhase.AfterWork || work.Run.Phase == WorkPhase.Finished;
        public bool IsEnding => care?.IsEnding == true;
        public bool ReportComplete => !hasReport || completedReportMonth == Month;
        public bool ShowReport => IsAfterWork && !IsEnding && !ReportComplete;
        public bool ShowWork => !IsEnding && (work.Run.Phase == WorkPhase.Working || ShowReport);
        public bool ShowCare => IsAfterWork && ReportComplete && !IsEnding;
        public bool ShowAfterWorkMenu => ShowCare && care?.Dialogue.IsOpen != true;
        private bool CanInteract => ShowCare && !TransitionPending && (care == null || care.Phase == CareFlowPhase.Free);
        public bool CanOpenUpgrades => CanInteract && hasUpgrades;
        public bool CanAdvanceMonth => CanInteract && (care != null ? care.CanGoNext : work.Run.Phase == WorkPhase.AfterWork);
        public bool WorkOnlyFinished => care == null && work.Run.Phase == WorkPhase.Finished;

        public WorkSceneFlow(WorkSystem work, CareFlowSystem care, bool hasReport, bool hasUpgrades,
            int loadedMonth = 0, SavePoint? loadedPoint = null)
        {
            this.work = work ?? throw new ArgumentNullException(nameof(work));
            this.care = care;
            this.hasReport = hasReport;
            this.hasUpgrades = hasUpgrades;

            bool restoredAfterReport = Month == loadedMonth && loadedPoint.HasValue && loadedPoint != SavePoint.WorkStart;
            bool alreadyInCare = IsAfterWork && care != null && care.Phase != CareFlowPhase.Report;
            if (restoredAfterReport || alreadyInCare) completedReportMonth = Month;
        }

        // 업무 시간의 매 프레임 알림은 무시하고 월·진행 단계가 바뀔 때만 화면을 동기화합니다.
        public bool TryUpdateWorkStage()
        {
            if (TransitionPending && !ReportComplete) return false;
            if (shownMonth == Month && shownPhase == work.Run.Phase) return false;
            shownMonth = Month;
            shownPhase = work.Run.Phase;
            return true;
        }

        public void EnterCareIfReady()
        {
            if (ShowCare && care?.CanEnterCare == true) care.EnterCare();
        }

        public bool TryBeginReportTransition()
        {
            if (!ShowReport || TransitionPending) return false;
            TransitionPending = true;
            return true;
        }

        public void EndReportTransition() => TransitionPending = false;

        // 덮기 완료와 연출 종료가 모두 호출해도 같은 달의 정산은 한 번만 완료합니다.
        public bool CompleteReport()
        {
            if (!IsAfterWork || IsEnding || completedReportMonth == Month) return false;
            completedReportMonth = Month;
            return true;
        }

        public bool IsCurrentReport(int month) => Month == month && IsAfterWork;
    }
}
