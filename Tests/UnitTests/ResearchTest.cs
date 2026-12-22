using NUnit.Framework;

using Nova.Common;
using Nova.Common.RaceDefinition;

namespace Nova.Tests.UnitTests
{
    /// <summary>
    /// Regression tests for Research.Cost, which must faithfully match the original
    /// Stars! GetTechLevelCost / rglTechCost[] table.
    /// </summary>
    [TestFixture]
    public class ResearchTest
    {
        private Race race;

        [SetUp]
        public void Init()
        {
            race = new Race();
            // All fields at normal cost.
            race.ResearchCosts = new TechLevel(100);
        }

        [Test]
        public void BaseCostFollowsOriginalTable()
        {
            TechLevel none = new TechLevel(0); // no levels achieved anywhere

            Assert.AreEqual(50,    Research.Cost(TechLevel.ResearchField.Energy, race, none, 1));
            Assert.AreEqual(80,    Research.Cost(TechLevel.ResearchField.Energy, race, none, 2));
            Assert.AreEqual(130,   Research.Cost(TechLevel.ResearchField.Energy, race, none, 3));
            Assert.AreEqual(9870,  Research.Cost(TechLevel.ResearchField.Energy, race, none, 12));

            // The series levels out above level 12 (no longer pure Fibonacci).
            Assert.AreEqual(13850, Research.Cost(TechLevel.ResearchField.Energy, race, none, 13));
            Assert.AreEqual(18040, Research.Cost(TechLevel.ResearchField.Energy, race, none, 14));
            Assert.AreEqual(84700, Research.Cost(TechLevel.ResearchField.Energy, race, none, 26));
        }

        [Test]
        public void SurchargeIsTenPerLevelAcrossAllFields()
        {
            // 18 levels achieved in total -> +180 resources.
            TechLevel levels = new TechLevel(3, 3, 3, 3, 3, 3);
            Assert.AreEqual(130 + 180, Research.Cost(TechLevel.ResearchField.Energy, race, levels, 3));
        }

        [Test]
        public void CheapCostFactorHalvesTheTotal()
        {
            race.ResearchCosts[TechLevel.ResearchField.Energy] = 50;
            Assert.AreEqual(50 / 2, Research.Cost(TechLevel.ResearchField.Energy, race, new TechLevel(0), 1));
        }

        [Test]
        public void ExpensiveCostFactorMatchesOriginalIntegerRounding()
        {
            // Level 4 base (210) + 18 techs (surcharge 180) = 390;
            // expensive = 390 + 390 - (390 >> 2) = 683 (as observed in the original).
            TechLevel levels = new TechLevel(3, 3, 3, 3, 3, 3);
            race.ResearchCosts[TechLevel.ResearchField.Energy] = 175;
            Assert.AreEqual(683, Research.Cost(TechLevel.ResearchField.Energy, race, levels, 4));

            // Single level, no surcharge: 50 + 50 - (50 >> 2) = 88.
            Assert.AreEqual(88, Research.Cost(TechLevel.ResearchField.Energy, race, new TechLevel(0), 1));
        }
    }
}
