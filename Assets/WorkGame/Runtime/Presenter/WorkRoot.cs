using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace WorkGame
{
    public sealed class WorkRoot : MonoBehaviour
    {
        [SerializeField] private WorkConfigSO config;
        [Tooltip("끄면 매 실행마다 다른 업무를 뽑습니다. 켜면 Seed로 같은 업무를 재현합니다.")]
        [SerializeField] private bool useFixedSeed;
        [SerializeField] private int seed = 1;
        [Header("캔버스별 View")]
        [SerializeField] private WorkMenuView menuView;
        [SerializeField] private WorkHudView hudView;
        [SerializeField] private WorkDeskView deskView;
        [SerializeField] private WorkPaperView paperView;
        [Header("판정 토스트 — 선택 사항")]
        [SerializeField] private WorkFeedbackView feedbackView;
        [SerializeField] private WorkFeedbackSO feedbackLines;
        [SerializeField] private WorkFeedbackSettingsSO feedbackSettings;
        [Header("강화 트리 — 화면 진입은 UI 버튼에서 연결")]
        [SerializeField] private WorkUpgradeTreeSO upgradeTree;
        [SerializeField] private WorkUpgradeTreeView upgradeView;
        [SerializeField] private WorkFaxView faxView;
        [Header("육성 — 미연결 시 기존 업무 루프 유지")]
        [SerializeField] private CareConfigSO careConfig;
        [Header("달이 상태 — 씬에 배치한 View 연결")]
        [SerializeField] private CareHudView careHudView;
        [SerializeField] private CareStatusView careStatusView;
        [Header("가구함 — 메인 진입 버튼과 씬 View")]
        [SerializeField] private CareFurnitureView careFurnitureView;
        [SerializeField] private Button furnitureButton;
        [Header("달이 대화 — 로그 포함 프리팹")]
        [SerializeField] private CareDialogueView careDialogueView;
        [Header("시간표 — 메인 진입 버튼과 씬 View")]
        [SerializeField] private CareScheduleView careScheduleView;
        [SerializeField] private Button scheduleButton;
        [Header("육성 결과 — 확인 후 약속 대화 / 다음 달")]
        [SerializeField] private CareMonthReportView careMonthReportView;
        [Header("엔딩 — 다른 전환 그룹 바깥에 배치한 전용 View")]
        [SerializeField] private CareEndingView careEndingView;
        [SerializeField] private CareEndingChoiceView careEndingChoiceView;
        private WorkRunSession run;
        private WorkPresentationSession presentation;
        private WorkSaveFlushScheduler saveFlush;
        private Func<string, bool> dialogueReadCheck;
        private Func<string, bool> endingReadCheck;
        private readonly HashSet<string> readEndings = new HashSet<string>();
        private WorkSaveSystem saves;
        private WorkSaveSession saveSession;
        private bool returningToTitle;
        public WorkSaveSystem Saves => saves ?? (saves = new WorkSaveSystem(new PlayerPrefsSaveStore(SaveFlush.Queue)));
        private WorkSaveFlushScheduler SaveFlush => saveFlush
            ?? (saveFlush = new WorkSaveFlushScheduler(this, ReportSaveError));
        public SavePoint? LoadedPoint { get; private set; }
        public int LoadedMonth { get; private set; }
        public string SaveError { get; private set; }

        public WorkSystem System { get; private set; }
        public WorkPresenter Presenter { get; private set; }
        public WorkMenuView MenuView => menuView;
        public WorkUpgradeSystem Upgrades { get; private set; }
        public CareSystem Care { get; private set; }
        public CarePresenter CarePresenter { get; private set; }
        public CareFlowSystem CareFlow { get; private set; }
        public CareEndingView EndingView => careEndingView;
        public event Action<WorkSystem> RunStarted;
        public event Action<CareMonthResult> CareMonthFinished;
        public event Action<CareEndingResult> CareEndingReady;
        public event Action GameFinished;
        public event Action<string> CareBlocked;
        public event Action CareFlowChanged;
        public event Action FurnitureRequested;
        public event Action<string> CareDialogueReadCompleted;
        public event Action<string> EndingReadCompleted;

        private void Start()
        {
            var requested = WorkStartRequest.Take();
            if (System != null) return;
            if (requested.HasValue)
            {
                if (!LoadSave(requested.Value)) Debug.LogError("이어하기 실패: " + SaveError, this);
            }
            else StartRun();
        }
        private void OnEnable()
        {
            if (careEndingView != null) careEndingView.TitleRequested += ReturnToTitle;
            presentation?.Connect();
            if (upgradeView != null) upgradeView.Closed += OnUpgradeClosed;
        }
        private void Update() => System?.AddTime(Time.unscaledDeltaTime);
        private void OnDisable()
        {
            FlushPendingSaves();
            if (careEndingView != null) careEndingView.TitleRequested -= ReturnToTitle;
            if (upgradeView != null) upgradeView.Closed -= OnUpgradeClosed;
            presentation?.Disconnect();
        }
        private void OnDestroy()
        {
            FlushPendingSaves();
            DisposeRun();
        }
        private void OnApplicationFocus(bool focused)
        {
            if (focused) return;
            Presenter?.StopHold();
            FlushPendingSaves();
        }
        private void OnApplicationPause(bool paused)
        {
            if (!paused) return;
            Presenter?.StopHold();
            FlushPendingSaves();
        }
        private void OnApplicationQuit() => FlushPendingSaves();

        private void FlushPendingSaves() => saveFlush?.Flush();

        public void StartRun()
        {
            BuildRun(null);
        }

        private bool BuildRun(GameSaveData saved)
        {
            if (config == null) { Debug.LogError("WorkConfig is missing.", this); return false; }
            int runSeed = saved != null ? saved.Seed : useFixedSeed ? seed : UnityEngine.Random.Range(0, int.MaxValue);
            WorkRunSession next;
            try
            {
                next = WorkRunSession.Create(config, upgradeTree, careConfig, Saves, runSeed, saved);
            }
            catch (Exception error)
            {
                ReportSaveError(error);
                return false;
            }

            DisposeRun();
            run = next;
            System = run.Work;
            Care = run.Care;
            CareFlow = run.CareFlow;
            Upgrades = run.Upgrades;
            LoadedPoint = saved?.Point;
            LoadedMonth = saved?.Work.Month ?? 0;
            SaveError = null;
            ConnectRunEvents();
            saveSession = new WorkSaveSession(Saves, run.Seed, System, Care, CareFlow, saved != null);
            saveSession.Failed += ReportSaveError;

            presentation = new WorkPresentationSession(run, CreatePresentationViews(), config,
                careConfig, CreateFeedback(run.Seed), WasEndingRead);
            Presenter = presentation.Work;
            CarePresenter = presentation.Care;
            presentation.FurnitureRequested += RequestFurniture;
            presentation.EndingReadCompleted += OnEndingRead;
            if (CarePresenter != null)
            {
                CarePresenter.MonthFinished += ShowCareMonth;
                CarePresenter.EndingReady += ShowCareEnding;
            }
            presentation.Connect();
            if (saved == null && (careDialogueView == null || CareFlow == null || !CareFlow.StartIntro())) System.StartRun();
            RunStarted?.Invoke(System);
            if (saved?.Point == SavePoint.CareStart) EnterCare();
            else if (saved?.Point == SavePoint.EndingChoice) CareFlow.ResumeEndingChoice();
            return true;
        }

        private void ConnectRunEvents()
        {
            if (Upgrades != null) Upgrades.Changed += SaveUpgrades;
            if (CareFlow == null) return;
            CareFlow.Changed += OnCareFlowChanged;
            CareFlow.Finished += OnGameFinished;
            CareFlow.Blocked += OnCareBlocked;
            CareFlow.Dialogue.SetReadCheck(WasDialogueRead);
            CareFlow.Dialogue.ReadCompleted += OnDialogueRead;
        }

        private WorkPresentationSession.Views CreatePresentationViews() => new WorkPresentationSession.Views
        {
            Menu = menuView,
            Hud = hudView,
            Desk = deskView,
            Paper = paperView,
            Feedback = feedbackView,
            Fax = faxView,
            Upgrades = upgradeView,
            CareHud = careHudView,
            CareStatus = careStatusView,
            Furniture = careFurnitureView,
            FurnitureButton = furnitureButton,
            Dialogue = careDialogueView,
            Schedule = careScheduleView,
            ScheduleButton = scheduleButton,
            MonthReport = careMonthReportView,
            Ending = careEndingView,
            EndingChoice = careEndingChoiceView
        };

        // 수동 슬롯 번호는 1~4입니다. 자동 슬롯을 포함해 총 5칸입니다.
        public bool SaveManual(int slot)
        {
            if (slot < 1 || slot > 4 || CareFlow?.IsIntro == true) return false;
            try { return Saves.SaveManual((SaveSlot)slot); }
            catch (Exception e) { ReportSaveError(e); return false; }
        }

        public bool LoadAuto() => LoadSave(SaveSlot.Auto);
        public void ReturnToTitle()
        {
            if (returningToTitle) return;
            try
            {
                if (!Application.CanStreamedLevelBeLoaded("01_Title"))
                    throw new InvalidOperationException("타이틀 씬을 빌드 목록에 추가해 주세요.");
                // 엔딩 선택 전 체크포인트를 유지해 이어하기에서 다시 선택할 수 있습니다.
                if (CareFlow?.IsIntro != true && !Saves.SaveAuto())
                    throw new InvalidOperationException("자동 저장할 시작 상태가 없습니다.");
                returningToTitle = true;
                WorkStartRequest.NewRun();
                SceneManager.LoadScene("01_Title");
            }
            catch (Exception error)
            {
                returningToTitle = false;
                ReportSaveError(error);
            }
        }
        public bool LoadManual(int slot) => slot >= 1 && slot <= 4 && LoadSave((SaveSlot)slot);
        private bool LoadSave(SaveSlot slot)
        {
            if (!Saves.TryLoad(slot, out var data, out var error)) { SaveError = error; return false; }
            return BuildRun(data);
        }
        private void ReportSaveError(Exception error) { SaveError = error.Message; Debug.LogError("저장/시작: " + SaveError, this); }
        private void SaveUpgrades()
        {
            try { Saves.SaveUpgrades(System.Run.BoughtUpgrades); }
            catch (Exception error) { ReportSaveError(error); }
        }

        private WorkFeedback CreateFeedback(int runSeed)
        {
            if (feedbackView == null) return null;
            if (feedbackLines == null || feedbackSettings == null)
            {
                Debug.LogWarning("판정 토스트의 대사 SO와 단계 설정 SO를 연결해 주세요.", this);
                return null;
            }
            try
            {
                return new WorkFeedback(feedbackLines.Lines, feedbackSettings.SuccessCounts,
                    feedbackSettings.FailureCounts, unchecked(runSeed + 7919));
            }
            catch (Exception e) { Debug.LogWarning("판정 토스트: " + e.Message, this); return null; }
        }

        // Unity UI events can target this component; the Presenter stays a plain C# object.
        public void OpenPaper(int paperId) => Presenter?.OpenPaper(paperId);
        public void ClosePaper() => Presenter?.ClosePaper();
        public void StartHold(int paperId, int choiceIndex) => Presenter?.StartHold(paperId, choiceIndex);
        public void StartChoice(int choiceIndex) => Presenter?.StartChoice(choiceIndex);
        public void StopHold() => Presenter?.StopHold();
        public void LeaveWork() => Presenter?.LeaveWork();
        public void StartNextMonth()
        {
            if (CareFlow == null) { Presenter?.StartNextMonth(); return; }
            CareFlow.GoNext();
        }

        // 육성 결과창 확인 버튼에서 호출합니다. 한 달에 한 번만 다음 단계로 갑니다.
        public void ContinueAfterCare() => CareFlow?.ConfirmResult();
        public void EnterCare() => CareFlow?.EnterCare();
        public void OpenCarePanel(int kind)
        {
            if (!Enum.IsDefined(typeof(CarePanel), kind)) return;
            if ((CarePanel)kind == CarePanel.Skills) OpenUpgrades();
            else CareFlow?.OpenPanel((CarePanel)kind);
        }
        public void CloseCarePanel()
        {
            if (CareFlow?.Panel == CarePanel.Skills) CloseUpgrades();
            else CareFlow?.ClosePanel();
        }
        public void TalkToDali() => CareFlow?.Talk();
        public void NextCareDialogue() => CareFlow?.Dialogue.Next();
        public void ChooseCareDialogue(int index) => CareFlow?.Dialogue.Choose(index);
        public void SetDialogueReadCheck(Func<string, bool> check)
        {
            dialogueReadCheck = check;
            CareFlow?.Dialogue.SetReadCheck(WasDialogueRead);
        }
        private bool WasDialogueRead(string id) => Saves.WasDialogueRead(id) || (dialogueReadCheck?.Invoke(id) ?? false);
        private void OnDialogueRead(string id)
        {
            try { Saves.MarkDialogueRead(id); }
            catch (Exception e) { ReportSaveError(e); }
            CareDialogueReadCompleted?.Invoke(id);
        }
        public void ChooseEnding(string id) => CareFlow?.ChooseEnding(id);
        public void SetEndingReadCheck(Func<string, bool> check)
        {
            endingReadCheck = check;
            presentation?.RefreshEndingChoices();
        }
        private bool WasEndingRead(string id) => readEndings.Contains(id) || Saves.WasEndingRead(id) || (endingReadCheck?.Invoke(id) ?? false);
        private void OnEndingRead(string id)
        {
            readEndings.Add(id);
            try { Saves.MarkEndingRead(id); }
            catch (Exception e) { ReportSaveError(e); }
            EndingReadCompleted?.Invoke(id);
        }
        public void SetCareDialogueBlocked(bool blocked)
        {
            careDialogueView?.SetInputBlocked(blocked);
            careEndingView?.SetInputBlocked(blocked);
        }
        public void ClearCareLesson(int slot) => CarePresenter?.ClearLesson(slot);
        public void OpenSchedule() => presentation?.OpenSchedule();
        private void OnCareFlowChanged() => CareFlowChanged?.Invoke();
        private void OnCareBlocked(string message) => CareBlocked?.Invoke(message);
        private void OnGameFinished() => GameFinished?.Invoke();
        public void OpenFurniture() => presentation?.OpenFurniture();
        private void RequestFurniture()
        {
            OpenFurniture();
            FurnitureRequested?.Invoke();
        }

        public void SetHomeLesson(int slot) => CarePresenter?.SetHome(slot);
        public void SetRestLesson(int slot) => CarePresenter?.SetRest(slot);
        public void BuyGift(string id) => CarePresenter?.BuyGift(id);
        public void SetActiveGift(string id) => CarePresenter?.SetActiveGift(id);
        public void ClearActiveGift(int kind)
        {
            if (Enum.IsDefined(typeof(CareGiftKind), kind)) CarePresenter?.ClearActiveGift((CareGiftKind)kind);
        }
        public void AddFriendship(int amount) => CarePresenter?.AddFriendship(amount);
        private void ShowCareMonth(CareMonthResult result) => CareMonthFinished?.Invoke(result);
        private void ShowCareEnding(CareEndingResult result) => CareEndingReady?.Invoke(result);
        public void Pause() => Presenter?.Pause();
        public void Resume() => Presenter?.Resume();
        public void OpenUpgrades()
        {
            if (upgradeView == null || (CareFlow != null && !CareFlow.OpenPanel(CarePanel.Skills))) return;
            upgradeView.Open();
        }
        public void CloseUpgrades() => upgradeView?.Close();
        private void OnUpgradeClosed()
        {
            if (CareFlow?.Panel == CarePanel.Skills) CareFlow.ClosePanel();
        }
        public void BuyUpgrade(string id) => Upgrades?.Buy(id);
        public void SetSortEnabled(bool enabled) => System?.SetSortEnabled(enabled);
        public void SetFaxVisible(bool visible) => System?.SetFaxVisible(visible);

        private void DisposeRun()
        {
            saveSession?.Dispose();
            saveSession = null;
            if (Upgrades != null) Upgrades.Changed -= SaveUpgrades;
            if (CareFlow != null)
            {
                CareFlow.Changed -= OnCareFlowChanged;
                CareFlow.Finished -= OnGameFinished;
                CareFlow.Blocked -= OnCareBlocked;
                CareFlow.Dialogue.ReadCompleted -= OnDialogueRead;
            }
            presentation?.Dispose();
            presentation = null;
            run?.Dispose();
            run = null;
            Presenter = null;
            CarePresenter = null;
            CareFlow = null;
            Care = null;
            Upgrades = null;
            System = null;
        }
    }
}
