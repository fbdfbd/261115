using System;
using System.Linq;

namespace WorkGame
{
    // 저장 형식의 필수 항목과 체크포인트의 일관성을 검사합니다.
    // 에셋 ID·상한·계획 일치 여부는 복원 대상 System이 검사합니다.
    internal static class GameSaveValidator
    {
        public static void Check(GameSaveData data)
        {
            if (data == null || data.Version != GameSaveFormat.Version)
                throw new ArgumentException("지원하지 않는 저장 버전입니다.");
            CheckRequiredData(data);
            CheckCheckpoint(data);
            CheckCare(data);
        }

        private static void CheckRequiredData(GameSaveData data)
        {
            if (!Enum.IsDefined(typeof(SavePoint), data.Point) || data.Work == null
                || data.Work.Month < 1 || data.Work.Month > 12 || (data.Care == null) != (data.Flow == null)
                || data.Work.Papers == null || data.Work.MonthPapers == null
                || data.Work.Months == null || data.Work.Upgrades == null)
                throw new ArgumentException("저장 데이터가 불완전합니다.");
        }

        private static void CheckCheckpoint(GameSaveData data)
        {
            bool working = data.Point == SavePoint.WorkStart;
            if (working ? data.Work.Phase != WorkPhase.Working || data.Work.Seconds != 0
                : data.Work.Phase != (data.Work.Month == 12 ? WorkPhase.Finished : WorkPhase.AfterWork))
                throw new ArgumentException("루프 시작 상태만 저장할 수 있습니다.");

            if (working && (data.Work.Right != 0 || data.Work.Wrong != 0
                || data.Work.PointsEarned != 0 || data.Work.PointPenalty != 0
                || data.Work.Papers.Any(paper => paper == null
                    || (data.Work.MonthPapers.Contains(paper.Id) && paper.Choice != -1))))
                throw new ArgumentException("업무 도중의 상태는 시작 체크포인트로 저장할 수 없습니다.");
        }

        private static void CheckCare(GameSaveData data)
        {
            if (data.Care == null)
            {
                if (data.Point != SavePoint.WorkStart) throw new ArgumentException("육성 데이터가 없습니다.");
                return;
            }

            int finishedMonth = data.Point == SavePoint.EndingChoice ? 12 : data.Work.Month - 1;
            if (data.Care.FinishedMonth != finishedMonth)
                throw new ArgumentException("육성 진행 월이 올바르지 않습니다.");
            if (data.Care.Stats == null || data.Care.Stats.Length != 12 || data.Care.Stats.Any(value => value < 0)
                || data.Care.Gifts == null || data.Care.ActiveGifts == null || data.Care.EndingChoices == null
                || data.Flow.Completed == null || data.Flow.History == null || data.Flow.Promises == null)
                throw new ArgumentException("육성 저장 데이터가 불완전합니다.");
            if (data.Point == SavePoint.EndingChoice && (data.Work.Month != 12
                || data.Care.EndingChoices.Length < 1 || data.Care.EndingChoices.Length > 5))
                throw new ArgumentException("엔딩 선택 데이터가 올바르지 않습니다.");
        }

        public static void CheckProfile(GameProfileData data)
        {
            if (data == null || data.Version != GameSaveFormat.Version || data.Endings == null || data.Dialogues == null)
                throw new ArgumentException("읽음 기록의 형식 또는 버전을 확인하세요.");
        }
    }
}
