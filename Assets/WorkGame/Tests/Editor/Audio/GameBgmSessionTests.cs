using NUnit.Framework;

namespace WorkGame.Tests
{
    public sealed class GameBgmSessionTests
    {
        // 이벤트 종료 시 최초 음악이 아닌 최신 기본 음악으로 돌아간다.
        [Test]
        public void OverrideReturnsToLatestBaseRatherThanOriginalBase()
        {
            using var session = new GameBgmSession();
            var monthOne = new GameBgmTrack();
            var monthTwo = new GameBgmTrack();
            var eventTrack = new GameBgmTrack();
            session.SetBaseTrack(monthOne);
            var handle = session.RequestOverride(eventTrack);
            session.SetBaseTrack(monthTwo);
            Assert.That(session.CurrentTrack, Is.SameAs(eventTrack));
            handle.Dispose();
            Assert.That(session.CurrentTrack, Is.SameAs(monthTwo));
        }

        // 이전 이벤트 해제는 더 최근 이벤트의 음악을 취소하지 않는다.
        [Test]
        public void ReleasingOlderOverrideDoesNotCancelNewerEvent()
        {
            using var session = new GameBgmSession();
            var basis = new GameBgmTrack();
            var latest = new GameBgmTrack();
            session.SetBaseTrack(basis);
            var first = session.RequestOverride(new GameBgmTrack());
            var second = session.RequestOverride(latest);
            first.Dispose();
            Assert.That(session.CurrentTrack, Is.SameAs(latest));
            second.Dispose();
            Assert.That(session.CurrentTrack, Is.SameAs(basis));
        }

        // 최신 이벤트 해제 시 아직 유효한 이전 이벤트 음악으로 돌아간다.
        [Test]
        public void ReleasingLatestOverrideRestoresStillActiveOlderEvent()
        {
            using var session = new GameBgmSession();
            var earlier = new GameBgmTrack();
            using var first = session.RequestOverride(earlier);
            var second = session.RequestOverride(new GameBgmTrack());
            second.Dispose();
            Assert.That(session.CurrentTrack, Is.SameAs(earlier));
        }

        // 종료된 씬은 새 씬의 음악을 요청하거나 해제할 수 없다.
        [Test]
        public void DisposedSceneCannotSendRequestsOrReleaseIntoNewScene()
        {
            var oldScene = new GameBgmSession();
            var oldEvent = oldScene.RequestOverride(new GameBgmTrack());
            oldScene.Dispose();
            using var newScene = new GameBgmSession();
            var title = new GameBgmTrack();
            newScene.SetBaseTrack(title);
            int staleNotifications = 0;
            oldScene.Changed += _ => staleNotifications++;
            oldEvent.Dispose();
            oldScene.SetBaseTrack(new GameBgmTrack());
            oldScene.RequestOverride(new GameBgmTrack()).Dispose();
            oldScene.Dispose();
            Assert.That(oldScene.CurrentTrack, Is.Null);
            Assert.That(newScene.CurrentTrack, Is.SameAs(title));
            Assert.That(staleNotifications, Is.Zero);
        }

        // 같은 음악 핸들을 여러 번 해제해도 안전하다.
        [Test]
        public void OverrideHandleCanBeReleasedMoreThanOnce()
        {
            using var session = new GameBgmSession();
            var handle = session.RequestOverride(new GameBgmTrack());
            int notifications = 0;
            session.Changed += _ => notifications++;
            handle.Dispose();
            handle.Dispose();
            Assert.That(notifications, Is.EqualTo(1));
        }

        // 빈 이벤트 클립은 기본 음악을 일시적으로 무음 처리한다.
        [Test]
        public void NullOverrideTemporarilySilencesBaseTrack()
        {
            using var session = new GameBgmSession();
            var basis = new GameBgmTrack();
            session.SetBaseTrack(basis);
            var handle = session.RequestOverride(null);
            Assert.That(session.CurrentTrack, Is.Null);
            handle.Dispose();
            Assert.That(session.CurrentTrack, Is.SameAs(basis));
        }

        // 같은 기본 음악을 다시 지정해도 재생 알림을 중복 보내지 않는다.
        [Test]
        public void SameBaseTrackDoesNotRepeatedlyNotifyPlayback()
        {
            using var session = new GameBgmSession();
            var basis = new GameBgmTrack();
            int notifications = 0;
            session.Changed += _ => notifications++;
            session.SetBaseTrack(basis);
            session.SetBaseTrack(basis);
            Assert.That(notifications, Is.EqualTo(1));
        }
    }
}
