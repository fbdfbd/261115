using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using System;
using System.Linq;
using NUnit.Framework;

namespace WorkGame.Tests
{
    public sealed class WorkSystemTests
    {
        private static WorkPaper Paper(int id = 1, int month = 1, PickRule rule = PickRule.Highest)
        {
            return new WorkPaper(id, month, "01", "Test", "제품", "점수", "", rule, PaperDisplay.Number,
                new[] { new WorkChoice("A", 12), new WorkChoice("B", 4), new WorkChoice("C", 8) });
        }

        private static WorkSystem Create(params WorkPaper[] papers)
        {
            var system = new WorkSystem(new WorkSettings(), papers);
            system.StartRun();
            return system;
        }

        // 제출 결과는 실제 포인트 배수 적용 여부와 획득량을 알린다.
        [TestCase(0, 2, 0, false, 200)]
        [TestCase(100, 2, 0, true, 400)]
        [TestCase(100, 3, 0, true, 600)]
        [TestCase(100, 2, 1, false, 0)]
        public void SubmitReportsActualPointBoost(int chance, int multiplier, int choice, bool boosted, int gained)
        {
            using var system = Create(Paper());
            var upgrades = new WorkUpgradeSystem(system, new[]
            {
                new WorkUpgradeNode("luck", 0, Array.Empty<string>(), new[]
                {
                    new WorkUpgradeEffect { Kind = WorkUpgradeEffectKind.PointFlat, Value = 100 },
                    new WorkUpgradeEffect { Kind = WorkUpgradeEffectKind.PointChancePercent, Value = chance },
                    new WorkUpgradeEffect { Kind = WorkUpgradeEffectKind.PointMultiplier, Value = multiplier }
                })
            });
            Assert.That(upgrades.Buy("luck"), Is.True);
            WorkSubmitResult result = null;
            system.PaperSubmitted += value => result = value;
            system.StartHold(1, choice);
            system.AddTime(0.5);
            Assert.That(result, Is.Not.Null);
            Assert.That(result.IsPointBoosted, Is.EqualTo(boosted));
            Assert.That(result.SkillPointsGained, Is.EqualTo(gained));
        }

        // 즉시 처리 스킬로 제출한 경우에만 즉시 처리로 표시한다.
        [TestCase("instant", true)]
        [TestCase("hold", false)]
        [TestCase("fax", false)]
        public void OnlyInstantSkillMarksSubmissionAsInstant(string source, bool expected)
        {
            using var system = Create(Paper());
            var upgrades = new WorkUpgradeSystem(system, new[]
            {
                new WorkUpgradeNode("instant", 0, Array.Empty<string>(), new[]
                {
                    new WorkUpgradeEffect { Kind = WorkUpgradeEffectKind.InstantChancePercent, Value = 100 },
                    new WorkUpgradeEffect { Kind = WorkUpgradeEffectKind.PointChancePercent, Value = 100 },
                    new WorkUpgradeEffect { Kind = WorkUpgradeEffectKind.PointMultiplier, Value = 2 }
                })
            });
            Assert.That(upgrades.Buy("instant"), Is.True);
            WorkSubmitResult result = null;
            int submissions = 0;
            system.PaperSubmitted += value => { result = value; submissions++; };
            if (source == "instant") Assert.That(system.TryInstantPaper(1), Is.True);
            else if (source == "fax")
            {
                Assert.That(system.Fax.TrySend(1, true), Is.True);
                system.AddTime(system.Fax.SecondsPerPaper);
            }
            else
            {
                system.StartHold(1, 0);
                system.AddTime(0.5);
            }
            Assert.That(result, Is.Not.Null);
            Assert.That(result.IsInstant, Is.EqualTo(expected));
            Assert.That(result.IsPointBoosted, Is.True);
            Assert.That(submissions, Is.EqualTo(1));
            Assert.That(system.MonthDone, Is.EqualTo(1));
            Assert.That(system.TryInstantPaper(1), Is.False);
        }

        // 팩스는 순서대로 처리하고 대기 서류의 진행률은 0에서 시작한다.
        [TestCase(0)]
        [TestCase(25)]
        [TestCase(75)]
        public void FaxProcessesInOrderAndWaitingPapersStartAtZero(int speedPercent)
        {
            using var system = Create(Paper(), Paper(2), Paper(3));
            var upgrades = new WorkUpgradeSystem(system, new[]
            {
                new WorkUpgradeNode("fax_queue", 0, Array.Empty<string>(), new[]
                {
                    new WorkUpgradeEffect { Kind = WorkUpgradeEffectKind.FaxSlots, Value = 2 },
                    new WorkUpgradeEffect { Kind = WorkUpgradeEffectKind.FaxSpeedPercent, Value = speedPercent }
                })
            });
            Assert.That(upgrades.Buy("fax_queue"), Is.True);
            var submitted = new List<int>();
            system.PaperSubmitted += result => submitted.Add(result.PaperId);
            for (int id = 1; id <= 3; id++)
                Assert.That(system.Fax.TrySend(id, true), Is.True);

            double duration = system.Fax.SecondsPerPaper / (1 + speedPercent / 100d);
            for (int id = 1; id <= 3; id++)
            {
                Assert.That(system.Fax.Jobs[0].PaperId, Is.EqualTo(id));
                Assert.That(system.Fax.Jobs.All(job => job.Progress == 0), Is.True);
                system.AddTime(duration / 2);
                Assert.That(system.Fax.Jobs[0].Progress, Is.EqualTo(0.5).Within(0.000001));
                Assert.That(system.Fax.Jobs.Skip(1).All(job => job.Progress == 0), Is.True);
                // 완료 프레임에 시간이 남아도 다음 장은 0%에서 시작합니다.
                system.AddTime(duration);
                Assert.That(submitted.Count, Is.EqualTo(id));
                Assert.That(system.Fax.Jobs.Count, Is.EqualTo(3 - id));
            }
            Assert.That(submitted, Is.EqualTo(new[] { 1, 2, 3 }));
        }

