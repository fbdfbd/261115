namespace WorkGame
{
    // 저장 위치와 매체를 숨깁니다. 슬롯·JSON·게임 규칙은 저장소가 해석하지 않습니다.
    public interface IGameSaveStore
    {
        string Read(string key);
        void Write(string key, string json);
        void Delete(string key);
    }

    // 화면 전환에 맞춰 디스크 반영을 예약할 수 있는 저장소의 선택 기능입니다.
    public interface IGameCheckpointStore : IGameSaveStore
    {
        void WriteCheckpoint(string key, string json);
    }
}
