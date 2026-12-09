using System;
using System.Linq;

namespace WorkGame
{
    // 한 회차의 시스템을 생성·복원하고 함께 종료합니다. UI나 씬에는 접근하지 않습니다.
    public sealed class WorkRunSession : IDisposable
    {
        public int Seed { get; }
        public WorkSystem Work { get; private set; }
        public WorkUpgradeSystem Upgrades { get; private set; }
        public CareSystem Care { get; private set; }
        public CareFlowSystem CareFlow { get; private set; }

        private WorkRunSession(int seed) => Seed = seed;

        // 복원에 실패하면 새로 만든 시스템만 정리합니다. 기존 회차 교체는 호출자가 맡습니다.
        public static WorkRunSession Create(WorkConfigSO config, WorkUpgradeTreeSO upgradeTree,
            CareConfigSO careConfig, WorkSaveSystem saves, int seed, GameSaveData saved = null)
        {
            if (config == null) throw new ArgumentNullException(nameof(config));
            if (saves == null) throw new ArgumentNullException(nameof(saves));

            var session = new WorkRunSession(saved?.Seed ?? seed);
            try
            {
                session.Work = config.CreateSystem(session.Seed);
                if (saved != null) session.Work.RestoreSave(saved.Work);
                session.CreateUpgrades(upgradeTree, saves, saved == null);
                session.CreateCare(careConfig, saved);
                if (saved != null) saves.UseCheckpoint(saved);
                return session;
            }
            catch
            {
                session.Dispose();
                throw;
            }
        }

        private void CreateUpgrades(WorkUpgradeTreeSO tree, WorkSaveSystem saves, bool inherit)
        {
            if (tree == null)
            {
                if (Work.Run.BoughtUpgrades.Count > 0)
                    throw new ArgumentException("강화 트리 SO가 필요합니다.");
                return;
            }

            var nodes = tree.CreateNodes();
            var knownIds = nodes.Select(node => node.Id).ToHashSet();
            if (inherit) Work.InheritUpgrades(saves.GetInheritedUpgrades().Where(knownIds.Contains));
            if (Work.Run.BoughtUpgrades.Any(id => !knownIds.Contains(id)))
                throw new ArgumentException("저장된 강화 노드를 찾을 수 없습니다.");

            Work.Fax.SetSecondsPerPaper(tree.FaxSeconds);
            Upgrades = new WorkUpgradeSystem(Work, nodes);
        }

        private void CreateCare(CareConfigSO config, GameSaveData saved)
        {
            if (saved != null && (saved.Care != null) != (config != null))
                throw new ArgumentException("저장 당시와 육성 설정이 다릅니다.");
            if (config == null) return;

            Care = config.CreateSystem(Work);
            CareFlow = new CareFlowSystem(Work, Care, config.CreateDialogues());
            if (saved == null) return;

            Care.RestoreSave(saved.Care);
            CareFlow.RestoreSave(saved.Flow, saved.Point);
        }

        public void Dispose()
        {
            CareFlow?.Dispose();
            CareFlow = null;
            Care?.Dispose();
            Care = null;
            Upgrades = null;
            Work?.Dispose();
            Work = null;
        }
    }
}
