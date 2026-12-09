using System;
using System.Collections;
using UnityEngine;

namespace WorkGame
{
    // 화면을 덮는 전환이 끝난 뒤 저장을 디스크에 반영합니다. 저장 형식과 슬롯은 다루지 않습니다.
    internal sealed class WorkSaveFlushScheduler
    {
        private readonly MonoBehaviour host;
        private readonly Action<Exception> reportError;
        private Coroutine routine;
        private bool pending;

        public WorkSaveFlushScheduler(MonoBehaviour host, Action<Exception> reportError)
        {
            this.host = host;
            this.reportError = reportError;
        }

        public void Queue()
        {
            pending = true;
            if (!host.isActiveAndEnabled)
            {
                Flush();
                return;
            }
            if (routine == null) routine = host.StartCoroutine(FlushWhenCovered());
        }

        private IEnumerator FlushWhenCovered()
        {
            // UI를 생성하는 이벤트 안에서 디스크 저장을 실행하지 않습니다.
            yield return null;
            var transitions = UnityEngine.Object.FindObjectsByType<DiagonalTransitionView>(FindObjectsSortMode.None);
            bool sweeping;
            do
            {
                sweeping = false;
                foreach (var transition in transitions)
                {
                    if (transition == null || !transition.isActiveAndEnabled
                        || !transition.IsPlaying || transition.IsCovered) continue;
                    sweeping = true;
                    break;
                }
                if (sweeping) yield return null;
            } while (sweeping);
            routine = null;
            Flush();
        }

        public void Flush()
        {
            if (routine != null)
            {
                host.StopCoroutine(routine);
                routine = null;
            }
            if (!pending) return;
            try
            {
                PlayerPrefs.Save();
                pending = false;
            }
            catch (Exception error)
            {
                reportError(error);
            }
        }
    }
}
