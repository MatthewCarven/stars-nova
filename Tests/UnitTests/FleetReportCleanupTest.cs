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
    using System.Collections.Generic;
    using System.Xml;

    using Nova.Common;
    using Nova.Common.Commands;
    using Nova.Common.Components;
    using Nova.Common.DataStructures;
    using Nova.Common.Waypoints;
    using Nova.Server;
    using Nova.Server.TurnSteps;

    using NUnit.Framework;

    /// <summary>
    /// When a fleet goes, every empire's report of it goes too, and another empire's report
    /// is what that empire saw, not a window on the fleet.
    /// </summary>
    /// <remarks>
    /// Matthew's game, 2226: the console showed "EmpireData.ToXml(): Fleet New Fleet #85
    /// contains no ships." New Fleet #85 was his colony ship. An AI had seen it in 2221, and
    /// its report held the fleet's own Composition, not a copy. In 2226 the ship colonised
    /// Hill. The turn emptied the fleet and removed it from Matthew's empire, but RemoveFleet
    /// clears only the owner's report. The AI's report stayed in the console's memory with no
    /// ships, and each save skipped it with that dialog. The save files never held it.
    /// </remarks>
    [TestFixture]
    public class FleetReportCleanupTest
    {
        private const ushort Me = 1;
        private const ushort Ai = 2;
        private const int ThisYear = 2225;
        private const long ColonyShipKey = 0x100000001;
        private const long FreighterKey = 0x100000002;
        private const long ScoutKey = 0x200000001;

        // Matthew's colony ship colonised Hill, at (811, 1135).
        private static readonly NovaPoint HillAt = new NovaPoint(811, 1135);

        private ServerData server;
        private EmpireData mine;
        private EmpireData ai;
        private Star hill;

        [SetUp]
        public void SetUp()
        {
            server = new SimpleServerData();
            server.TurnYear = ThisYear;

            mine = AnEmpire(Me);
            ai = AnEmpire(Ai);
            server.AllEmpires.Add(Me, mine);
            server.AllEmpires.Add(Ai, ai);
            mine.EmpireReports.Add(Ai, new EmpireIntel(ai));
            ai.EmpireReports.Add(Me, new EmpireIntel(mine));

            hill = new Star();
            hill.Name = "Hill";
            hill.Position = new NovaPoint(HillAt);
            hill.Owner = Global.Nobody;

            // Once it's colonised, the planet update mines it, and mining divides by these.
            hill.MineralConcentration.Ironium = 50;
            hill.MineralConcentration.Boranium = 50;
            hill.MineralConcentration.Germanium = 50;
            server.AllStars.Add(hill.Key, hill);
            mine.StarReports.Add(hill.Name, new StarIntel(hill, ScanLevel.None, 0));
            ai.StarReports.Add(hill.Name, new StarIntel(hill, ScanLevel.None, 0));

            mine.Designs.Add(ColonyShipKey, ADesign(Me, ColonyShipKey, "Colony Ship", colonyModule: true));
            mine.Designs.Add(FreighterKey, ADesign(Me, FreighterKey, "Freighter", colonyModule: false));
            ai.Designs.Add(ScoutKey, ADesign(Ai, ScoutKey, "Scout", colonyModule: false));

            // An AI ship at Hill sees everything there, scanner or not (it is 0 ly away).
            AFleet(ai, "Watcher", 1, ScoutKey, 1);
        }

        /// <summary>
        /// Matthew's case, over two whole turns: the AI sees the colony ship, then the ship
        /// colonises Hill. The AI's report goes with it, and the AI's data saves without the
        /// "contains no ships" dialog (which throws under test).
        /// </summary>
        [Test]
        public void TheAiForgetsAColonyShipThatHasColonised()
        {
            Fleet colonists = AFleet(mine, "New Fleet #85", 85, ColonyShipKey, 1);
            colonists.InOrbit = hill;
            colonists.Cargo.ColonistsInKilotons = 25;

            new OrdersTurnGenerator(server).Generate();
            Assert.IsTrue(ai.FleetReports.ContainsKey(colonists.Key), "the AI sees the colony ship");

            colonists.Waypoints[0].Task = new ColoniseTask();
            new OrdersTurnGenerator(server).Generate();

            Assert.AreEqual((int)Me, (int)hill.Owner, "the ship colonised Hill");
            Assert.IsFalse(mine.OwnedFleets.ContainsKey(colonists.Key), "the colony ship is used up");
            Assert.IsFalse(ai.FleetReports.ContainsKey(colonists.Key), "the AI's report of it went too");
            Assert.DoesNotThrow(() => ai.ToXml(new XmlDocument()), "the AI's data saves without a dialog");
        }

        /// <summary>
        /// The same for a merge ordered from the Merge dialog, which the server applies as it
        /// reads the orders, before the turn's first cleanup.
        /// </summary>
        [Test]
        public void TheAiForgetsAFleetMergedAway()
        {
            Fleet kept = AFleet(mine, "Freighters", 84, FreighterKey, 1);
            Fleet merged = AFleet(mine, "New Fleet #85", 85, FreighterKey, 1);

            new OrdersTurnGenerator(server).Generate();
            Assert.IsTrue(ai.FleetReports.ContainsKey(merged.Key), "the AI sees both fleets");

            Stack<ICommand> orders = new Stack<ICommand>();
            orders.Push(MergeAll(kept, merged));
            server.AllCommands[Me] = orders;
            new OrdersTurnGenerator(server).Generate();

            Assert.AreEqual(2, kept.Composition[FreighterKey].Quantity, "the merge happened");
            Assert.IsFalse(mine.OwnedFleets.ContainsKey(merged.Key), "the emptied fleet is gone");
            Assert.IsFalse(ai.FleetReports.ContainsKey(merged.Key), "the AI's report of it went too");
            Assert.AreEqual(2, ai.FleetReports[kept.Key].Count, "the AI sees the merged fleet");
            Assert.DoesNotThrow(() => ai.ToXml(new XmlDocument()), "the AI's data saves without a dialog");
        }

        /// <summary>
        /// Every way a fleet goes, then the cleanup each turn runs: the AI's report of it goes,
        /// and its reports of fleets still there stay.
        /// </summary>
        [TestCase("colonised or scrapped")]
        [TestCase("hit by mines")]
        [TestCase("merged away")]
        [TestCase("lost with its design")]
        [TestCase("destroyed in a battle the AI wasn't in")]
        public void AnotherEmpiresReportGoesWithTheFleet(string how)
        {
            Fleet doomed = AFleet(mine, "New Fleet #85", 85, ColonyShipKey, 1);
            Fleet other = AFleet(mine, "Freighters", 84, FreighterKey, 1);
            new ScanStep().Process(server);
            Assert.IsTrue(ai.FleetReports.ContainsKey(doomed.Key), "the AI sees the fleet");

            switch (how)
            {
                case "colonised or scrapped":
                    // As ColoniseTask and ScrapTask do.
                    doomed.Composition.Clear();
                    break;

                case "hit by mines":
                    // As CheckForMinefields does with each stack it destroys.
                    doomed.Composition.Remove(ColonyShipKey);
                    break;

                case "merged away":
                    SplitMergeCommand merge = MergeAll(other, doomed);
                    Assert.IsTrue(merge.IsValid(mine), "a valid merge");
                    merge.ApplyToState(mine);
                    break;

                case "lost with its design":
                    new DesignCommand(CommandMode.Delete, ColonyShipKey).ApplyToState(mine);
                    break;

                case "destroyed in a battle the AI wasn't in":
                    // As BattleEngine.DestroyStack does: the owner's fleet and report go
                    // (and the attacker's report), at once.
                    doomed.Composition.Remove(ColonyShipKey);
                    mine.OwnedFleets.Remove(doomed.Key);
                    mine.FleetReports.Remove(doomed.Key);
                    break;
            }

            server.CleanupFleets();

            Assert.IsFalse(mine.OwnedFleets.ContainsKey(doomed.Key), "the fleet is gone");
            Assert.IsFalse(ai.FleetReports.ContainsKey(doomed.Key), "the AI's report of it went too");
            Assert.IsTrue(ai.FleetReports.ContainsKey(other.Key), "the AI's report of a fleet still there stays");
            Assert.IsTrue(mine.FleetReports.ContainsKey(other.Key), "the owner's report of it stays");
            Assert.IsTrue(ai.FleetReports.ContainsKey(Key(Ai, 1)), "the AI's report of its own fleet stays");
            Assert.DoesNotThrow(() => ai.ToXml(new XmlDocument()), "the AI's data saves without a dialog");
        }

        /// <summary>
        /// Another empire's report keeps what it saw, as a reloaded one does. It used to hold
        /// the fleet's own Composition, so in a console left running it followed every split
        /// and loss of a fleet seen years before, and emptied when the fleet did.
        /// </summary>
        [Test]
        public void AnotherEmpiresReportKeepsWhatItSaw()
        {
            Fleet settlers = AFleet(mine, "Settlers", 85, ColonyShipKey, 3);
            new ScanStep().Process(server);

            // Two ships split off afterwards, out of the AI's sight.
            settlers.Composition[ColonyShipKey].Quantity = 1;

            Assert.AreEqual(3, ai.FleetReports[settlers.Key].Count, "the AI's report keeps the three ships it saw");
            Assert.AreEqual(1, mine.FleetReports[settlers.Key].Count, "the owner's report follows the fleet, as before");
        }

        // ---------------------------------------------------------------------

        private static long Key(ushort owner, uint id)
        {
            return ((long)owner << 32) | id;
        }

        private static EmpireData AnEmpire(ushort id)
        {
            EmpireData empire = new EmpireData();
            empire.Id = id;
            empire.TurnYear = ThisYear;
            empire.Race.Traits.SetPrimary("JOAT");

            // With no research costs (a bare test race's) every tech level is free, and the
            // research of a populated planet levels up for ever.
            foreach (TechLevel.ResearchField field in Enum.GetValues(typeof(TechLevel.ResearchField)))
            {
                empire.Race.ResearchCosts[field] = 100;
            }

            return empire;
        }

        /// <summary>
        /// A fleet of the given design at Hill, staying there.
        /// </summary>
        private Fleet AFleet(EmpireData owner, string name, uint id, long designKey, int ships)
        {
            Fleet fleet = new Fleet(name, owner.Id, id, new NovaPoint(HillAt));
            fleet.Composition.Add(designKey, new ShipToken(owner.Designs[designKey], ships));
            fleet.Waypoints.Add(new Waypoint { Position = new NovaPoint(HillAt), Destination = "Hill", Task = new NoTask() });
            owner.AddOrUpdateFleet(fleet);
            return fleet;
        }

        /// <summary>
        /// Every ship of the other fleet into the first, as the Merge dialog orders it.
        /// </summary>
        private static SplitMergeCommand MergeAll(Fleet into, Fleet other)
        {
            Dictionary<long, ShipToken> all = new Dictionary<long, ShipToken>();
            Dictionary<long, ShipToken> none = new Dictionary<long, ShipToken>();
            foreach (Fleet fleet in new[] { into, other })
            {
                foreach (ShipToken token in fleet.Composition.Values)
                {
                    ShipToken sum;
                    if (!all.TryGetValue(token.Key, out sum))
                    {
                        sum = new ShipToken(token.Design, 0, 0);
                        all.Add(token.Key, sum);
                        none.Add(token.Key, new ShipToken(token.Design, 0, 0));
                    }

                    sum.Quantity += token.Quantity;
                }
            }

            return new SplitMergeCommand(into.Key, new SplitMergeTask(all, none, other.Key));
        }

        /// <summary>
        /// 20 armor, 100 kT of cargo and 200 mg of fuel a ship; a colony ship also carries a
        /// colonisation module. Saving a design writes its icon, so it has one.
        /// </summary>
        private static ShipDesign ADesign(ushort owner, long key, string name, bool colonyModule)
        {
            Hull hull = new Hull();
            hull.Modules = new List<HullModule>();
            hull.ArmorStrength = 20;
            hull.BaseCargo = 100;
            hull.FuelCapacity = 200;

            if (colonyModule)
            {
                Component pod = new Component();
                pod.Properties.Add("Colonizer", new Colonizer());
                HullModule module = new HullModule();
                module.AllocatedComponent = pod;
                module.ComponentCount = 1;
                hull.Modules.Add(module);
            }

            ShipDesign design = new ShipDesign(key);
            design.Name = name;
            design.Owner = owner;
            design.Blueprint = new Component();
            design.Blueprint.Name = name;
            design.Blueprint.Properties.Add("Hull", hull);
            design.Icon = new ShipIcon("Frigate0000.png", null);
            design.Update();
            return design;
        }

        /// <summary>
        /// A whole turn without the files: orders come from ServerData.AllCommands.
        /// </summary>
        private class OrdersTurnGenerator : TurnGenerator
        {
            public OrdersTurnGenerator(ServerData serverState) : base(serverState)
            {
            }

            protected override void BackupTurn()
            {
            }

            protected override void ReadOrders()
            {
            }

            protected override void WriteIntel()
            {
            }

            protected override void CleanupOrders()
            {
            }
        }
    }
}
