#region Copyright Notice
// ============================================================================
// Copyright (C) 2026 The Stars-Nova Project
//
// This file is part of Stars! Nova.
// See <http://sourceforge.net/projects/stars-nova/>.
//
// This program is free software; you can redistribute it and/or modify
// it under the terms of the GNU General Public License version 2 as
// published by the Free Software Foundation.
//
// This program is distributed in the hope that it will be useful,
// but WITHOUT ANY WARRANTY; without even the implied warranty of
// MERCHANTABILITY or FITNESS FOR A PARTICULAR PURPOSE.  See the
// GNU General Public License for more details.
//
// You should have received a copy of the GNU General Public License
// along with this program.  If not, see <http://www.gnu.org/licenses/>
// ===========================================================================
#endregion

namespace Nova.Tests.UnitTests
{
    using System;
    using System.Linq;
    using System.Xml;

    using Nova.Common;
    using Nova.Common.Components;
    using Nova.Server;
    using Nova.Server.TurnSteps;

    using NUnit.Framework;

    /// <summary>
    /// A new tech level uses up what it cost, and no field goes past level 26.
    /// </summary>
    /// <remarks>
    /// Nova used to compare everything ever spent on a field with the price of its next level,
    /// and took nothing away. Once the prices were corrected (66dac3f) they level out at high
    /// tech, so one turn of a copy of Matthew's game, year 2232, took the AIs from Energy 16
    /// to between 7,000 and 8,400.
    /// </remarks>
    [TestFixture]
    public class ResearchSpendingTest
    {
        private const ushort Me = 1;
        private const TechLevel.ResearchField Bio = TechLevel.ResearchField.Biotechnology;
        private const TechLevel.ResearchField Energy = TechLevel.ResearchField.Energy;
        private const TechLevel.ResearchField Weapons = TechLevel.ResearchField.Weapons;

        private ServerData server;
        private EmpireData me;
        private Star mars;

        [SetUp]
        public void Init()
        {
            me = new EmpireData();
            me.Id = Me;
            me.Race.ResearchCosts = new TechLevel(100);
            me.Race.ColonistsPerResource = 1000;
            me.ResearchBudget = 100;
            me.ResearchTopics[Energy] = 1;

            server = new SimpleServerData();
            server.AllEmpires.Add(me.Id, me);

            mars = new Star();
            mars.Name = "Mars";
            mars.Owner = Me;
            mars.ThisRace = me.Race;
            mars.Colonists = 100000;
            mars.MineralConcentration.Ironium = 50;
            mars.MineralConcentration.Boranium = 50;
            mars.MineralConcentration.Germanium = 50;
            mars.ResourcesOnHand = new Resources(100, 100, 100, 0);
            server.AllStars.Add(mars.Key, mars);
        }

        [Test]
        public void ALevelUsesUpWhatItCost()
        {
            me.ResearchLevels = new TechLevel(10);
            int cost = Research.Cost(Energy, me.Race, me.ResearchLevels, 11);
            me.ResearchResources[Energy] = cost - 1;

            int spent = AYear();

            Assert.AreEqual(11, me.ResearchLevels[Energy]);
            Assert.AreEqual(spent - 1, me.ResearchResources[Energy], "only the rest counts towards level 12");
        }

        [Test]
        public void ShortOfTheCostNothingIsUsedUp()
        {
            me.ResearchLevels = new TechLevel(10);
            me.ResearchResources[Energy] = 1000;

            int spent = AYear();

            Assert.AreEqual(10, me.ResearchLevels[Energy]);
            Assert.AreEqual(1000 + spent, me.ResearchResources[Energy]);
        }

        /// <summary>
        /// Two levels in a year cost the price of both, the second with one more level's
        /// surcharge.
        /// </summary>
        [Test]
        public void TwoLevelsInAYearCostBoth()
        {
            me.ResearchLevels = new TechLevel(10);
            int both = (6100 + 600) + (9870 + 610);
            me.ResearchResources[Energy] = both;

            int spent = AYear();

            Assert.AreEqual(12, me.ResearchLevels[Energy]);
            Assert.AreEqual(spent, me.ResearchResources[Energy]);
        }