        // 선택지 텍스트는 숫자·단위·별점·등급 표시 규칙을 따른다.
        [TestCase(PaperDisplay.Stars, 0, "★☆☆☆☆")]
        [TestCase(PaperDisplay.Stars, 2, "★★★★★")]
        [TestCase(PaperDisplay.Grade, 0, "D")]
        [TestCase(PaperDisplay.Grade, 1, "B")]
        [TestCase(PaperDisplay.Grade, 2, "S")]
        [TestCase(PaperDisplay.Number, 1, "3만원")]
        public void ChoiceTextMatchesDisplay(PaperDisplay display, int index, string text)
        {
            var paper = new WorkPaper(1, 1, "01", "Test", "제품", "점수", "만원", PickRule.Highest, display,
                new[] { new WorkChoice("A", 1), new WorkChoice("B", 3), new WorkChoice("C", 5) });
            Assert.That(paper.GetChoiceText(index), Is.EqualTo(text));
        }

        // 막대 스케일은 최댓값 선택지에 맞춰 늘리지 않고 설정값을 유지한다.
        [Test]
        public void BarScaleStaysFixedInsteadOfStretchingToTheLargestChoice()
        {
            var paper = new WorkPaper(1, 1, "01", "Test", "제품", "점수", "%", PickRule.Highest,
                PaperDisplay.HorizontalBar, new[] { new WorkChoice("A", 10), new WorkChoice("B", 50), new WorkChoice("C", 90) }, "짧은 이름", 100);
            using var system = Create(paper);
            Assert.That(system.CurrentPaper.DisplayMax, Is.EqualTo(100));
            Assert.That(system.CurrentPaper.GetBarFill(0), Is.EqualTo(0.1f).Within(0.0001));
            Assert.That(system.CurrentPaper.GetBarFill(2), Is.EqualTo(0.9f).Within(0.0001));
            Assert.That(system.CurrentPaper.CategoryShortName, Is.EqualTo("짧은 이름"));
        }

        private static void NextMonth(WorkSystem system)
        {
            system.AddTime(120);
            Assert.That(system.LeaveWork(), Is.True);
            Assert.That(system.StartNextMonth(), Is.True);
        }

        // 책상에서 임의의 미처리 서류를 선택할 수 있다.
        [Test]
        public void DeskCanSelectAnyPendingPaper()
        {
            using var system = Create(Paper(), Paper(2));
            Assert.That(system.SelectPaper(2), Is.True);
            Assert.That(system.CurrentPaper.Id, Is.EqualTo(2));
            system.StartHold(2, 0);
            system.AddTime(0.5);
            Assert.That(system.Run.Papers[1].State, Is.EqualTo(PaperState.Right));
            Assert.That(system.Run.Papers[0].State, Is.EqualTo(PaperState.Pending));
            Assert.That(system.MonthDone, Is.EqualTo(1));
            Assert.That(system.MonthTotal, Is.EqualTo(2));
            Assert.That(system.SelectPaper(2), Is.False);
        }

        // 서류를 닫으면 해당 서류의 누르기를 취소한다.
        [Test]
        public void ClosingPaperCancelsItsHold()
        {
            using var system = Create(Paper(), Paper(2));
            system.SelectPaper(2);
            system.StartHold(2, 0);
            system.AddTime(0.25);
            system.ClearPaper();
            system.AddTime(1);
            Assert.That(system.Run.Papers[1].State, Is.EqualTo(PaperState.Pending));
            Assert.That(system.HoldProgress, Is.Zero);
        }

        // 일시정지는 시간과 업무 입력을 멈추고 누르기를 취소한다.
        [Test]
        public void PauseFreezesTimeCancelsHoldAndBlocksWorkInput()
        {
            using var system = Create(Paper());
            system.SelectPaper(1);
            system.StartHold(1, 0);
            system.AddTime(0.25);
            system.SetPaused(true);
            system.AddTime(1000);
            Assert.That(system.Run.Seconds, Is.EqualTo(0.25));
            Assert.That(system.HoldProgress, Is.Zero);
            Assert.That(system.SelectPaper(1), Is.False);
            Assert.That(system.StartHold(1, 0), Is.False);
            Assert.That(system.LeaveWork(), Is.False);
            system.SetPaused(false);
            system.StartHold(1, 0);
            system.AddTime(0.5);
            Assert.That(system.Run.Papers[0].State, Is.EqualTo(PaperState.Right));
        }

