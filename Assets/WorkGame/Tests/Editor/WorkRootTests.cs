using System.Collections.Generic;
using System.Reflection;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace WorkGame.Tests
{
    public sealed class WorkRootTests
    {
        private sealed class MemoryStore : IGameSaveStore
        {
            public readonly Dictionary<string, string> Data = new Dictionary<string, string>();
            public string Read(string key) => Data.TryGetValue(key, out var value) ? value : "";
            public void Write(string key, string json) => Data[key] = json;
            public void Delete(string key) => Data.Remove(key);
        }

        private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
        private GameObject owner;
        private Scene preview;
        private WorkRoot root;
        private WorkMenuView menu;
        private CareConfigSO careConfig;
        private MemoryStore store;
        private WorkSaveSystem saves;

        [SetUp]
        public void SetUp()
        {
            preview = EditorSceneManager.NewPreviewScene();
            owner = new GameObject("WorkRoot test");
            SceneManager.MoveGameObjectToScene(owner, preview);
            root = owner.AddComponent<WorkRoot>();
            menu = owner.AddComponent<WorkMenuView>();
            careConfig = AssetDatabase.LoadAssetAtPath<CareConfigSO>("Assets/WorkGame/Data/Care/CareConfig.asset");
            store = new MemoryStore();
            saves = new WorkSaveSystem(store);

            Set("config", AssetDatabase.LoadAssetAtPath<WorkConfigSO>("Assets/WorkGame/Data/WorkConfig.asset"));
            Set("upgradeTree", AssetDatabase.LoadAssetAtPath<WorkUpgradeTreeSO>(
                "Assets/WorkGame/Data/Upgrades/WorkUpgradeTree.asset"));
            Set("careConfig", careConfig);
            Set("menuView", menu);
            Set("useFixedSeed", true);
            Set("seed", 123);
            Set("saves", saves);
        }

        [TearDown]
        public void TearDown()
        {
            Invoke(root, "OnDisable");
            Invoke(root, "OnDestroy");
            Object.DestroyImmediate(owner);
            EditorSceneManager.ClosePreviewScene(preview);
        }

        // 육성 연결 여부와 관계없이 새 회차를 시작하고 업무 시작점을 자동 저장한다.
        [TestCase(false)]
        [TestCase(true)]
        public void NewRunStartsWithOptionalCareAndCreatesCheckpoint(bool withCare)
        {
            if (!withCare) Set("careConfig", null);

            root.StartRun();

            Assert.That(root.System.Run.Phase, Is.EqualTo(WorkPhase.Working));
            Assert.That(root.Presenter.System, Is.SameAs(root.System));
            Assert.That(root.Care != null, Is.EqualTo(withCare));
            Assert.That(root.CareFlow != null, Is.EqualTo(withCare));
            Assert.That(root.CarePresenter != null, Is.EqualTo(withCare));
            Assert.That(saves.HasCheckpoint, Is.True);
            var saved = JsonUtility.FromJson<GameSaveData>(store.Read("WorkGame.Save.Auto"));
            Assert.That(saved.Point, Is.EqualTo(SavePoint.WorkStart));
            Assert.That(saved.Seed, Is.EqualTo(123));
        }

        // 재시작은 이전 시스템을 종료하고 새 회차 이벤트를 한 번만 전달한다.
        [Test]
        public void RestartDisposesOldSystemsAndForwardsCareEventsOnce()
        {
            root.StartRun();
            var previousWork = root.System;
            var previousCare = root.Care;
            int starts = 0;
            int changes = 0;
            root.RunStarted += _ => starts++;
            root.CareFlowChanged += () => changes++;

            root.StartRun();
            changes = 0;
            root.Care.AddFriendship(1);

            Assert.That(starts, Is.EqualTo(1));
            Assert.That(changes, Is.EqualTo(1));
            Assert.That(root.System, Is.Not.SameAs(previousWork));
            Assert.That(root.Care, Is.Not.SameAs(previousCare));
            Assert.That(previousWork.IsWorking, Is.False);
            Assert.That(previousWork.StartHold(previousWork.CurrentPaper.Id, 0), Is.False);
        }

        // 저장 복원 실패는 현재 회차와 자동 저장 체크포인트를 교체하지 않는다.
        [Test]
        public void InvalidRestoreKeepsCurrentRunAndCheckpoint()
        {
            root.StartRun();
            var previousWork = root.System;
            string checkpoint = store.Read("WorkGame.Save.Auto");
            Assert.That(saves.TryLoad(SaveSlot.Auto, out var saved, out var error), Is.True, error);
            saved.Work.PlanKey = "different-plan";
            store.Write("WorkGame.Save.Manual1", JsonUtility.ToJson(saved));
            LogAssert.Expect(LogType.Error, new Regex("저장/시작:"));

            bool loaded = root.LoadManual(1);

            Assert.That(loaded, Is.False);
            Assert.That(root.SaveError, Is.Not.Empty);
            Assert.That(root.System, Is.SameAs(previousWork));
            Assert.That(root.System.IsWorking, Is.True);
            Assert.That(store.Read("WorkGame.Save.Auto"), Is.EqualTo(checkpoint));
        }

        // 육성 설정이 저장 당시와 달라도 복원 실패 후 기존 육성 회차를 보존한다.
        [Test]
        public void CareConfigurationMismatchKeepsCurrentCare()
        {
            root.StartRun();
            var previousCare = root.Care;
            Set("careConfig", null);
            LogAssert.Expect(LogType.Error, new Regex("저장/시작: 저장 당시와 육성 설정이 다릅니다."));

            bool loaded = root.LoadAuto();

            Assert.That(loaded, Is.False);
            Assert.That(root.Care, Is.SameAs(previousCare));
            Assert.That(root.System.IsWorking, Is.True);
        }

        // 연결 해제 중 메뉴 입력을 막고 재연결해도 입력 구독을 중복하지 않는다.
        [Test]
        public void DisableBlocksMenuInputAndReconnectSubscribesOnce()
        {
            root.StartRun();
            Invoke(root, "OnDisable");
            Invoke(menu, "ClickPause");
            Assert.That(root.System.IsPaused, Is.False);

            Invoke(root, "OnEnable");
            Invoke(root, "OnEnable");
            int changes = 0;
            root.System.Changed += () => changes++;
            Invoke(menu, "ClickPause");

            Assert.That(root.System.IsPaused, Is.True);
            Assert.That(changes, Is.EqualTo(1));
        }

        // 업무 시작점 복원은 제출·시간을 되돌리고 새 시스템과 화면을 연결한다.
        [Test]
        public void WorkRestoreReplacesRunAndResetsProgress()
        {
            root.StartRun();
            var previous = root.System;
            int paperId = root.System.CurrentPaper.Id;
            root.OpenPaper(paperId);
            root.System.StartHold(paperId, WorkRules.GetRightIndex(root.System.CurrentPaper));
            root.System.AddTime(0.5);
            Assert.That(root.System.MonthDone, Is.EqualTo(1));

            Assert.That(root.LoadAuto(), Is.True);

            Assert.That(root.System, Is.Not.SameAs(previous));
            Assert.That(root.Presenter.System, Is.SameAs(root.System));
            Assert.That(root.LoadedPoint, Is.EqualTo(SavePoint.WorkStart));
            Assert.That(root.LoadedMonth, Is.EqualTo(1));
            Assert.That(root.System.Run.Seconds, Is.Zero);
            Assert.That(root.System.MonthDone, Is.Zero);
            Assert.That(previous.IsWorking, Is.False);
        }

        // 육성 시작점 복원은 업무를 재시작하지 않고 귀가 단계로 다시 진입한다.
        [Test]
        public void CareRestoreReturnsToCareEntryWithoutRestartingWork()
        {
            root.StartRun();
            root.System.AddTime(root.System.MonthSeconds);
            root.LeaveWork();
            root.EnterCare();
            var previous = root.Care;

            Assert.That(root.LoadAuto(), Is.True);

            Assert.That(root.LoadedPoint, Is.EqualTo(SavePoint.CareStart));
            Assert.That(root.Care, Is.Not.SameAs(previous));
            Assert.That(root.CarePresenter.System, Is.SameAs(root.Care));
            Assert.That(root.System.Run.Phase, Is.EqualTo(WorkPhase.AfterWork));
            Assert.That(root.CareFlow.Phase, Is.EqualTo(CareFlowPhase.Dialogue).Or.EqualTo(CareFlowPhase.Free));
        }

        private void Set(string field, object value) => typeof(WorkRoot).GetField(field, Private).SetValue(root, value);
        private static void Invoke(object target, string method) => target.GetType().GetMethod(method, Private).Invoke(target, null);
    }
}
