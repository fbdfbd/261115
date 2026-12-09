using System;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace WorkGame.Tests
{
    public sealed class WorkSaveFormatTests
    {
        private sealed class CheckpointStore : IGameCheckpointStore
        {
            public readonly Dictionary<string, string> Data = new Dictionary<string, string>();
            public int ImmediateWrites;
            public int CheckpointWrites;
            public bool FailWrites;

            public string Read(string key) => Data.TryGetValue(key, out var json) ? json : "";
            public void Delete(string key) => Data.Remove(key);

            public void Write(string key, string json)
            {
                if (FailWrites) throw new InvalidOperationException("저장 실패");
                ImmediateWrites++;
                Data[key] = json;
            }

            public void WriteCheckpoint(string key, string json)
            {
                if (FailWrites) throw new InvalidOperationException("저장 실패");
                CheckpointWrites++;
                Data[key] = json;
            }
        }

        // 업무 전용 저장은 읽을 때 가짜 육성 객체를 만들지 않고 업무를 복원한다.
        [Test]
        public void WorkOnlyCheckpointRestoresWithoutCareOrFlow()
        {
            var store = new CheckpointStore();
            var saves = new WorkSaveSystem(store);
            CaptureCheckpoint(saves);
            var reopened = new WorkSaveSystem(store);

            Assert.That(reopened.TryLoad(SaveSlot.Auto, out var data, out var error), Is.True, error);

            Assert.That(data.Care, Is.Null);
            Assert.That(data.Flow, Is.Null);
            Assert.That(data.Seed, Is.EqualTo(42));
            Assert.That(data.Version, Is.EqualTo(1));
            using var restored = new WorkSystem(new WorkSettings(), Array.Empty<WorkPaper>());
            restored.RestoreSave(data.Work);
            Assert.That(restored.Run.Phase, Is.EqualTo(WorkPhase.Working));
            Assert.That(restored.Run.Month, Is.EqualTo(1));
        }

        // 업무 전용 체크포인트도 수동 슬롯으로 그대로 복사하고 미리보기에 표시한다.
        [Test]
        public void WorkOnlyManualSlotCopiesTheCheckpointAndShowsReadyPreview()
        {
            var store = new CheckpointStore();
            var saves = new WorkSaveSystem(store);
            CaptureCheckpoint(saves);

            Assert.That(saves.SaveManual(SaveSlot.Manual4), Is.True);

            Assert.That(store.Read("WorkGame.Save.Manual4"), Is.EqualTo(store.Read("WorkGame.Save.Auto")));
            Assert.That(saves.TryLoad(SaveSlot.Manual4, out var data, out var error), Is.True, error);
            Assert.That(data.Care, Is.Null);
            Assert.That(saves.GetSlotInfo(SaveSlot.Manual4).State, Is.EqualTo(SaveSlotState.Ready));
        }

        // 기존 버전 1 육성 JSON은 추가 구분 필드 없이 읽고 원래 슬롯 문자열을 보존한다.
        [Test]
        public void LegacyCareJsonLoadsWithoutRewritingTheSlot()
        {
            var store = new CheckpointStore();
            var saves = new WorkSaveSystem(store);
            var captured = CaptureCheckpoint(saves, withCare: true);
            string legacyJson = JsonUtility.ToJson(captured);
            store.Data["WorkGame.Save.Manual1"] = legacyJson;

            var reopened = new WorkSaveSystem(store);
            Assert.That(reopened.TryLoad(SaveSlot.Manual1, out var loaded, out var error), Is.True, error);

            Assert.That(loaded.Care.Stats, Is.EqualTo(captured.Care.Stats));
            Assert.That(loaded.Flow.Completed, Is.EqualTo(captured.Flow.Completed));
            Assert.That(store.Read("WorkGame.Save.Manual1"), Is.EqualTo(legacyJson));
            Assert.That(legacyJson, Does.Not.Contain("WorkOnly"));
        }

        // 업무 전용 구분자가 있어도 실제 육성 데이터가 섞여 있으면 조용히 버리지 않는다.
        [TestCase("\"Care\":{\"Stats\":[1]}")]
        [TestCase("\"Flow\":{\"Completed\":[\"talk/1\"]}")]
        public void WorkOnlyMarkerRejectsConflictingCarePayload(string payload)
        {
            var store = new CheckpointStore();
            var saves = new WorkSaveSystem(store);
            CaptureCheckpoint(saves);
            string json = store.Read("WorkGame.Save.Auto");
            store.Data["WorkGame.Save.Manual1"] = json.Substring(0, json.Length - 1) + "," + payload + "}";

            bool loaded = saves.TryLoad(SaveSlot.Manual1, out var data, out var error);

            Assert.That(loaded, Is.False);
            Assert.That(data, Is.Null);
            Assert.That(error, Does.Contain("업무 전용 저장에 육성 데이터"));
        }

        // 구분자가 없는 손상된 육성 저장을 업무 전용으로 오인해 통과시키지 않는다.
        [Test]
        public void BrokenLegacyCareDataIsStillRejected()
        {
            var store = new CheckpointStore();
            var saves = new WorkSaveSystem(store);
            var captured = CaptureCheckpoint(saves, withCare: true);
            captured.Care.Stats = Array.Empty<int>();
            store.Data["WorkGame.Save.Manual1"] = JsonUtility.ToJson(captured);

            Assert.That(saves.TryLoad(SaveSlot.Manual1, out var data, out var error), Is.False);

            Assert.That(data, Is.Null);
            Assert.That(error, Does.Contain("육성 저장 데이터가 불완전"));
        }

        // 체크포인트만 예약 쓰기를 사용하고 수동 저장·자동 복사·읽음 기록은 즉시 쓴다.
        [Test]
        public void CheckpointsUseTheOptionalStoreContractInsteadOfAConcreteBackend()
        {
            var store = new CheckpointStore();
            var saves = new WorkSaveSystem(store);

            CaptureCheckpoint(saves);
            Assert.That(store.CheckpointWrites, Is.EqualTo(1));
            Assert.That(store.ImmediateWrites, Is.Zero);

            Assert.That(saves.SaveManual(SaveSlot.Manual1), Is.True);
            Assert.That(saves.SaveAuto(), Is.True);
            saves.MarkEndingRead("ending");

            Assert.That(store.CheckpointWrites, Is.EqualTo(1));
            Assert.That(store.ImmediateWrites, Is.EqualTo(3));
        }

        // 예약 저장소가 실패해도 메모리 체크포인트와 수동 저장 원본을 교체하지 않는다.
        [Test]
        public void FailedCheckpointWriteKeepsThePreviousSnapshot()
        {
            var store = new CheckpointStore();
            var saves = new WorkSaveSystem(store);
            var replacement = CaptureCheckpoint(saves);
            string before = store.Read("WorkGame.Save.Auto");
            replacement.Work.Money = 9999;
            store.FailWrites = true;

            Assert.Throws<InvalidOperationException>(() => saves.UseCheckpoint(replacement));

            store.FailWrites = false;
            Assert.That(saves.SaveManual(SaveSlot.Manual1), Is.True);
            Assert.That(store.Read("WorkGame.Save.Auto"), Is.EqualTo(before));
            Assert.That(store.Read("WorkGame.Save.Manual1"), Is.EqualTo(before));
        }

        // 저장 형식 검증에서 잘못된 버전·월·진입 시점을 거부하고 기존 체크포인트를 보존한다.
        [TestCase("version")]
        [TestCase("month")]
        [TestCase("point")]
        public void InvalidCheckpointCannotReplaceTheCurrentSnapshot(string invalidField)
        {
            var store = new CheckpointStore();
            var saves = new WorkSaveSystem(store);
            var invalid = CaptureCheckpoint(saves);
            string before = store.Read("WorkGame.Save.Auto");
            if (invalidField == "version") invalid.Version = 999;
            else if (invalidField == "month") invalid.Work.Month = 0;
            else invalid.Point = SavePoint.CareStart;

            Assert.Throws<ArgumentException>(() => saves.UseCheckpoint(invalid));

            Assert.That(store.Read("WorkGame.Save.Auto"), Is.EqualTo(before));
            Assert.That(store.CheckpointWrites, Is.EqualTo(1));
        }

        // 공용 기록 쓰기가 실패하면 메모리의 읽음 기록도 바꾸지 않는다.
        [Test]
        public void FailedProfileWriteDoesNotMarkAnEndingAsRead()
        {
            var store = new CheckpointStore { FailWrites = true };
            var saves = new WorkSaveSystem(store);

            Assert.Throws<InvalidOperationException>(() => saves.MarkEndingRead("ending"));

            Assert.That(saves.WasEndingRead("ending"), Is.False);
            store.FailWrites = false;
            saves.MarkEndingRead("ending");
            Assert.That(new WorkSaveSystem(store).WasEndingRead("ending"), Is.True);
        }

        private static GameSaveData CaptureCheckpoint(WorkSaveSystem saves, bool withCare = false)
        {
            using var work = new WorkSystem(new WorkSettings(), Array.Empty<WorkPaper>());
            if (!withCare)
            {
                work.StartRun();
                return saves.Capture(42, SavePoint.WorkStart, work, null, null);
            }

            using var care = new CareSystem(work, new[]
            {
                new CareLesson(CareSystem.HomeId, "홈스쿨링", 1, 0, Array.Empty<CareGain>()),
                new CareLesson(CareSystem.RestId, "휴식", 1, 0, Array.Empty<CareGain>())
            }, Array.Empty<CareSynergy>(), Array.Empty<CareGift>(), Array.Empty<CareEnding>(),
                new CareEnding("fallback", "백수", 0, Array.Empty<CareGain>(), "", "", "", ""),
                Array.Empty<CareGain>());
            using var flow = new CareFlowSystem(work, care, new CareDialogueFile());
            work.StartRun();
            return saves.Capture(42, SavePoint.WorkStart, work, care, flow);
        }
    }
}
