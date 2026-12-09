using System;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;

namespace WorkGame.Tests
{
    public sealed class CharacterSfxTests
    {
        private sealed class Handle : IGameSfxHandle
        {
            public bool IsPlaying { get; set; } = true;
            public void SetPaused(bool paused) { }
            public void Dispose() => IsPlaying = false;
        }
        private sealed class Player : IGameSfxPlayer
        {
            public readonly List<GameSfxClip> Calls = new List<GameSfxClip>();
            public Handle Last;
            public IGameSfxHandle Play(GameSfxClip sound, bool loop = false)
            {
                Assert.That(loop, Is.False);
                Calls.Add(sound);
                Last = new Handle();
                return Last;
            }
        }
        private sealed class Run : IDisposable
        {
            private readonly UnityEngine.SceneManagement.Scene preview = EditorSceneManager.NewPreviewScene();
            private readonly GameObject owner = new GameObject("Petting SFX test");
            private readonly CareConfigSO config = ScriptableObject.CreateInstance<CareConfigSO>();
            private readonly UnityEngine.Random.State randomState = UnityEngine.Random.state;
            private readonly AudioClip first = AudioClip.Create("Petting test A", 64, 1, 8000, false);
            private readonly AudioClip second = AudioClip.Create("Petting test B", 64, 1, 8000, false);
            public readonly CharacterSfxSO Sounds = ScriptableObject.CreateInstance<CharacterSfxSO>();
            public readonly WorkSystem Work = new WorkSystem(new WorkSettings(), Array.Empty<WorkPaper>());
            public readonly CareSystem Care;
            public readonly CareFlowSystem Flow;
            public readonly CharacterPettingView View;
            public readonly CharacterSfxPresenter Presenter;
            public readonly Player Audio = new Player();
            public float Time;
            public int NextIndex, Chooses, ValidChoices;

            public Run()
            {
                owner.SetActive(false);
                UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(owner, preview);
                var root = owner.AddComponent<WorkRoot>();
                var character = owner.AddComponent<CharacterExpressionAnimator>();
                View = owner.AddComponent<CharacterPettingView>();
                Set(View, "hearts", Array.Empty<SpriteRenderer>());
                Set(View, "hitAreas", Array.Empty<SpriteRenderer>());
                Set(View, "workRoot", root);
                Set(View, "character", character);
                Care = config.CreateSystem(Work);
                Flow = new CareFlowSystem(Work, Care, new CareDialogueFile
                {
                    Dialogues = new[] { new CareDialogueData { Id = "talk", Lines = new[] { new CareDialogueLine { Text = "대화" } } } },
                    MonthTalks = new[] { new CareMonthTalk { Month = 1, Dialogue = "talk" } }
                });
                typeof(WorkRoot).GetProperty("CareFlow").SetValue(root, Flow);
                Work.StartRun();
                Work.AddTime(Work.MonthSeconds);
                Work.LeaveWork();
                Flow.EnterCare();
                owner.SetActive(true);
                Sounds.Petting = new[] { new GameSfxClip { Clip = first }, new GameSfxClip { Clip = second } };
                Presenter = new CharacterSfxPresenter(View, Sounds, Audio, () => Time,
                    count => { Chooses++; ValidChoices = count; return NextIndex; });
            }
            public void Click(PointerEventData.InputButton button = PointerEventData.InputButton.Left)
            {
                var data = new PointerEventData(null) { button = button, pointerId = 1 };
                View.OnPointerDown(data);
                View.OnPointerClick(data);
            }
            public void Dispose()
            {
                Presenter.Dispose();
                Flow.Dispose();
                Care.Dispose();
                Work.Dispose();
                UnityEngine.Object.DestroyImmediate(owner);
                UnityEngine.Object.DestroyImmediate(Sounds);
                UnityEngine.Object.DestroyImmediate(config);
                UnityEngine.Object.DestroyImmediate(first);
                UnityEngine.Object.DestroyImmediate(second);
                EditorSceneManager.ClosePreviewScene(preview);
                UnityEngine.Random.state = randomState;
            }
        }

