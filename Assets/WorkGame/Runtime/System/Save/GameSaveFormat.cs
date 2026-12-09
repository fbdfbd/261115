using System;
using System.Linq;
using UnityEngine;

namespace WorkGame
{
    // 저장 JSON 변환과 이전 형식의 기본값 보정을 한곳에서 처리합니다.
    internal static class GameSaveFormat
    {
        public const int Version = 1;

        [Serializable]
        private sealed class WorkOnlySaveData
        {
            public bool WorkOnly = true;
            public int Version;
            public string SavedAtUtc;
            public int Seed;
            public SavePoint Point;
            public WorkSaveData Work;
        }

        [Serializable]
        private sealed class SaveHeader
        {
            public bool WorkOnly = false;
        }

        public static string WriteGame(GameSaveData data)
        {
            GameSaveValidator.Check(data);
            if (data.Care != null) return JsonUtility.ToJson(data);

            // JsonUtility는 null 참조도 빈 객체로 읽으므로 업무 전용임을 명시합니다.
            return JsonUtility.ToJson(new WorkOnlySaveData
            {
                Version = data.Version,
                SavedAtUtc = data.SavedAtUtc,
                Seed = data.Seed,
                Point = data.Point,
                Work = data.Work
            });
        }

        public static GameSaveData ReadGame(string json)
        {
            var data = JsonUtility.FromJson<GameSaveData>(json);
            var header = JsonUtility.FromJson<SaveHeader>(json);
            if (header?.WorkOnly == true && data != null)
            {
                CheckWorkOnlyPayload(data);
                data.Care = null;
                data.Flow = null;
            }
            GameSaveValidator.Check(data);
            return data;
        }

        public static string WriteProfile(GameProfileData data)
        {
            GameSaveValidator.CheckProfile(data);
            return JsonUtility.ToJson(data);
        }

        public static GameProfileData ReadProfile(string json)
        {
            var data = JsonUtility.FromJson<GameProfileData>(json);
            GameSaveValidator.CheckProfile(data);
            data.Upgrades = (data.Upgrades ?? Array.Empty<string>())
                .Where(id => !string.IsNullOrWhiteSpace(id)).Distinct().ToArray();
            return data;
        }

        private static void CheckWorkOnlyPayload(GameSaveData data)
        {
            var care = data.Care;
            var flow = data.Flow;
            bool hasCare = care != null && (care.Stats?.Length > 0 || care.Friendship != 0 || care.FinishedMonth != 0
                || care.Gifts?.Length > 0 || care.ActiveGifts?.Length > 0 || care.EndingChoices?.Length > 0);
            bool hasFlow = flow != null && (flow.HistoryVersion != 0 || flow.StoryUnlocks?.Length > 0
                || flow.Completed?.Length > 0 || flow.History?.Length > 0 || flow.Promises?.Length > 0);
            if (hasCare || hasFlow) throw new ArgumentException("업무 전용 저장에 육성 데이터가 포함되어 있습니다.");
        }
    }
}
