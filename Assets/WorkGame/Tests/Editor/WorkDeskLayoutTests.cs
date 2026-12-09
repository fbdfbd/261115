using System;
using NUnit.Framework;

namespace WorkGame.Tests
{
    public sealed class WorkDeskLayoutTests
    {
        // 요청한 표시 수량만큼 수용량과 배치 위치를 만든다.
        [Test]
        public void RequestedCountDeterminesCapacityAndSpotCount()
        {
            var layout = WorkDeskLayout.Create(500, 300, 100, 100, 8, 1, gap: 0, jitter: 0, maxAngle: 0);
            Assert.That(layout.Capacity, Is.EqualTo(8));
            Assert.That(layout.Spots.Count, Is.EqualTo(8));
        }

        // 종이가 영역보다 커도 표시하고 중심을 배치 가능한 범위에 둔다.
        [TestCase(90, 300)]
        [TestCase(300, 90)]
        public void PaperLargerThanTheDeskKeepsCentersWithinAvailableRange(float width, float height)
        {
            var layout = WorkDeskLayout.Create(width, height, 100, 100, 10, 1, gap: 0, jitter: 0, maxAngle: 0);
            Assert.That(layout.Spots.Count, Is.EqualTo(10));

            float rangeX = Math.Max(0, (width - 100) / 2);
            float rangeY = Math.Max(0, (height - 100) / 2);
            foreach (var spot in layout.Spots)
            {
                Assert.That(Math.Abs(spot.X), Is.LessThanOrEqualTo(rangeX));
                Assert.That(Math.Abs(spot.Y), Is.LessThanOrEqualTo(rangeY));
            }
        }

        // 크기나 수량이 양수가 아니면 배치하지 않는다.
        [TestCase(0, 300, 100, 100, 10)]
        [TestCase(300, 0, 100, 100, 10)]
        [TestCase(-1, 300, 100, 100, 10)]
        [TestCase(300, 300, 0, 100, 10)]
        [TestCase(300, 300, 100, 0, 10)]
        [TestCase(300, 300, 100, 100, 0)]
        public void NonPositiveDimensionsOrCountProduceNoSpots(
            float width, float height, float paperWidth, float paperHeight, int count)
        {
            var layout = WorkDeskLayout.Create(width, height, paperWidth, paperHeight, count, 1);

            Assert.That(layout.Capacity, Is.Zero);
            Assert.That(layout.Spots, Is.Empty);
        }

        // 겹침 허용 배치는 수량을 유지하고 중심 좌표와 회전 범위를 지킨다.
        [Test]
        public void OverlappingLayoutPreservesCountAndBoundsCentersAndAngles()
        {
            const float width = 1200, height = 800, paperWidth = 120, paperHeight = 160;
            const int count = 50;
            const float maxAngle = 8;
            for (int seed = 0; seed < 20; seed++)
            {
                var layout = WorkDeskLayout.Create(width, height, paperWidth, paperHeight, count, seed,
                    gap: 12, jitter: 8, maxAngle: maxAngle, overlap: 0.132f);

                Assert.That(layout.Spots.Count, Is.EqualTo(count), $"Seed: {seed}");
                foreach (var spot in layout.Spots)
                {
                    Assert.That(Math.Abs(spot.X), Is.LessThanOrEqualTo((width - paperWidth) / 2));
                    Assert.That(Math.Abs(spot.Y), Is.LessThanOrEqualTo((height - paperHeight) / 2));
                    Assert.That(Math.Abs(spot.Angle), Is.LessThanOrEqualTo(maxAngle));
                }
            }
        }

        // 같은 시드는 같은 수량·위치·회전을 재현한다.
        [Test]
        public void SameSeedKeepsPositionsRepeatable()
        {
            var first = WorkDeskLayout.Create(1000, 700, 100, 140, 10, 123);
            var second = WorkDeskLayout.Create(1000, 700, 100, 140, 10, 123);

            Assert.That(first.Spots.Count, Is.EqualTo(10));
            Assert.That(second.Spots.Count, Is.EqualTo(first.Spots.Count));
            for (int i = 0; i < first.Spots.Count; i++)
            {
                Assert.That(first.Spots[i].X, Is.EqualTo(second.Spots[i].X));
                Assert.That(first.Spots[i].Y, Is.EqualTo(second.Spots[i].Y));
                Assert.That(first.Spots[i].Angle, Is.EqualTo(second.Spots[i].Angle));
            }
        }
    }
}
