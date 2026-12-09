using System;
using NUnit.Framework;

namespace WorkGame.Tests
{
    public sealed class WorkSceneFlowTests
    {
        private WorkSystem work;
        private CareSystem care;
        private CareFlowSystem flow;
        private WorkSceneFlow scene;

        [SetUp]
        public void SetUp()
        {
            work = new WorkSystem(new WorkSettings(), Array.Empty<WorkPaper>());
            care = new CareSystem(work, new[]
            {
                new CareLesson(CareSystem.HomeId, "홈스쿨링", 1, 0, Array.Empty<CareGain>()),
                new CareLesson(CareSystem.RestId, "휴식", 1, 0, Array.Empty<CareGain>())
            }, Array.Empty<CareSynergy>(), Array.Empty<CareGift>(), Array.Empty<CareEnding>(),
                new CareEnding("fallback", "백수", 0, Array.Empty<CareGain>(), "", "", "", ""),
                Array.Empty<CareGain>());
            flow = new CareFlowSystem(work, care, new CareDialogueFile());
            scene = new WorkSceneFlow(work, flow, hasReport: true, hasUpgrades: true);
            work.StartRun();
        }

        [TearDown]
        public void TearDown()
        {
            flow?.Dispose();
            care?.Dispose();
            work?.Dispose();
        }

        // 화면 상태를 조회하는 것만으로 정산을 완료하거나 육성에 진입하지 않는다.
        [Test]
        public void ReadingScreenStateDoesNotAdvanceTheGame()
        {
            work.LeaveWork();

            for (int i = 0; i < 3; i++)
            {
                Assert.That(scene.ShowReport, Is.True);
                Assert.That(scene.ShowWork, Is.True);
                Assert.That(scene.ShowCare, Is.False);
                scene.EnterCareIfReady();
            }

            Assert.That(flow.Phase, Is.EqualTo(CareFlowPhase.Report));
            Assert.That(flow.CanEnterCare, Is.True);
            Assert.That(scene.CanAdvanceMonth, Is.False);
        }

        // 정산 완료와 육성 진입을 반복 호출해도 시작 저장 이벤트는 한 번만 발생한다.
        [Test]
        public void ReportAndCareEntryCompleteOnlyOnce()
        {
            work.LeaveWork();
            int starts = 0;
            flow.CareStarting += () => starts++;

            Assert.That(scene.CompleteReport(), Is.True);
            scene.EnterCareIfReady();
            Assert.That(scene.CompleteReport(), Is.False);
            scene.EnterCareIfReady();

            Assert.That(starts, Is.EqualTo(1));
            Assert.That(flow.Phase, Is.EqualTo(CareFlowPhase.Free));
            Assert.That(scene.ShowReport, Is.False);
            Assert.That(scene.ShowWork, Is.False);
            Assert.That(scene.ShowAfterWorkMenu, Is.True);
        }

        // 화면을 덮은 뒤 육성으로 바꿔도 전환이 끝날 때까지 버튼 입력을 막는다.
        [Test]
        public void CoveredScreenEntersCareButKeepsInputBlockedUntilTransitionEnds()
        {
            work.LeaveWork();
            Assert.That(scene.TryBeginReportTransition(), Is.True);
            Assert.That(scene.TryBeginReportTransition(), Is.False);
            Assert.That(scene.CompleteReport(), Is.True);
            scene.EnterCareIfReady();
            FillSchedule();

            Assert.That(scene.ShowCare, Is.True);
            Assert.That(scene.CanOpenUpgrades, Is.False);
            Assert.That(scene.CanAdvanceMonth, Is.False);

            scene.EndReportTransition();

            Assert.That(scene.CanOpenUpgrades, Is.True);
            Assert.That(scene.CanAdvanceMonth, Is.True);
        }

        // 덮기 전에 연출이 중단돼도 종료 처리에서 정산을 한 번 완료할 수 있다.
        [Test]
        public void InterruptedTransitionCanStillCompleteTheReport()
        {
            work.LeaveWork();
            scene.TryBeginReportTransition();

            scene.EndReportTransition();
            Assert.That(scene.CompleteReport(), Is.True);
            scene.EnterCareIfReady();

            Assert.That(scene.TransitionPending, Is.False);
            Assert.That(scene.CompleteReport(), Is.False);
            Assert.That(flow.Phase, Is.EqualTo(CareFlowPhase.Free));
        }

        // 업무 시간 갱신은 화면 단계를 바꾸지 않고 전환 중에는 미완료 정산을 유지한다.
        [Test]
        public void WorkStageChangesIgnoreClockTicksAndWaitForCover()
        {
            Assert.That(scene.TryUpdateWorkStage(), Is.True);
            work.AddTime(1);
            Assert.That(scene.TryUpdateWorkStage(), Is.False);
            work.LeaveWork();
            scene.TryBeginReportTransition();
            Assert.That(scene.TryUpdateWorkStage(), Is.False);

            scene.CompleteReport();

            Assert.That(scene.TryUpdateWorkStage(), Is.True);
            Assert.That(scene.TryUpdateWorkStage(), Is.False);
        }

