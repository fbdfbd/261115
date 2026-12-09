using System;
using System.Collections.Generic;
using System.Linq;

namespace WorkGame
{
    // 현재 루프의 시작 JSON을 보관합니다. 수동 저장은 이 JSON만 복사합니다.
    public sealed class WorkSaveSystem
    {
        public const int Version = GameSaveFormat.Version;
        private readonly IGameSaveStore store;
        private readonly string prefix;
        private string checkpoint;
        private GameProfileData profile;
        public bool HasCheckpoint => checkpoint != null;
        public string ProfileError { get; private set; }

        public WorkSaveSystem(IGameSaveStore store, string prefix = "WorkGame.Save")
        {
            this.store = store ?? throw new ArgumentNullException(nameof(store));
            if (string.IsNullOrWhiteSpace(prefix)) throw new ArgumentException("저장 키가 비어 있습니다.");
            this.prefix = prefix;
            profile = ReadProfile();
        }

        public GameSaveData Capture(int seed, SavePoint point, WorkSystem work, CareSystem care, CareFlowSystem flow)
        {
            var data = new GameSaveData
            {
                Version = Version, SavedAtUtc = DateTime.UtcNow.ToString("O"), Seed = seed, Point = point,
                Work = work.CaptureSave(), Care = care?.CaptureSave(point), Flow = flow?.CaptureSave()
            };
            UseCheckpoint(data);
            return data;
        }

        // 복원에 성공한 뒤 호출합니다. 수동 슬롯은 그대로 두고 자동 슬롯을 갱신합니다.
        public void UseCheckpoint(GameSaveData data)
        {
            string json = GameSaveFormat.WriteGame(data);
            if (store is IGameCheckpointStore checkpoints) checkpoints.WriteCheckpoint(Key(SaveSlot.Auto), json);
            else store.Write(Key(SaveSlot.Auto), json);
            checkpoint = json;
        }

        public bool SaveManual(SaveSlot slot)
        {
            CheckSlot(slot);
            if (slot == SaveSlot.Auto || checkpoint == null) return false;
            store.Write(Key(slot), checkpoint);
            return true;
        }

        public bool SaveAuto()
        {
            if (checkpoint == null) return false;
            store.Write(Key(SaveSlot.Auto), checkpoint);
            return true;
        }

        public bool TryLoad(SaveSlot slot, out GameSaveData data, out string error)
        {
            data = null;
            error = null;
            try
            {
                string json = store.Read(Key(slot));
                if (string.IsNullOrEmpty(json))
                {
                    error = "비어 있는 저장 슬롯입니다.";
                    return false;
                }
                var loaded = GameSaveFormat.ReadGame(json);
                // 슬롯의 포인트 등은 그대로 두고 구매 스킬만 최신 공용 상태로 복원합니다.
                loaded.Work.Upgrades = GetInheritedUpgrades();
                data = loaded;
                return true;
            }
            catch (Exception exception)
            {
                error = "저장 파일을 읽지 못했습니다: " + exception.Message;
                return false;
            }
        }

        public bool HasSave(SaveSlot slot) => TryLoad(slot, out _, out _);
        public SaveSlotInfo GetSlotInfo(SaveSlot slot)
        {
            try
            {
                if (string.IsNullOrEmpty(store.Read(Key(slot)))) return new SaveSlotInfo(slot, SaveSlotState.Empty);
                if (TryLoad(slot, out var data, out var error)) return new SaveSlotInfo(slot, SaveSlotState.Ready, data);
                return new SaveSlotInfo(slot, SaveSlotState.Invalid, error: error);
            }
            catch (Exception error) { return new SaveSlotInfo(slot, SaveSlotState.Invalid, error: error.Message); }
        }
        public void Delete(SaveSlot slot) => store.Delete(Key(slot));
        public bool WasEndingRead(string id) => profile.Endings.Contains(id);
        public bool HasReadEnding => profile.Endings.Any(id => !string.IsNullOrWhiteSpace(id));
        public bool WasDialogueRead(string id) => profile.Dialogues.Contains(id);
        public string[] GetInheritedUpgrades()
        {
            if (!profile.SharedUpgradesReady) MigrateUpgrades();
            return profile.Upgrades.ToArray();
        }
        public void MarkEndingRead(string id) => MarkRead(id, true);
        public void MarkDialogueRead(string id) => MarkRead(id, false);

        private void MarkRead(string id, bool ending)
        {
            if (string.IsNullOrWhiteSpace(id) || (ending ? WasEndingRead(id) : WasDialogueRead(id))) return;
            var next = new GameProfileData
            {
                Version = Version,
                Endings = ending ? profile.Endings.Append(id).ToArray() : profile.Endings,
                Dialogues = ending ? profile.Dialogues : profile.Dialogues.Append(id).ToArray(),
                Upgrades = profile.Upgrades,
                SharedUpgradesReady = profile.SharedUpgradesReady
            };
            store.Write(prefix + ".Profile", GameSaveFormat.WriteProfile(next));
            profile = next;
        }

        public void SaveUpgrades(IEnumerable<string> bought)
        {
            if (!profile.SharedUpgradesReady) MigrateUpgrades();
            WriteUpgrades(bought);
        }

        private void MigrateUpgrades()
        {
            var merged = profile.Upgrades.ToHashSet();
            // 이전 버전의 슬롯에서 한 번만 이전합니다. 이후에는 공용 기록만 사용합니다.
            foreach (SaveSlot slot in Enum.GetValues(typeof(SaveSlot)))
            {
                string json = store.Read(Key(slot));
                if (string.IsNullOrEmpty(json)) continue;
                GameSaveData data;
                try
                {
                    data = GameSaveFormat.ReadGame(json);
                }
                catch (Exception) { continue; }
                merged.UnionWith(data.Work.Upgrades.Where(id => !string.IsNullOrWhiteSpace(id)));
            }
            WriteUpgrades(merged);
        }

        private void WriteUpgrades(IEnumerable<string> bought)
        {
            var ids = bought.Where(id => !string.IsNullOrWhiteSpace(id)).Distinct().OrderBy(id => id, StringComparer.Ordinal).ToArray();
            if (profile.SharedUpgradesReady && profile.Upgrades.SequenceEqual(ids)) return;
            var next = new GameProfileData
            {
                Version = Version, Endings = profile.Endings, Dialogues = profile.Dialogues,
                Upgrades = ids, SharedUpgradesReady = true
            };
            store.Write(prefix + ".Profile", GameSaveFormat.WriteProfile(next));
            profile = next;
        }

        private GameProfileData ReadProfile()
        {
            try
            {
                string json = store.Read(prefix + ".Profile");
                if (!string.IsNullOrEmpty(json)) return GameSaveFormat.ReadProfile(json);
            }
            catch (Exception e) { ProfileError = e.Message; }
            return new GameProfileData { Version = Version };
        }

        private string Key(SaveSlot slot)
        {
            CheckSlot(slot);
            return prefix + "." + slot;
        }
        private static void CheckSlot(SaveSlot slot)
        {
            if (!Enum.IsDefined(typeof(SaveSlot), slot)) throw new ArgumentOutOfRangeException(nameof(slot));
        }
    }
}
