using System;
using System.Linq;
using UnityEngine.UI;

namespace WorkGame
{
    // 한 회차의 Presenter 생성과 연결 수명을 관리합니다. 게임 시스템은 소유하지 않습니다.
    internal sealed class WorkPresentationSession : IDisposable
    {
        internal sealed class Views
        {
            public WorkMenuView Menu;
            public WorkHudView Hud;
            public WorkDeskView Desk;
            public WorkPaperView Paper;
            public WorkFeedbackView Feedback;
            public WorkFaxView Fax;
            public WorkUpgradeTreeView Upgrades;
            public CareHudView CareHud;
            public CareStatusView CareStatus;
            public CareFurnitureView Furniture;
            public Button FurnitureButton;
            public CareDialogueView Dialogue;
            public CareScheduleView Schedule;
            public Button ScheduleButton;
            public CareMonthReportView MonthReport;
            public CareEndingView Ending;
            public CareEndingChoiceView EndingChoice;
        }

        private readonly WorkUpgradePresenter upgrades;
        private readonly CareStatusPresenter status;
        private readonly CareFurniturePresenter furniture;
        private readonly CareDialoguePresenter dialogue;
        private readonly CareSchedulePresenter schedule;
        private readonly CareEndingPresenter ending;
        private readonly CareMonthReportPresenter monthReport;
        private readonly CareEndingChoicePresenter endingChoice;
        private bool disposed;

        public WorkPresenter Work { get; }
        public CarePresenter Care { get; }
        public event Action FurnitureRequested;
        public event Action<string> EndingReadCompleted;

        public WorkPresentationSession(WorkRunSession run, Views views, WorkConfigSO workConfig,
            CareConfigSO careConfig, WorkFeedback feedback, Func<string, bool> wasEndingRead)
        {
            if (run.Care != null)
            {
                Care = new CarePresenter(run.Care, run.CareFlow);
                status = new CareStatusPresenter(run.Care, run.CareFlow, views.CareHud, views.CareStatus, careConfig);
                status.FurnitureRequested += OnFurnitureRequested;
                furniture = new CareFurniturePresenter(run.Work, Care, run.CareFlow,
                    views.Furniture, views.FurnitureButton, careConfig);
                dialogue = new CareDialoguePresenter(run.Work, run.CareFlow, views.Dialogue);
                schedule = new CareSchedulePresenter(run.Work, Care, run.CareFlow,
                    views.Schedule, views.ScheduleButton, careConfig);
                ending = new CareEndingPresenter(run.Care, run.Work, views.Ending, careConfig,
                    run.CareFlow, views.Dialogue, wasEndingRead);
                ending.ReadCompleted += OnEndingRead;
                endingChoice = new CareEndingChoicePresenter(run.Care, run.CareFlow,
                    views.EndingChoice, careConfig, wasEndingRead);
                monthReport = new CareMonthReportPresenter(run.Care, run.CareFlow, views.MonthReport, careConfig);
            }

            var categories = workConfig.Plan.Batches.Select(batch => batch.Category).Distinct();
            Work = new WorkPresenter(run.Work, views.Menu, views.Hud, views.Desk, views.Paper,
                categories, feedback, views.Feedback, views.Fax);
            if (run.Upgrades != null && views.Upgrades != null)
                upgrades = new WorkUpgradePresenter(run.Work, run.Upgrades, views.Upgrades);
        }

        public void Connect()
        {
            if (disposed) return;
            status?.Connect();
            furniture?.Connect();
            dialogue?.Connect();
            schedule?.Connect();
            ending?.Connect();
            monthReport?.Connect();
            endingChoice?.Connect();
            Work.Connect();
            upgrades?.Connect();
        }

        public void Disconnect()
        {
            status?.Disconnect();
            furniture?.Disconnect();
            dialogue?.Disconnect();
            schedule?.Disconnect();
            ending?.Disconnect();
            monthReport?.Disconnect();
            endingChoice?.Disconnect();
            upgrades?.Disconnect();
            Work.Disconnect();
        }

        public void OpenSchedule() => schedule?.Open();
        public void OpenFurniture() => furniture?.Open();
        public void RefreshEndingChoices() => endingChoice?.Refresh();
        private void OnFurnitureRequested() => FurnitureRequested?.Invoke();
        private void OnEndingRead(string id) => EndingReadCompleted?.Invoke(id);

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            endingChoice?.Dispose();
            monthReport?.Dispose();
            if (ending != null) ending.ReadCompleted -= OnEndingRead;
            ending?.Dispose();
            schedule?.Dispose();
            dialogue?.Dispose();
            furniture?.Dispose();
            if (status != null) status.FurnitureRequested -= OnFurnitureRequested;
            status?.Dispose();
            upgrades?.Dispose();
            Work.Dispose();
            Care?.Dispose();
            FurnitureRequested = null;
            EndingReadCompleted = null;
        }
    }
}