        // 육성 시작 저장을 복원하면 정산서를 다시 열지 않고 진입 명령을 기다린다.
        [Test]
        public void RestoredCareCheckpointSkipsReportWithoutEnteringDuringConstruction()
        {
            work.LeaveWork();

            var restored = new WorkSceneFlow(work, flow, true, true, work.Run.Month, SavePoint.CareStart);

            Assert.That(restored.ShowReport, Is.False);
            Assert.That(flow.Phase, Is.EqualTo(CareFlowPhase.Report));
            restored.EnterCareIfReady();
            Assert.That(flow.Phase, Is.EqualTo(CareFlowPhase.Free));
        }

        // 업무 시작 저장이나 다른 달의 저장 표식으로 현재 달 정산을 건너뛰지 않는다.
        [TestCase(1, SavePoint.WorkStart)]
        [TestCase(2, SavePoint.CareStart)]
        public void OtherCheckpointMarkersDoNotSkipCurrentReport(int loadedMonth, SavePoint point)
        {
            work.LeaveWork();

            var restored = new WorkSceneFlow(work, flow, true, true, loadedMonth, point);

            Assert.That(restored.ShowReport, Is.True);
            Assert.That(restored.ShowCare, Is.False);
        }

        // 육성 화면을 재연결해도 이미 확인한 정산서를 다시 열거나 육성 효과를 반복하지 않는다.
        [Test]
        public void RebindingDuringCareKeepsReportCompleted()
        {
            EnterCare();
            int starts = 0;
            flow.CareStarting += () => starts++;

            var rebound = new WorkSceneFlow(work, flow, true, true);
            rebound.EnterCareIfReady();

            Assert.That(rebound.ShowReport, Is.False);
            Assert.That(rebound.ShowCare, Is.True);
            Assert.That(starts, Is.Zero);
        }

        // 정산 화면이 없으면 명시적 동기화 시 바로 육성에 진입한다.
        [Test]
        public void MissingReportViewAllowsDirectCareEntry()
        {
            var withoutReport = new WorkSceneFlow(work, flow, false, false);
            work.LeaveWork();

            withoutReport.EnterCareIfReady();

            Assert.That(withoutReport.ShowReport, Is.False);
            Assert.That(withoutReport.ShowCare, Is.True);
            Assert.That(withoutReport.CanOpenUpgrades, Is.False);
            Assert.That(flow.Phase, Is.EqualTo(CareFlowPhase.Free));
        }

        // 다음 달로 넘어가면 이전 달 완료·콜백 표식을 새 정산에 적용하지 않는다.
        [Test]
        public void NextMonthRequiresItsOwnReportAndRejectsPreviousMonthCallback()
        {
            EnterCare();
            FillSchedule();
            Assert.That(flow.GoNext(), Is.True);
            flow.ConfirmResult();
            Assert.That(work.Run.Month, Is.EqualTo(2));
            Assert.That(scene.ShowWork, Is.True);
            Assert.That(scene.CompleteReport(), Is.False);

            work.LeaveWork();

            Assert.That(scene.ShowReport, Is.True);
            Assert.That(scene.IsCurrentReport(1), Is.False);
            Assert.That(scene.IsCurrentReport(2), Is.True);
        }

        // 12월 업무 종료 후에도 육성 결과를 마쳐야 엔딩 단계로 전환한다.
        [Test]
        public void DecemberFinishesCareBeforeShowingEnding()
        {
            for (int month = 1; month <= 12; month++)
            {
                EnterCare();
                Assert.That(scene.IsEnding, Is.False);
                FillSchedule();
                Assert.That(scene.CanAdvanceMonth, Is.True);
                Assert.That(flow.GoNext(), Is.True);
                Assert.That(scene.CanAdvanceMonth, Is.False);
                flow.ConfirmResult();
            }

            Assert.That(work.Run.Phase, Is.EqualTo(WorkPhase.Finished));
            Assert.That(flow.IsEnding, Is.True);
            Assert.That(scene.ShowReport, Is.False);
            Assert.That(scene.ShowWork, Is.False);
            Assert.That(scene.ShowCare, Is.False);
            Assert.That(scene.ShowAfterWorkMenu, Is.False);
            Assert.That(scene.WorkOnlyFinished, Is.False);
        }

        // 육성이 없는 회차는 12월 정산을 한 번 완료하고 다음 달 입력을 막는다.
        [Test]
        public void WorkOnlyRunFinishesAfterTheLastReport()
        {
            using var workOnly = new WorkSystem(new WorkSettings(), Array.Empty<WorkPaper>());
            var workOnlyScene = new WorkSceneFlow(workOnly, null, true, false);
            workOnly.StartRun();
            for (int month = 1; month <= 12; month++)
            {
                workOnly.LeaveWork();
                Assert.That(workOnlyScene.CompleteReport(), Is.True);
                if (month < 12) workOnly.StartNextMonth();
            }

            Assert.That(workOnlyScene.WorkOnlyFinished, Is.True);
            Assert.That(workOnlyScene.CompleteReport(), Is.False);
            Assert.That(workOnlyScene.CanAdvanceMonth, Is.False);
        }

        private void EnterCare()
        {
            Assert.That(work.LeaveWork(), Is.True);
            Assert.That(scene.ShowReport, Is.True);
            Assert.That(scene.CompleteReport(), Is.True);
            scene.EnterCareIfReady();
        }

        private void FillSchedule()
        {
            for (int slot = 0; slot < CareSystem.SlotCount; slot++)
                Assert.That(care.SetLesson(slot, CareSystem.RestId), Is.True);
        }
    }
}