        [Test]
        public void LeftoverResourcesFollowTheSameRule()
        {
            me.ResearchBudget = 0;
            me.ResearchLevels = new TechLevel(10);
            me.ResearchResources[Energy] = Research.Cost(Energy, me.Race, me.ResearchLevels, 11);

            int spent = AYear();

            Assert.AreEqual(11, me.ResearchLevels[Energy]);
            Assert.AreEqual(spent, me.ResearchResources[Energy]);
        }

        [Test]
        public void AFieldStopsAtLevel26AndTheRestGoesToTheLowest()
        {
            me.ResearchLevels = new TechLevel(20);
            me.ResearchLevels[Energy] = 25;
            me.ResearchLevels[Weapons] = 12;
            me.ResearchResources[Energy] = Research.Cost(Energy, me.Race, me.ResearchLevels, 26) + 500;
            me.ResearchResources[Weapons] = 40;

            int spent = AYear();

            Assert.AreEqual(26, me.ResearchLevels[Energy]);
            Assert.AreEqual(0, me.ResearchResources[Energy]);
            Assert.AreEqual(12, me.ResearchLevels[Weapons]);
            Assert.AreEqual(540 + spent, me.ResearchResources[Weapons]);

            Message told = server.AllMessages.Single(m => m.Type == "ResearchComplete");
            Assert.AreEqual((int)Me, (int)told.Audience);
            StringAssert.StartsWith("Energy research is complete.", told.Text);
            StringAssert.Contains("Weapons", told.Text);
        }

        [Test]
        public void ResearchChosenForACompleteFieldGoesToTheLowest()
        {
            me.ResearchLevels = new TechLevel(20);
            me.ResearchLevels[Energy] = 26;
            me.ResearchLevels[Bio] = 12;

            int spent = AYear();

            Assert.AreEqual(26, me.ResearchLevels[Energy]);
            Assert.AreEqual(0, me.ResearchResources[Energy]);
            Assert.AreEqual(spent, me.ResearchResources[Bio]);
        }

        [Test]
        public void WithEveryFieldCompleteNothingHappens()
        {
            me.ResearchLevels = new TechLevel(26);

            AYear();

            foreach (int level in me.ResearchLevels)
            {
                Assert.AreEqual(26, level);
            }
            foreach (int spent in me.ResearchResources)
            {
                Assert.AreEqual(0, spent);
            }
            Assert.IsFalse(server.AllMessages.Any(m => m.Type == "TechAdvance" || m.Type == "ResearchComplete"));
        }

        [Test]
        public void TheLastLevelOfAllEndsResearch()
        {
            me.ResearchLevels = new TechLevel(26);
            me.ResearchLevels[Energy] = 25;
            me.ResearchResources[Energy] = 1000000;

            AYear();

            Assert.AreEqual(26, me.ResearchLevels[Energy]);
            StringAssert.Contains("all there is to know", server.AllMessages.Single(m => m.Type == "ResearchComplete").Text);
        }

        /// <summary>
        /// The game that ran away: everything ever spent on Energy, as an old save holds it.
        /// </summary>
        [Test]
        public void AnOldGamesTotalKeepsOnlyWhatWasSpentSinceTheLastLevel()
        {
            // Matthew's empire, year 2232.
            me.ResearchLevels = new TechLevel(14, 15, 16, 13, 14, 15);
            me.ResearchResources = new TechLevel(42776, 77778, 117708, 40815, 48073, 77274);

            EmpireData loaded = new EmpireData(OldSave(me));

            // Energy 16 used to cost 109,460, and 870 for the 87 levels held.
            Assert.AreEqual(117708 - 110330, loaded.ResearchResources[Energy]);
            Assert.AreEqual(48073 - 42680, loaded.ResearchResources[Weapons]);
            Assert.AreEqual(42776 - 42680, loaded.ResearchResources[Bio]);
        }

