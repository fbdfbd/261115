using NUnit.Framework;

namespace WorkGame.Tests
{
    public sealed class WorkPresenterTests
    {
        private static WorkSystem NewSystem()
        {
            var choices = new[] { new WorkChoice("A", 10), new WorkChoice("B", 20), new WorkChoice("C", 30) };
            return new WorkSystem(new WorkSettings(), new[] {
                new WorkPaper(1, 1, "01", "Test", "제품", "점수", "", PickRule.Highest, PaperDisplay.Number, choices),
                new WorkPaper(2, 1, "01", "Test", "제품", "점수", "", PickRule.Highest, PaperDisplay.Number, choices)
            });
        }

        // 씬 없이도 Presenter로 서류를 선택하고 닫을 수 있다.
        [Test]
        public void PresenterCanSelectAndClosePaperWithoutAScene()
        {
            using var system = NewSystem();
            using var presenter = new WorkPresenter(system);
            presenter.Connect();
            system.StartRun();
            presenter.OpenPaper(2);
            Assert.That(presenter.OpenedPaper.Id, Is.EqualTo(2));
            presenter.StartChoice(2);
            system.AddTime(0.25);
            presenter.ClosePaper();
            system.AddTime(1);
            Assert.That(presenter.OpenedPaper, Is.Null);
            Assert.That(system.Run.Papers[1].State, Is.EqualTo(PaperState.Pending));
            Assert.That(system.HoldProgress, Is.Zero);
        }

        // 서류 제출 시 상세 화면을 닫고 월 진행도를 갱신한다.
        [Test]
        public void SubmittedPaperClosesAndUpdatesMonthProgress()
        {
            using var system = NewSystem();
            using var presenter = new WorkPresenter(system);
            presenter.Connect();
            system.StartRun();
            presenter.OpenPaper(2);
            presenter.StartChoice(2);
            system.AddTime(0.5);
            Assert.That(presenter.OpenedPaper, Is.Null);
            Assert.That(system.MonthDone, Is.EqualTo(1));
        }

        // 연결 해제 시 입력을 막고 다시 연결하면 복구한다.
        [Test]
        public void DisconnectStopsInputAndReconnectRestoresIt()
        {
            using var system = NewSystem();
            using var presenter = new WorkPresenter(system);
            presenter.Connect();
            system.StartRun();
            presenter.OpenPaper(2);
            presenter.StartChoice(2);
            system.AddTime(0.25);
            presenter.Disconnect();
            presenter.StartChoice(2);
            system.AddTime(1);
            Assert.That(system.Run.Papers[1].State, Is.EqualTo(PaperState.Pending));
            presenter.Connect();
            presenter.Connect();
            presenter.StartChoice(2);
            system.AddTime(0.5);
            Assert.That(system.MonthDone, Is.EqualTo(1));
        }

        // Presenter 종료는 Root가 소유한 업무 시스템을 종료하지 않는다.
        [Test]
        public void PresenterDisposalDoesNotDisposeTheSystemOwnedByRoot()
        {
            using var system = NewSystem();
            var presenter = new WorkPresenter(system);
            presenter.Connect();
            system.StartRun();
            presenter.OpenPaper(1);
            presenter.Dispose();
            presenter.OpenPaper(2);
            Assert.That(presenter.OpenedPaper, Is.Null);
            system.AddTime(120);
            Assert.That(system.CanLeave, Is.True);
        }
    }
}