        // 월 진행도는 이월 업무를 포함하고 다음 달에 초기화한다.
        [Test]
        public void MonthProgressIncludesBacklogAndResetsAtNextMonth()
        {
            using var system = Create(Paper(), Paper(2, 2));
            Assert.That(system.MonthTotal, Is.EqualTo(1));
            NextMonth(system);
            Assert.That(system.MonthTotal, Is.EqualTo(2));
            Assert.That(system.MonthDone, Is.Zero);
            system.SelectPaper(2);
            system.StartHold(2, 1);
            system.AddTime(0.5);
            Assert.That(system.MonthDone, Is.EqualTo(1));
            Assert.That(system.MonthTotal, Is.EqualTo(2));
            NextMonth(system);
            Assert.That(system.MonthTotal, Is.EqualTo(1));
            Assert.That(system.MonthDone, Is.Zero);
        }

        // 등급은 S 90%·A 80% 경계를 반올림 없이 판정한다.
        [TestCase(90, 100, WorkGrade.S)]
        [TestCase(89, 100, WorkGrade.A)]
        [TestCase(80, 100, WorkGrade.A)]
        [TestCase(79, 100, WorkGrade.B)]
        [TestCase(18, 20, WorkGrade.S)]
        [TestCase(16, 20, WorkGrade.A)]
        [TestCase(5, 6, WorkGrade.A)]
        [TestCase(0, 0, WorkGrade.B)]
        public void GradeUsesExactPercent(int right, int total, WorkGrade expected)
        {
            Assert.That(WorkRules.GetGrade(right, total), Is.EqualTo(expected));
        }

        // 최댓값·최솟값 규칙에 따라 정답 선택지가 달라진다.
        [TestCase(PickRule.Highest, 0)]
        [TestCase(PickRule.Lowest, 1)]
        public void CorrectChoiceDependsOnRule(PickRule rule, int rightIndex)
        {
            var paper = Paper(rule: rule);
            for (int i = 0; i < 3; i++) Assert.That(WorkRules.IsRight(paper, i), Is.EqualTo(i == rightIndex));
        }

        // 제한 시간 전에는 퇴근을 막고 이후에도 업무는 계속할 수 있다.
        [Test]
        public void CannotLeaveBeforeWorkLimitButWorkDoesNotStopAfter()
        {
            using var system = Create(Paper());
            system.AddTime(system.MonthSeconds - 0.1);
            Assert.That(system.LeaveWork(), Is.False);
            system.AddTime(0.1);
            Assert.That(system.CanLeave, Is.True);
            Assert.That(system.Run.Phase, Is.EqualTo(WorkPhase.Working));
            system.AddTime(600);
            system.StartHold(1, 0);
            system.AddTime(0.5);
            Assert.That(system.Run.Papers[0].State, Is.EqualTo(PaperState.Right));
            system.LeaveWork();
            Assert.That(system.Run.LastResult.OvertimeSeconds, Is.EqualTo(600.5).Within(0.0001));
            Assert.That(system.LeaveWork(), Is.False);
        }

        // 누르기를 취소할 수 있고 완료 시 한 번만 제출한다.
        [Test]
        public void HoldCanBeCancelledAndOnlySubmitsOnce()
        {
            using var system = Create(Paper());
            system.StartHold(1, 0);
            system.AddTime(0.25);
            system.StopHold();
            system.AddTime(1);
            Assert.That(system.Run.Papers[0].State, Is.EqualTo(PaperState.Pending));
            system.StartHold(1, 0);
            system.AddTime(0.49);
            Assert.That(system.Run.Papers[0].State, Is.EqualTo(PaperState.Pending));
            system.AddTime(0.01);
            Assert.That(system.Run.Papers[0].State, Is.EqualTo(PaperState.Right));
            Assert.That(system.StartHold(1, 1), Is.False);
            system.AddTime(120);
            system.LeaveWork();
            Assert.That(system.Run.LastResult.Right, Is.EqualTo(1));
        }

        // 선택지를 바꾸면 누르기 시간을 초기화한다.
        [Test]
        public void SwitchingChoiceResetsHoldTime()
        {
            using var system = Create(Paper());
            system.StartHold(1, 0);
            system.AddTime(0.4);
            system.StartHold(1, 1);
            system.AddTime(0.1);
            Assert.That(system.Run.Papers[0].State, Is.EqualTo(PaperState.Pending));
            system.AddTime(0.4);
            Assert.That(system.Run.Papers[0].State, Is.EqualTo(PaperState.Wrong));
        }

        // 같은 선택지를 다시 눌러도 진행 중인 누르기는 초기화하지 않는다.
        [Test]
        public void RepeatedPointerDownDoesNotResetSameHold()
        {
            using var system = Create(Paper());
            system.StartHold(1, 0);
            system.AddTime(0.25);
            system.StartHold(1, 0);
            system.AddTime(0.25);
            Assert.That(system.Run.Papers[0].State, Is.EqualTo(PaperState.Right));
        }

