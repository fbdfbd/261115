using System;
using UnityEngine;

namespace WorkGame
{
    // PlayerPrefs 접근과 디스크 반영 시점만 관리합니다.
    public sealed class PlayerPrefsSaveStore : IGameCheckpointStore
    {
        private readonly Action requestFlush;

        public PlayerPrefsSaveStore(Action requestFlush = null) => this.requestFlush = requestFlush;

        public string Read(string key) => PlayerPrefs.GetString(key, "");

        public void Write(string key, string json)
        {
            PlayerPrefs.SetString(key, json);
            PlayerPrefs.Save();
        }

        public void Delete(string key)
        {
            PlayerPrefs.DeleteKey(key);
            PlayerPrefs.Save();
        }

        public void WriteCheckpoint(string key, string json)
        {
            PlayerPrefs.SetString(key, json);
            if (requestFlush != null) requestFlush();
            else PlayerPrefs.Save();
        }
    }
}
