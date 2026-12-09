using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;

namespace WorkGame.Tests
{
    public sealed class WorkDeskPoolTests
    {
        private GameObject root;
        private RectTransform area;
        private WorkDeskView desk;
        private WorkPaperItemView first;
        private WorkPaperItemView second;
        private WorkSystem system;

        [SetUp]
        public void SetUp()
        {
            root = new GameObject("DeskTest", typeof(RectTransform));
            desk = root.AddComponent<WorkDeskView>();
            area = (RectTransform)new GameObject("Area", typeof(RectTransform)).transform;
            area.SetParent(root.transform);
            area.sizeDelta = new Vector2(1200, 800);
            first = MakePaper("First");
            second = MakePaper("Second");
            SetField(desk, "looseRoot", area);
            SetField(desk, "paperViews", new List<WorkPaperItemView> { first, second });
            SetField(desk, "maxPapers", 2);
            var papers = new List<WorkPaper>();
            for (int i = 1; i <= 4; i++)
                papers.Add(new WorkPaper(i, 1, "01", "Test", "제품", "점수", "", PickRule.Highest, PaperDisplay.Number,
                    new[] { new WorkChoice("A", 1), new WorkChoice("B", 2), new WorkChoice("C", 3) }));
            system = new WorkSystem(new WorkSettings(), papers);
            system.StartRun();
            desk.SetWorking(true);
        }

        [TearDown]
        public void TearDown()
        {
            system.Dispose();
            Object.DestroyImmediate(root);
        }

        // 정렬 책상은 종이 풀을 90개까지 늘리고 재사용한다.
        [Test]
        public void SortedDeskExpandsPoolToShowNinetyPapersAndReusesIt()
        {
            SetField(desk, "sortedRoot", area);
            SetField(desk, "maxPapers", 90);
            desk.SetModes(false, true);
            var papers = new List<WorkPaper>();
            for (int i = 1; i <= 90; i++)
                papers.Add(new WorkPaper(i, 1, (i % 3).ToString(), "Test", "Target", "Metric", "",
                    PickRule.Highest, PaperDisplay.Number,
                    new[] { new WorkChoice("A", 1), new WorkChoice("B", 2), new WorkChoice("C", 3) }));

            desk.ShowPapers(papers, 1);
            Assert.That(desk.PoolCount, Is.EqualTo(90));
            Assert.That(desk.MaxVisible, Is.EqualTo(90));
            var views = area.GetComponentsInChildren<WorkPaperItemView>();
            Assert.That(views.Length, Is.EqualTo(90));
            Assert.That(new HashSet<int>(System.Array.ConvertAll(views, x => x.PaperId)).Count, Is.EqualTo(90));
            desk.ClearPapers();
            desk.ShowPapers(papers, 2);
            Assert.That(desk.PoolCount, Is.EqualTo(90));
            Assert.That(area.childCount, Is.EqualTo(90));
        }

        // 표시 한도를 넘는 대기 서류는 빈자리에 보충한다.
        [Test]
        public void SortedDeskRefillsBeyondVisibleLimit()
        {
            SetField(desk, "sortedRoot", area);
            desk.SetModes(false, true);
            desk.ShowPapers(system.MonthPapers, 1);
            Assert.That(first.PaperId, Is.EqualTo(1));
            SubmitFirst();
            desk.ShowPapers(system.MonthPapers, 1);
            Assert.That(first.PaperId, Is.EqualTo(3));
            Assert.That(second.PaperId, Is.EqualTo(2));
        }

        // 완료한 자리는 같은 종이 객체를 재사용하고 다른 종이를 움직이지 않는다.
        [Test]
        public void CompletedSlotReusesSameObjectWithoutMovingOtherPapers()
        {
            desk.ShowPapers(system.MonthPapers, 1);
            Assert.That(desk.MaxVisible, Is.EqualTo(2));
            Assert.That(first.PaperId, Is.EqualTo(1));
            Vector2 secondPosition = second.Rect.anchoredPosition;
            SubmitFirst();
            desk.ShowPapers(system.MonthPapers, 1);
            Assert.That(first.PaperId, Is.EqualTo(3));
            Assert.That(second.PaperId, Is.EqualTo(2));
            Assert.That(second.Rect.anchoredPosition, Is.EqualTo(secondPosition));
            Assert.That(area.childCount, Is.EqualTo(2));
        }

        // 퇴장 애니메이션이 끝난 뒤에만 종이 자리를 재사용한다.
        [Test]
        public void WaitingForAnimationDelaysReuseUntilFinishRemove()
        {
            SetField(first, "waitForRemoveAnimation", true);
            desk.ShowPapers(system.MonthPapers, 1);
            SubmitFirst();
            desk.ShowPapers(system.MonthPapers, 1);
            Assert.That(first.IsLeaving, Is.True);
            Assert.That(first.PaperId, Is.EqualTo(1));
            first.FinishRemove();
            desk.ShowPapers(system.MonthPapers, 1);
            Assert.That(first.PaperId, Is.EqualTo(3));
            Assert.That(first.IsLeaving, Is.False);
        }

        // 책상을 비울 때 종이 객체를 파괴하지 않고 풀로 반환한다.
        [Test]
        public void ClearingReturnsViewsWithoutDestroyingThem()
        {
            desk.ShowPapers(system.MonthPapers, 1);
            desk.ClearPapers();
            Assert.That(first != null && second != null, Is.True);
            Assert.That(first.gameObject.activeSelf, Is.False);
            Assert.That(first.IsBound, Is.False);
            desk.ShowPapers(system.MonthPapers, 1);
            Assert.That(first.PaperId, Is.EqualTo(1));
            Assert.That(area.childCount, Is.EqualTo(2));
        }

        // 작은 영역에서도 종이를 중앙에 표시하고 미처리 업무를 보존한다.
        [Test]
        public void SmallAreaKeepsVisiblePapersCenteredAndPendingWorkIntact()
        {
            area.sizeDelta = new Vector2(90, 90);
            desk.ShowPapers(system.MonthPapers, 1);
            Assert.That(desk.MaxVisible, Is.EqualTo(2));
            Assert.That(first.IsBound, Is.True);
            Assert.That(second.IsBound, Is.True);
            Assert.That(first.Rect.anchoredPosition, Is.EqualTo(Vector2.zero));
            Assert.That(second.Rect.anchoredPosition, Is.EqualTo(Vector2.zero));
            Assert.That(system.PendingCount, Is.EqualTo(4));
        }

        private WorkPaperItemView MakePaper(string name)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(area);
            ((RectTransform)go.transform).sizeDelta = new Vector2(120, 160);
            return go.AddComponent<WorkPaperItemView>();
        }

        private void SubmitFirst()
        {
            system.SelectPaper(1);
            system.StartHold(1, 2);
            system.AddTime(0.5);
        }

        private static void SetField(object target, string name, object value)
            => target.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic).SetValue(target, value);
    }
}