        // 업무 속도 강화는 처리 진행률만 바꾸고 월 시간은 바꾸지 않는다.
        [Test]
        public void UpgradeSpeedOnlyChangesWorkProgress()
        {
            using var system = Create(Paper(), Paper(2));
            system.SetWorkSpeed(2);
            system.StartHold(1, 0);
            system.AddTime(0.25);
            Assert.That(system.Run.Papers[0].State, Is.EqualTo(PaperState.Right));
            Assert.That(system.Run.Seconds, Is.EqualTo(0.25));
            Assert.That(system.CanLeave, Is.False);
            Assert.Throws<ArgumentOutOfRangeException>(() => system.SetWorkSpeed(0));
            Assert.Throws<ArgumentOutOfRangeException>(() => system.SetWorkSpeed(double.NaN));
        }

        // 속도 변경은 이미 진행한 처리량에 소급 적용하지 않는다.
        [Test]
        public void ChangingSpeedDoesNotRetroactivelyChangeProgress()
        {
            using var system = Create(Paper());
            system.StartHold(1, 0);
            system.AddTime(0.1);
            system.SetWorkSpeed(2);
            Assert.That(system.HoldProgress, Is.EqualTo(0.2).Within(0.0001));
            system.AddTime(0.2);
            Assert.That(system.Run.Papers[0].State, Is.EqualTo(PaperState.Right));
        }

        // 오답은 근태를 한 번 차감하고 같은 서류의 재시도를 막는다.
        [Test]
        public void WrongAnswerReducesAttendanceOnceAndCannotBeRetried()
        {
            var settings = new WorkSettings { WrongPenalty = 7, StartAttendance = 5 };
            using var system = new WorkSystem(settings, new[] { Paper() });
            system.StartRun();
            system.StartHold(1, 1);
            system.AddTime(1000);
            Assert.That(system.Run.Attendance, Is.Zero);
            Assert.That(system.Run.Papers[0].State, Is.EqualTo(PaperState.Wrong));
            Assert.That(system.StartHold(1, 0), Is.False);
            system.LeaveWork();
            Assert.That(system.Run.LastResult.Wrong, Is.EqualTo(1));
        }

        // 미처리 서류는 중복 없이 다음 달로 이월한다.
        [Test]
        public void PendingWorkCarriesOverWithoutDuplicating()
        {
            using var system = Create(Paper(), Paper(2, 2));
            Assert.That(system.Run.Papers.Count, Is.EqualTo(1));
            NextMonth(system);
            Assert.That(system.Run.Papers.Count, Is.EqualTo(2));
            Assert.That(system.Run.LastResult.Pending, Is.EqualTo(1));
            system.StartHold(1, 0);
            system.AddTime(0.5);
            Assert.That(system.Run.Papers[0].State, Is.EqualTo(PaperState.Right));
        }

        // 분기 평가는 이전 달 업무를 포함하고 미처리는 오답으로 집계한다.
        [Test]
        public void ReviewCountsPendingAsWrongAndIncludesEarlierMonths()
        {
            using var system = Create(Paper(), Paper(2, 2), Paper(3, 3));
            NextMonth(system);
            system.StartHold(1, 0);
            system.AddTime(0.5);
            NextMonth(system);
            system.StartHold(2, 0);
            system.AddTime(0.5);
            system.AddTime(120);
            system.LeaveWork();
            var review = system.Run.LastResult.Review;
            Assert.That(review.Total, Is.EqualTo(3));
            Assert.That(review.Right, Is.EqualTo(2));
            Assert.That(review.Grade, Is.EqualTo(WorkGrade.B));
            Assert.That(system.Run.Bonus, Is.EqualTo(1500));
        }

        // 모든 업무 완료 시 조기퇴근을 허용하되 자동 퇴근하지 않는다.
        [Test]
        public void FinishingAllWorkAllowsEarlyLeaveButDoesNotAutoLeave()
        {
            using var system = Create(Paper(), Paper(2));
            Assert.That(system.CanLeave, Is.False);
            system.StartHold(1, 0);
            system.AddTime(0.5);
            Assert.That(system.CanLeave, Is.False);
            system.StartHold(2, 0);
            system.AddTime(0.5);
            Assert.That(system.CanLeave, Is.True);
            Assert.That(system.Run.Phase, Is.EqualTo(WorkPhase.Working));
            Assert.That(system.CurrentPaper, Is.Null);
            Assert.That(system.LeaveWork(), Is.True);
            Assert.That(system.Run.Seconds, Is.EqualTo(1));
            Assert.That(system.Run.LastResult.OvertimeSeconds, Is.Zero);
            Assert.That(system.CanLeave, Is.False);
        }

        // 서류를 한 장씩 제시하며 오답 제출 후에도 다음 서류로 진행한다.
        [Test]
        public void PapersArePresentedOneAtATimeAndWrongSubmissionAdvances()
        {
            using var system = Create(Paper(), Paper(2));
            Assert.That(system.CurrentPaper.Id, Is.EqualTo(1));
            Assert.That(system.PendingCount, Is.EqualTo(2));
            Assert.That(system.StartHold(2, 0), Is.False);
            system.StartHold(1, 1);
            system.AddTime(0.5);
            Assert.That(system.CurrentPaper.Id, Is.EqualTo(2));
            Assert.That(system.PendingCount, Is.EqualTo(1));
            Assert.That(system.HeldPaperId, Is.EqualTo(-1));
            system.AddTime(10);
            Assert.That(system.CurrentPaper.State, Is.EqualTo(PaperState.Pending));
        }