        // 쓰다듬기 성공 시 유효한 소리 하나를 고르고 연속 클릭의 중첩을 막는다.
        [Test]
        public void AcceptedPetPicksOneValidSoundAndDoesNotOverlapRapidClicks()
        {
            using var run = new Run();
            var a = run.Sounds.Petting[0];
            var b = run.Sounds.Petting[1];
            run.Sounds.Petting = new[] { null, a, new GameSfxClip(), b };
            run.NextIndex = 1;
            run.Click();
            Assert.That(run.Audio.Calls, Is.EqualTo(new[] { b }));
            Assert.That(run.ValidChoices, Is.EqualTo(2));
            run.Time = 0.5f;
            run.Click();
            Assert.That(run.Audio.Calls.Count, Is.EqualTo(1));
            run.Audio.Last.IsPlaying = false;
            run.NextIndex = 0;
            run.Click();
            Assert.That(run.Audio.Calls, Is.EqualTo(new[] { b, a }));
        }

        // 비어 있거나 없는 소리는 무음 처리하고 무작위 후보에서 제외한다.
        [Test]
        public void EmptyOrMissingEntriesAreSilentAndNeverRandomlySelected()
        {
            using var run = new Run();
            run.Sounds.Petting = new[] { null, new GameSfxClip() };
            run.Click();
            Assert.That(run.Audio.Calls, Is.Empty);
            Assert.That(run.Chooses, Is.Zero);
            run.Sounds.Petting = null;
            Assert.That(run.Sounds.PettingCount, Is.Zero);
            Assert.That(run.Sounds.GetPetting(0), Is.Null);
            Assert.That(run.Sounds.GetPetting(-1), Is.Null);
        }

        // 누르기만 하거나 우클릭하거나 누르지 않은 클릭에는 소리를 내지 않는다.
        [Test]
        public void PointerDownAloneRightClickAndClickWithoutPressDoNotSound()
        {
            using var run = new Run();
            var data = new PointerEventData(null) { button = PointerEventData.InputButton.Left, pointerId = 1 };
            run.View.OnPointerClick(data);
            Assert.That(run.Audio.Calls, Is.Empty);
            run.View.OnPointerDown(data);
            Assert.That(run.Audio.Calls, Is.Empty);
            run.Click(PointerEventData.InputButton.Right);
            Assert.That(run.Audio.Calls, Is.Empty);
            run.Click();
            Assert.That(run.Audio.Calls.Count, Is.EqualTo(1));
        }

        // 짧은 소리도 최소 재생 간격을 지킨다.
        [Test]
        public void MinimumIntervalAlsoLimitsVeryShortSounds()
        {
            using var run = new Run();
            run.Sounds.PettingMinInterval = 1f;
            run.Click();
            run.Audio.Last.IsPlaying = false;
            run.Time = 0.1f;
            run.Click();
            Assert.That(run.Audio.Calls.Count, Is.EqualTo(1));
            run.Time = 1f;
            run.Click();
            Assert.That(run.Audio.Calls.Count, Is.EqualTo(2));
        }

        // 쓰다듬기가 불가능해지면 소리를 멈추고 새 재생을 막는다.
        [TestCase("pause")]
        [TestCase("panel")]
        [TestCase("dialogue")]
        [TestCase("disable")]
        public void LosingPettingAvailabilityStopsTheSoundAndBlocksNewOnes(string cause)
        {
            using var run = new Run();
            run.Click();
            switch (cause)
            {
                case "pause": run.Work.SetPaused(true);
                break;
                case "panel": run.Flow.OpenPanel(CarePanel.Stats);
                break;
                case "dialogue": Assert.That(run.Flow.Talk(), Is.True);
                break;
                case "disable": run.View.gameObject.SetActive(false);
                break;
            }
            run.Presenter.Tick();
            Assert.That(run.Audio.Last.IsPlaying, Is.False);
            run.Click();
            Assert.That(run.Audio.Calls.Count, Is.EqualTo(1));
        }

        // 종료 시 재생을 멈추고 이전 회차의 이벤트 구독을 해제한다.
        [Test]
        public void DisposalStopsPlaybackAndUnsubscribesTheOldRun()
        {
            using var run = new Run();
            run.Click();
            run.Presenter.Dispose();
            Assert.That(run.Audio.Last.IsPlaying, Is.False);
            run.Time = 1f;
            run.Click();
            Assert.That(run.Audio.Calls.Count, Is.EqualTo(1));
        }

        private static void Set(object target, string field, object value)
            => target.GetType().GetField(field, BindingFlags.Instance | BindingFlags.NonPublic).SetValue(target, value);
    }
}