        [Test]
        public void AnOldGamePlaysOnWithoutRunningAway()
        {
            // An AI in the same game.
            me.ResearchLevels = new TechLevel(6, 5, 16, 7, 12, 12);
            me.ResearchResources = new TechLevel(1293, 945, 166312, 2035, 17562, 19914);

            me = new EmpireData(OldSave(me));
            server.AllEmpires[Me] = me;
            me.Race.ColonistsPerResource = 1000;
            mars.ThisRace = me.Race;
            AYear();

            // It had spent 56,272 since level 16, and 17 costs 32,450.
            Assert.AreEqual(17, me.ResearchLevels[Energy]);
        }

        /// <summary>
        /// The race's cost applied to the old prices too, and a field that started ahead (or
        /// got its level cheaper than today's surcharge) has nothing over.
        /// </summary>
        [TestCase(50, 3, 1000, 1000 - 120)]
        [TestCase(100, 3, 1000, 1000 - 240)]
        [TestCase(175, 3, 1000, 1000 - 420)]
        [TestCase(100, 3, 0, 0)]
        [TestCase(100, 3, 239, 0)]
        [TestCase(100, 0, 70, 70)]
        [TestCase(100, 1, 100, 100 - 90)]
        [TestCase(100, 26, 90000000, 0)]
        public void OldTotalsConvertAtTheOldPrices(int raceCost, int level, int total, int expected)
        {
            // Level 3 was the 8th of the series, 21: so 210, and 30 for the three levels held.
            me.Race.ResearchCosts[Energy] = raceCost;
            me.ResearchLevels[Energy] = level;

            Assert.AreEqual(expected, Research.SpentSinceLastLevel(Energy, me.Race, me.ResearchLevels, total));
        }

        [Test]
        public void ASavedGameIsConvertedOnlyOnce()
        {
            me.ResearchLevels = new TechLevel(14, 15, 16, 13, 14, 15);
            me.ResearchResources = new TechLevel(96, 9258, 7378, 14105, 5393, 8754);

            EmpireData loaded = new EmpireData(me.ToXml(new XmlDocument()));

            foreach (TechLevel.ResearchField field in Enum.GetValues(typeof(TechLevel.ResearchField)))
            {
                Assert.AreEqual(me.ResearchResources[field], loaded.ResearchResources[field], field.ToString());
            }
        }

        /// <summary>
        /// What the research window shows. It used to take the field's level off as well.
        /// </summary>
        [Test]
        public void RemainingIsTheNextLevelsCostLessWhatWasSpent()
        {
            me.ResearchLevels = new TechLevel(14, 15, 16, 13, 14, 15);
            me.ResearchResources[Energy] = 7378;

            Assert.AreEqual((31870 + 870) - 7378, Research.Remaining(Energy, me));

            me.ResearchLevels[Energy] = 26;
            Assert.AreEqual(0, Research.Remaining(Energy, me));
        }

        /// <summary>
        /// Update the planets, and return what this one put into research.
        /// </summary>
        private int AYear()
        {
            int resources = mars.GetResourceRate();
            Assert.Greater(resources, 1);
            new StarUpdateStep().Process(server);
            return resources;
        }

        /// <summary>
        /// The empire as games were saved before a level used up what it cost.
        /// </summary>
        private static XmlNode OldSave(EmpireData empire)
        {
            XmlDocument document = new XmlDocument();
            XmlElement saved = empire.ToXml(document);
            XmlNode research = saved.SelectSingleNode("Research");
            research.RemoveChild(research.SelectSingleNode("SpentTowardsNextLevel"));
            research.AppendChild(empire.ResearchResources.ToXml(document, "SpentResources"));
            return saved;
        }
    }
}