        // 이월 서류를 신규 서류보다 먼저 제시하고 모두 마쳐야 조기퇴근한다.
        [Test]
        public void BacklogComesBeforeNewPapersAndMustBeDoneForEarlyLeave()
        {
            using var system = Create(Paper(), Paper(2, 2));
            NextMonth(system);
            Assert.That(system.CurrentPaper.Id, Is.EqualTo(1));
            Assert.That(system.StartHold(2, 0), Is.False);
            Assert.That(system.CanLeave, Is.False);
            system.StartHold(1, 0);
            system.AddTime(0.5);
            Assert.That(system.CurrentPaper.Id, Is.EqualTo(2));
            Assert.That(system.CanLeave, Is.False);
            system.StartHold(2, 1);
            system.AddTime(0.5);
            Assert.That(system.CanLeave, Is.True);
        }

        // 업무가 없는 달은 즉시 퇴근할 수 있다.
        [Test]
        public void MonthWithoutWorkCanLeaveImmediately()
        {
            using var system = Create(Paper(1, 2));
            Assert.That(system.CanLeave, Is.True);
            Assert.That(system.CurrentPaper, Is.Null);
            Assert.That(system.LeaveWork(), Is.True);
            Assert.That(system.Run.LastResult.OvertimeSeconds, Is.Zero);
            system.StartNextMonth();
            Assert.That(system.CanLeave, Is.False);
            Assert.That(system.CurrentPaper.Id, Is.EqualTo(1));
        }

        // 이전 분기 이월 처리로 과거 평가나 다음 분기 집계를 바꾸지 않는다.
        [Test]
        public void OldBacklogDoesNotChangePastReviewOrNextQuarter()
        {
            using var system = Create(Paper(), Paper(2, 4));
            NextMonth(system);
            NextMonth(system);
            NextMonth(system);
            var firstReview = system.Run.LastResult.Review;
            system.StartHold(1, 0);
            system.AddTime(0.5);
            system.StartHold(2, 0);
            system.AddTime(0.5);
            NextMonth(system);
            NextMonth(system);
            system.AddTime(120);
            system.LeaveWork();
            Assert.That(firstReview.Right, Is.Zero);
            Assert.That(system.Run.LastResult.Review.Total, Is.EqualTo(1));
            Assert.That(system.Run.LastResult.Review.Right, Is.EqualTo(1));
            Assert.That(system.Run.LastResult.Review.Grade, Is.EqualTo(WorkGrade.S));
        }

        // 12월에 회차를 끝내고 업무 없는 분기에는 보너스를 지급하지 않는다.
        [Test]
        public void RunEndsAtMonthTwelveAndEmptyQuartersGiveNoBonus()
        {
            using var system = Create();
            for (int month = 1; month <= 12; month++)
            {
                Assert.That(system.Run.Month, Is.EqualTo(month));
                system.AddTime(120);
                Assert.That(system.LeaveWork(), Is.True);
                Assert.That(system.StartNextMonth(), Is.EqualTo(month < 12));
            }
            Assert.That(system.Run.Phase, Is.EqualTo(WorkPhase.Finished));
            Assert.That(system.Run.Months.Count, Is.EqualTo(12));
            Assert.That(system.Run.Months.Count(x => x.Review != null), Is.EqualTo(4));
            Assert.That(system.Run.Bonus, Is.Zero);
            system.AddTime(999);
            Assert.That(system.Run.Seconds, Is.EqualTo(120));
            Assert.That(system.StartRun(), Is.False);
        }

        // 실행 설정을 복사하므로 원본 편집이 진행 중 회차에 영향을 주지 않는다.
        [Test]
        public void SettingsAreCopiedSoEditingSourceDoesNotChangeRun()
        {
            var settings = new WorkSettings();
            using var system = new WorkSystem(settings, new[] { Paper() });
            settings.HoldSeconds = 99;
            system.StartRun();
            system.StartHold(1, 0);
            system.AddTime(0.5);
            Assert.That(system.Run.Papers[0].State, Is.EqualTo(PaperState.Right));
        }

        // 서로 다른 회차는 서류 상태를 공유하지 않는다.
        [Test]
        public void TwoRunsCannotChangeEachOthersPapers()
        {
            var paper = Paper();
            using var first = Create(paper);
            using var second = Create(paper);
            first.StartHold(1, 0);
            first.AddTime(0.5);
            Assert.That(second.Run.Papers[0].State, Is.EqualTo(PaperState.Pending));
            Assert.That(paper.State, Is.EqualTo(PaperState.Pending));
        }

        // 없는 서류나 미래 업무를 잘못된 입력으로 제출할 수 없다.
        [Test]
        public void InvalidInputCannotSubmitFutureOrMissingWork()
        {
            using var system = Create(Paper(), Paper(2, 2));
            Assert.That(system.StartHold(2, 0), Is.False);
            Assert.That(system.StartHold(99, 0), Is.False);
            Assert.That(system.StartHold(1, -1), Is.False);
            Assert.That(system.StartHold(1, 3), Is.False);
            Assert.Throws<ArgumentOutOfRangeException>(() => system.AddTime(double.NaN));
            Assert.Throws<ArgumentOutOfRangeException>(() => system.AddTime(-1));
            Assert.That(system.StartNextMonth(), Is.False);
        }

