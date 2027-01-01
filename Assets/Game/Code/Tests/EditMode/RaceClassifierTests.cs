using System.Collections.Generic;
using F1Game.Race.Rules;
using NUnit.Framework;

namespace F1Game.Tests
{
    public class RaceClassifierTests
    {
        class Entry
        {
            public string Name;
            public float TotalTime;
            public float Penalty;
            public int Position;
        }

        static void Classify(List<Entry> entries)
        {
            RaceClassifier.AssignFinishingOrder(
                entries,
                e => e.TotalTime,
                e => e.Penalty,
                (e, p) => e.Position = p);
        }

        [Test]
        public void PenaltySecondsReorderCloseFinishers()
        {
            var entries = new List<Entry>
            {
                new Entry { Name = "winner-on-road", TotalTime = 5400f, Penalty = 5f },
                new Entry { Name = "second-on-road", TotalTime = 5402f, Penalty = 0f },
            };

            Classify(entries);

            Assert.AreEqual("second-on-road", entries[0].Name);
            Assert.AreEqual(1, entries[0].Position);
            Assert.AreEqual(2, entries.Find(e => e.Name == "winner-on-road").Position);
        }

        [Test]
        public void PenaltyThatDoesNotCloseTheGapKeepsOrder()
        {
            var entries = new List<Entry>
            {
                new Entry { Name = "leader", TotalTime = 5400f, Penalty = 5f },
                new Entry { Name = "chaser", TotalTime = 5410f, Penalty = 0f },
            };

            Classify(entries);
            Assert.AreEqual("leader", entries[0].Name);
        }

        [Test]
        public void DistancePrecedesTimeAndDsqIsLast()
        {
            Assert.Less(RaceClassifier.CompareResult(false, 5, false, 480, false, 4, false, 410), 0);
            Assert.Greater(RaceClassifier.CompareResult(false, 5, false, 420, false, 5, false, 418), 0);
            Assert.Greater(RaceClassifier.CompareResult(false, 4, true, 310, false, 4, false, 405), 0);
            Assert.Less(RaceClassifier.CompareResult(false, 4, true, 330, false, 1, true, 90), 0);
            Assert.Greater(RaceClassifier.CompareResult(true, 5, false, 380, false, 3, true, 290), 0);
        }

        [TestCase(4, .96f, 0f, 5)]
        [TestCase(3, .96f, 0f, 4)]
        [TestCase(2, .01f, 0f, 3)]
        [TestCase(2, .40f, 2.60f, 5)]
        [TestCase(1, .30f, 2.60f, 4)]
        public void ProjectOnlyToTheFirstCrossingAtOrAfterTheFlag(int laps, float fraction, float toFlag, int expected)
        {
            Assert.AreEqual(expected, RaceClassifier.ProjectedLaps(laps, fraction, 5, toFlag));
        }

        [Test]
        public void UnfinishedEstimateIsMonotonicWithRaceDistance()
        {
            // The lapped-car bug this logic fixed: more progress must always mean
            // a strictly smaller estimated total time.
            float furtherAlong = RaceClassifier.EstimateUnfinishedTotalTime(5400f, 50, 49.9f, 5000f);
            float lessFarAlong = RaceClassifier.EstimateUnfinishedTotalTime(5400f, 50, 49.1f, 5000f);
            float lappedCar = RaceClassifier.EstimateUnfinishedTotalTime(5400f, 50, 48.95f, 5000f);

            Assert.Less(furtherAlong, lessFarAlong);
            Assert.Less(lessFarAlong, lappedCar);
        }

        [Test]
        public void NominalLapNeverDropsBelowFloor()
        {
            Assert.AreEqual(72f, RaceClassifier.NominalLapSeconds(1000f));
            Assert.AreEqual(125f, RaceClassifier.NominalLapSeconds(7000f), 0.001f);
        }

        [Test]
        public void CompletedRaceDistanceEstimatesNoExtraTime()
        {
            float estimate = RaceClassifier.EstimateUnfinishedTotalTime(5400f, 50, 50f, 5000f);
            Assert.AreEqual(5400f, estimate);
        }
    }
}
