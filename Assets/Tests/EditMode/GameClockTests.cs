using System.Collections.Generic;
using CreatureGame.Core;
using NUnit.Framework;

namespace CreatureGame.Tests
{
    public class GameClockTests
    {
        [Test]
        public void Tick_ConvertsRealSecondsToGameHours()
        {
            var clock = new GameClock(realSecondsPerGameDay: 240f, day: 1, hour: 6f);

            clock.Tick(10f); // 240s per day => 10s per hour

            Assert.AreEqual(7f, clock.Hour, 1e-4f);
        }

        [Test]
        public void Tick_DoesNothingWhilePaused_ButAdvanceHoursStillWorks()
        {
            var clock = new GameClock(240f, 1, 6f);
            clock.Pause();

            clock.Tick(100f);
            Assert.AreEqual(6f, clock.Hour);

            clock.AdvanceHours(2f);
            Assert.AreEqual(8f, clock.Hour, 1e-4f);
        }

        [Test]
        public void AdvanceHours_FiresEveryHourAndDayBoundaryInOrder()
        {
            var clock = new GameClock(240f, day: 1, hour: 22.5f);
            var log = new List<string>();
            clock.HourChanged += h => log.Add($"h{h}");
            clock.DayStarted += d => log.Add($"d{d}");

            clock.AdvanceHours(3f); // 22.5 -> 1.5 next day

            CollectionAssert.AreEqual(new[] { "h23", "d2", "h0", "h1" }, log);
            Assert.AreEqual(2, clock.Day);
            Assert.AreEqual(1.5f, clock.Hour, 1e-4f);
        }

        [Test]
        public void AdvanceHours_MultipleDays()
        {
            var clock = new GameClock(240f, day: 1, hour: 6f);
            var days = new List<int>();
            clock.DayStarted += days.Add;

            clock.AdvanceHours(72f);

            CollectionAssert.AreEqual(new[] { 2, 3, 4 }, days);
            Assert.AreEqual(4, clock.Day);
            Assert.AreEqual(6f, clock.Hour, 1e-4f);
        }

        [Test]
        public void AdvanceTo_GoesToNextOccurrenceOfHour()
        {
            var clock = new GameClock(240f, day: 3, hour: 21f);
            float advanced = 0f;
            clock.Advanced += h => advanced = h;

            clock.AdvanceTo(6f); // sleep until morning

            Assert.AreEqual(4, clock.Day);
            Assert.AreEqual(6f, clock.Hour, 1e-4f);
            Assert.AreEqual(9f, advanced, 1e-4f);
        }
    }
}