        // 종료한 시스템은 이벤트를 보내거나 입력을 처리하지 않는다.
        [Test]
        public void DisposedSystemStopsSendingEventsAndAcceptingInput()
        {
            var system = Create(Paper());
            int updates = 0;
            system.Changed += () => updates++;
            system.AddTime(1);
            Assert.That(updates, Is.EqualTo(1));
            system.Dispose();
            system.AddTime(1);
            Assert.That(updates, Is.EqualTo(1));
            Assert.That(system.StartHold(1, 0), Is.False);
            Assert.That(system.LeaveWork(), Is.False);
        }

        // 유효하지 않은 설정과 중복 서류 ID를 거부한다.
        [Test]
        public void InvalidSettingsAndDuplicatePapersAreRejected()
        {
            Assert.Throws<ArgumentException>(() => new WorkSettings { HoldSeconds = 0 }.Check());
            Assert.Throws<ArgumentException>(() => new WorkSettings { MonthSeconds = double.NaN }.Check());
            Assert.Throws<ArgumentOutOfRangeException>(() => new WorkSettings { APercent = 90 }.Check());
            Assert.Throws<ArgumentOutOfRangeException>(() => new WorkSettings { APercent = 91 }.Check());
            Assert.Throws<ArgumentException>(() => new WorkSystem(new WorkSettings(), new[] { Paper(), Paper() }));
        }
    }
}

namespace WorkGame.Tests
{
    public sealed class WorkSkillExpansionTests
    {
        private static WorkPaper Paper(int id, int month, string category = "A", string metric = "metric") =>
            new WorkPaper(id, month, category, category, "target", metric, "", PickRule.Highest,
                PaperDisplay.Number, new[] { new WorkChoice("A", 2), new WorkChoice("B", 1) });

        private static WorkUpgradeNode Node(string id, WorkUpgradeEffectKind kind, int value, string parent = null) =>
            new WorkUpgradeNode(id, 0, parent == null ? Array.Empty<string>() : new[] { parent },
                new[] { new WorkUpgradeEffect { Kind = kind, Value = value } });

        private static WorkUpgradeNode[] Nodes() => new[]
        {
            Node("p1", WorkUpgradeEffectKind.WorkloadPercent, 10),
            Node("p2", WorkUpgradeEffectKind.WorkloadPercent, 20, "p1"),
            Node("p3", WorkUpgradeEffectKind.WorkloadPercent, 30, "p2"),
            Node("h1", WorkUpgradeEffectKind.CareGrowthPercent, 5),
            Node("h2", WorkUpgradeEffectKind.CareGrowthPercent, 10, "h1"),
            Node("quiet", WorkUpgradeEffectKind.DoNotDisturbUnlock, 1)
        };

        // 상위 단계 비율은 이전 단계를 대체하고 재계산해도 중복 적용하지 않는다.
        [Test]
        public void HigherStagesReplaceEarlierPercentagesAndRebuildIsIdempotent()
        {
            using var work = new WorkSystem(new WorkSettings(), Array.Empty<WorkPaper>());
            var upgrades = new WorkUpgradeSystem(work, Nodes());
            Assert.That(upgrades.Buy("p2"), Is.False);
            foreach (var id in new[] { "p1", "p2", "p3", "h1", "h2" }) Assert.That(upgrades.Buy(id), Is.True);
            upgrades.RebuildStats();
            upgrades.RebuildStats();
            Assert.That(work.Upgrades.WorkloadBonus, Is.EqualTo(0.3).Within(0.00001));
            Assert.That(work.Upgrades.CareGrowthBonus, Is.EqualTo(0.1).Within(0.00001));
        }

        // 계승한 업무량 강화는 첫 달부터 적용하고 소수 수량은 버린다.
        [TestCase("p1", 27)]
        [TestCase("p2", 30)]
        [TestCase("p3", 32)]
        public void InheritedStageAppliesToFirstMonthWithFloorRounding(string stage, int count)
        {
            using var work = new WorkSystem(new WorkSettings(), Enumerable.Range(1, 25).Select(i => Paper(i, 1)),
                7, Enumerable.Range(100, 7).Select(i => Paper(i, 1)));
            var ids = stage == "p1" ? new[] { "p1" } : stage == "p2" ? new[] { "p1", "p2" } : new[] { "p1", "p2", "p3" };
            work.InheritUpgrades(ids);
            _ = new WorkUpgradeSystem(work, Nodes());
            work.StartRun();
            Assert.That(work.MonthTotal, Is.EqualTo(count));
        }

        // 구매한 업무량 강화는 다음 배정부터 적용하며 이월·저장을 보존한다.
        [Test]
        public void PurchaseChangesNextAllocationOnlyAndCarryoverAndSaveStayStable()
        {
            var papers = Enumerable.Range(1, 2).SelectMany(m => Enumerable.Range(1, 10).Select(i => Paper(m * 100 + i, m))).ToArray();
            var reserves = Enumerable.Range(1, 2).SelectMany(m => Enumerable.Range(1, 3).Select(i => Paper(m * 1000 + i, m))).ToArray();
            using var work = new WorkSystem(new WorkSettings(), papers, 7, reserves);
            var upgrades = new WorkUpgradeSystem(work, Nodes());
            upgrades.Buy("p1");
            work.StartRun();
            Assert.That(work.MonthTotal, Is.EqualTo(11));
            upgrades.Buy("p2");
            Assert.That(work.MonthTotal, Is.EqualTo(11));
            work.StartHold(101, 0);
            work.AddTime(0.5);
            work.AddTime(90);
            Assert.That(work.LeaveWork(), Is.True);
            Assert.That(work.StartNextMonth(), Is.True);
            Assert.That(work.MonthTotal, Is.EqualTo(22)); // 10 carried + 10 base + 2 new extras.
            var saved = JsonUtility.FromJson<WorkSaveData>(JsonUtility.ToJson(work.CaptureSave()));
            using var restored = new WorkSystem(new WorkSettings(), papers, 7, reserves);
            restored.RestoreSave(saved);
            var restoredUpgrades = new WorkUpgradeSystem(restored, Nodes());
            restoredUpgrades.Buy("p3");
            Assert.That(restored.MonthPapers.Select(x => x.Id), Is.EqualTo(work.MonthPapers.Select(x => x.Id)));
            Assert.That(restored.MonthTotal, Is.EqualTo(22));
            saved.MonthlyExtraCounts[1] = 3;
            using var invalid = new WorkSystem(new WorkSettings(), papers, 7, reserves);
            Assert.Throws<ArgumentException>(() => invalid.RestoreSave(saved));
        }

        // 새 필드가 없는 이전 저장도 복원하고 알림은 켜진 상태로 유지한다.
        [Test]
        public void OldSaveWithoutNewFieldsRestoresExistingPapersAndNotificationsStayOn()
        {
            var papers = Enumerable.Range(1, 10).Select(i => Paper(i, 1)).ToArray();
            using var old = new WorkSystem(new WorkSettings(), papers, 7);
            old.StartRun();
            var saved = old.CaptureSave();
            saved.ReservePlanKey = null;
            saved.MonthlyExtraCounts = null;
            saved.DoNotDisturbEnabled = false;
            using var restored = new WorkSystem(new WorkSettings(), papers, 7, Enumerable.Range(100, 3).Select(i => Paper(i, 1)));
            restored.RestoreSave(saved);
            _ = new WorkUpgradeSystem(restored, Nodes());
            Assert.That(restored.MonthTotal, Is.EqualTo(10));
            Assert.That(restored.NotificationsMuted, Is.False);
        }

        // 추가 업무는 선택 카테고리를 우선하고 고갈된 경우에만 대체한다.
        [TestCase(10, "B")]
        [TestCase(14, "A")]
        public void ReserveUsesSelectedCategoriesFirstAndFallsBackOnlyWhenExhausted(int available, string expected)
        {
            var a = ScriptableObject.CreateInstance<WorkCategorySO>();
            var b = ScriptableObject.CreateInstance<WorkCategorySO>();
            var plan = ScriptableObject.CreateInstance<WorkPlanSO>();
            try
            {
                a.Id = "A";
                a.Title = "A";
                a.Target = "target";
                b.Id = "B";
                b.Title = "B";
                b.Target = "target";
                a.Metrics = Enumerable.Range(0, available)
                    .Select(i => new WorkMetric { Name = "m" + i, Difficulty = WorkDifficulty.Easy })
                    .ToList();
                b.Metrics = Enumerable.Range(0, 4)
                    .Select(i => new WorkMetric { Name = "b" + i, Difficulty = WorkDifficulty.Easy })
                    .ToList();
                plan.Batches = new List<WorkBatch> { new WorkBatch { Month = 1, Category = a, Count = 10 }, new WorkBatch { Month = 1, Category = b, Count = 0 } };
                var originals = Enumerable.Range(0, 10).Select(i => Paper(i + 1, 1, "A", "m" + i)).ToArray();
                var reserve = WorkPaperFactory.CreateReserve(plan, 3, 42, originals);
                var same = WorkPaperFactory.CreateReserve(plan, 3, 42, originals);
                Assert.That(reserve.Count, Is.EqualTo(3));
                Assert.That(reserve.All(x => x.CategoryId == expected), Is.True);
                Assert.That(reserve.Select(x => x.Metric).Distinct().Count(), Is.EqualTo(3));
                Assert.That(reserve.Select(x => x.Metric), Is.EqualTo(same.Select(x => x.Metric)));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(plan);
                UnityEngine.Object.DestroyImmediate(a);
                UnityEngine.Object.DestroyImmediate(b);
            }
        }

        // 성장 강화는 수업·가구·시너지에 적용되며 상한과 주차 합계를 지킨다.
        [TestCase(0, 52)]
        [TestCase(95, 5)]
        public void HealthyFoodAddsToFurnitureForLessonsAndSynergyAndRespectsCapAndWeeklyTotals(int initial, int gain)
        {
            using var work = new WorkSystem(new WorkSettings(), Array.Empty<WorkPaper>());
            var upgrades = new WorkUpgradeSystem(work, Nodes());
            work.StartRun();
            work.LeaveWork();
            var fallback = new CareEnding("fallback", "Fallback", 0, Array.Empty<CareGain>(), "", "", "", "");
            using var care = new CareSystem(work, new[]
            {
                new CareLesson("home", "Home", 1, 0, Array.Empty<CareGain>()),
                new CareLesson("rest", "Rest", 1, 0, Array.Empty<CareGain>()),
                new CareLesson("math", "Math", 1, 0, new[] { new CareGain(CareStat.Logic, 5) })
            }, new[] { new CareSynergy("pair", "Pair", new[] { "math", "math" }, new[] { new CareGain(CareStat.Logic, 20) }) },
                new[] { new CareGift("desk", "Desk", CareGiftKind.Desk, 0, 0, new[] { new CareGiftBonus { Stat = CareStat.Knowledge, Percent = 20 } }) },
                Array.Empty<CareEnding>(), fallback, new[] { new CareGain(CareStat.Logic, initial) }, statMax: 100);
            care.BuyGift("desk");
            for (int i = 0; i < 4; i++) care.SetLesson(i, "math");
            upgrades.Buy("h1");
            upgrades.Buy("h2");
            Assert.That(care.Run.GetStat(CareStat.Logic), Is.EqualTo(initial));
            Assert.That(care.Preview().GetGain(CareStat.Logic), Is.EqualTo(gain));
            Assert.That(care.FinishMonth(), Is.True);
            Assert.That(care.Run.GetStat(CareStat.Logic), Is.EqualTo(initial + gain));
            Assert.That(care.Run.LastResult.Weeks.Sum(w => w.Gains.Where(g => g.Stat == CareStat.Logic).Sum(g => g.Amount)), Is.EqualTo(gain));
        }

        // 방해 금지는 해금 시 기본 활성화되고 설정을 저장·복원한다.
        [Test]
        public void DoNotDisturbRequiresUnlockDefaultsOnAndToggleSurvivesSave()
        {
            using var work = new WorkSystem(new WorkSettings(), new[] { Paper(1, 1) });
            var upgrades = new WorkUpgradeSystem(work, Nodes());
            work.StartRun();
            Assert.That(work.NotificationsMuted, Is.False);
            work.SetDoNotDisturbEnabled(false);
            upgrades.Buy("quiet");
            Assert.That(work.NotificationsMuted, Is.True);
            work.SetDoNotDisturbEnabled(false);
            using var restored = new WorkSystem(new WorkSettings(), new[] { Paper(1, 1) });
            restored.RestoreSave(JsonUtility.FromJson<WorkSaveData>(JsonUtility.ToJson(work.CaptureSave())));
            _ = new WorkUpgradeSystem(restored, Nodes());
            Assert.That(restored.NotificationsMuted, Is.False);
            restored.SetDoNotDisturbEnabled(true);
            Assert.That(restored.NotificationsMuted, Is.True);
            restored.StartHold(1, 0);
            restored.AddTime(0.5);
            Assert.That(restored.Run.SkillPoints, Is.EqualTo(100));
        }

        // 알림 차단은 표시·대기 말풍선을 비우고 해제해도 이전 알림을 재생하지 않는다.
        [Test]
        public void MutingClearsVisibleAndQueuedBubblesAndUnmutingDoesNotReplayThem()
        {
            var preview = UnityEditor.SceneManagement.EditorSceneManager.NewPreviewScene();
            var root = new GameObject("Feedback");
            UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(root, preview);
            var view = root.AddComponent<WorkFeedbackView>();
            const BindingFlags flags = BindingFlags.NonPublic | BindingFlags.Instance;
            try
            {
                var bubbleObject = new GameObject("Bubble", typeof(RectTransform), typeof(CanvasGroup), typeof(WorkFeedbackBubbleView));
                bubbleObject.transform.SetParent(root.transform, false);
                var bubble = bubbleObject.GetComponent<WorkFeedbackBubbleView>();
                typeof(WorkFeedbackView).GetField("bubbles", flags).SetValue(view, new List<WorkFeedbackBubbleView> { bubble });
                typeof(WorkFeedbackView).GetMethod("OnEnable", flags).Invoke(view, null);
                var message = new WorkFeedbackMessage(FeedbackResult.Success, "Test");
                view.Show(message);
                view.Show(message);
                var waiting = (ICollection)typeof(WorkFeedbackView).GetField("waiting", flags).GetValue(view);
                Assert.That(bubble.IsShowing, Is.True);
                Assert.That(waiting.Count, Is.EqualTo(1));
                view.SetSuppressed(true);
                Assert.That(bubble.IsShowing, Is.False);
                Assert.That(waiting.Count, Is.Zero);
                view.Show(message);
                Assert.That(waiting.Count, Is.Zero);
                view.SetSuppressed(false);
                Assert.That(bubble.IsShowing, Is.False);
                view.Show(message);
                Assert.That(bubble.IsShowing, Is.True);
                view.Clear();
            }
            finally
            {
                typeof(WorkFeedbackView).GetMethod("OnDisable", flags).Invoke(view, null);
                UnityEngine.Object.DestroyImmediate(root);
                UnityEditor.SceneManagement.EditorSceneManager.ClosePreviewScene(preview);
            }
        }
    }
}
