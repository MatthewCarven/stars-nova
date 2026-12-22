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
    using System.IO;
    using System.Linq;
    using System.Xml;

    using Nova.Common;
    using Nova.Common.Components;
    using Nova.Common.DataStructures;
    using Nova.Common.Waypoints;
    using Nova.Server;
    using Nova.Server.TurnSteps;

    using NUnit.Framework;

    /// <summary>
    /// Armed fleets and starbases sweep other empires' minefields, by the Stars! rules (see
    /// MineSweepingStep, Minefield.Sweep and Weapon.MinesSweptPerYear). Nova had no sweeping.
    /// </summary>
    /// <remarks>
    /// The Layer empire owns the fields and the Flier empire's fleets sweep them, as in
    /// MinefieldScenario. The weapons are the game's own parts from components.xml.
    /// </remarks>
    [TestFixture]
    public class MineSweepingTest
    {
        private const ushort Layer = MinefieldScenario.Layer;
        private const ushort Flier = MinefieldScenario.Flier;
        private static readonly NovaPoint Centre = new NovaPoint(100, 100);

        private AllComponents allComponents;
        private MinefieldScenario game;
        private long nextDesignId;
        private uint nextFleetId;

        [OneTimeSetUp]
        public void LoadComponents()
        {
            allComponents = new AllComponents();
        }

        [SetUp]
        public void SetUp()
        {
            nextDesignId = 100;
            nextFleetId = 1;
            game = new MinefieldScenario();
            game.FlierEmpire.EmpireReports.Add(Layer, new EmpireIntel(game.LayerEmpire));
            game.LayerEmpire.EmpireReports.Add(Flier, new EmpireIntel(game.FlierEmpire));
            FieldOwnerIs(PlayerRelation.Enemy);
            game.AddStar("Far Away", new NovaPoint(900, 900));
        }

        // ---------------------------------------------------------------------
        // How many mines a year
        // ---------------------------------------------------------------------

        /// <summary>
        /// One weapon of power 10: a beam sweeps power x range x range, a gatling as if its
        /// range were 2 more, and a starbase's beams as if they reached 1 further. Sappers,
        /// torpedoes and missiles sweep nothing.
        /// </summary>
        [TestCase(WeaponType.standardBeam, 1, false, 10)]
        [TestCase(WeaponType.standardBeam, 3, false, 90)]
        [TestCase(WeaponType.standardBeam, 0, false, 0)]
        [TestCase(WeaponType.standardBeam, 1, true, 40)]
        [TestCase(WeaponType.standardBeam, 0, true, 10)]
        [TestCase(WeaponType.gatlingGun, 2, false, 160)]
        [TestCase(WeaponType.gatlingGun, 2, true, 250)]
        [TestCase(WeaponType.shieldSapper, 3, false, 0)]
        [TestCase(WeaponType.shieldSapper, 3, true, 0)]
        [TestCase(WeaponType.torpedo, 4, false, 0)]
        [TestCase(WeaponType.missile, 5, true, 0)]
        public void AWeaponOfPowerTen(WeaponType kind, int range, bool onStarbase, int mines)
        {
            Weapon weapon = new Weapon { Power = 10, Range = range, Group = kind };

            Assert.AreEqual(mines, weapon.MinesSweptPerYear(onStarbase));
        }

        [TestCase("Laser", 10)]              // 10 x 1 x 1
        [TestCase("X-Ray Laser", 16)]        // 16 x 1 x 1
        [TestCase("Mark IV Blaster", 264)]   // 66 x 2 x 2
        [TestCase("Heavy Blaster", 594)]     // 66 x 3 x 3
        [TestCase("Colloidal Phaser", 234)]  // 26 x 3 x 3
        [TestCase("Blackjack", 0)]           // range 0
        public void ABeamSweepsItsPowerTimesTheSquareOfItsRange(string beam, int mines)
        {
            Assert.AreEqual(mines, Ship(Slot(beam, 1)).MinesSweptPerYear);
        }

        [TestCase("Mini Gun", 208)]           // 13 x 4 x 4
        [TestCase("Gatling Gun", 496)]        // 31 x 4 x 4
        [TestCase("Big Mutha Cannon", 3264)]  // 204 x 4 x 4
        public void AGatlingSweepsAsIfItsRangeWereFour(string gatling, int mines)
        {
            Assert.AreEqual(mines, Ship(Slot(gatling, 1)).MinesSweptPerYear);
        }

        [TestCase("Alpha Torpedo")]
        [TestCase("Jihad Missile")]
        [TestCase("Pulsed Sapper")]
        public void TorpedoesMissilesAndSappersSweepNothing(string weapon)
        {
            ShipDesign design = Ship(Slot(weapon, 4));

            Assert.IsTrue(design.HasWeapons);
            Assert.AreEqual(0, design.MinesSweptPerYear);
        }

        [Test]
        public void AnUnarmedShipSweepsNothing()
        {
            Assert.AreEqual(0, Ship().MinesSweptPerYear);
        }

        /// <summary>
        /// Every beam in a slot sweeps, and every slot: three Lasers and a Gatling Gun.
        /// </summary>
        [Test]
        public void EveryBeamOnAShipSweeps()
        {
            Assert.AreEqual(30, Ship(Slot("Laser", 3)).MinesSweptPerYear);
            Assert.AreEqual(30 + 496, Ship(Slot("Laser", 3), Slot("Gatling Gun", 1)).MinesSweptPerYear);
        }

        /// <summary>
        /// Capacitors add to a beam's damage in battle, but not to the mines it sweeps.
        /// </summary>
        [Test]
        public void CapacitorsDontAddToSweeping()
        {
            Assert.AreEqual(10, Ship(Slot("Laser", 1), Slot("Flux Capacitor", 1)).MinesSweptPerYear);
        }

        [Test]
        public void AFleetSweepsForEveryShip()
        {
            Fleet fleet = Fleet(
                Centre,
                new ShipToken(Ship(Slot("Laser", 2)), 3),
                new ShipToken(Ship(Slot("Gatling Gun", 1)), 2));

            Assert.AreEqual((3 * 20) + (2 * 496), fleet.MinesSweptPerYear);
        }

        [TestCase("Laser", 40)]          // 10 x 2 x 2
        [TestCase("Gatling Gun", 775)]   // 31 x 5 x 5
        [TestCase("Blackjack", 90)]      // 90 x 1 x 1
        [TestCase("Alpha Torpedo", 0)]
        public void AStarbasesBeamsSweepAsIfTheyReachedOneSquareFurther(string weapon, int mines)
        {
            ShipDesign starbase = Starbase(Slot(weapon, 1));

            Assert.IsTrue(starbase.IsStarbase);
            Assert.AreEqual(mines, starbase.MinesSweptPerYear);
        }

        // ---------------------------------------------------------------------
        // One field, one sweeper
        // ---------------------------------------------------------------------

        /// <summary>
        /// From the centre, a sweeper rated 100 takes 100 standard or heavy mines, and a third
        /// of that, rounded down, from a speed trap.
        /// </summary>
        [TestCase(MineType.Standard, 900)]
        [TestCase(MineType.Heavy, 900)]
        [TestCase(MineType.SpeedTrap, 967)]
        public void ASweeperAtTheCentreTakesItsRate(MineType kind, int left)
        {
            Minefield field = game.AddField(Centre, 1000, kind);

            Assert.AreEqual(1000 - left, field.Sweep(Centre, 100));
            Assert.AreEqual(left, field.NumberOfMines);
        }

        [Test]
        public void ASweeperAtTheCentreCanClearTheField()
        {
            Minefield field = game.AddField(Centre, 300, MineType.Standard);

            Assert.AreEqual(300, field.Sweep(Centre, 496));
            Assert.AreEqual(0, field.NumberOfMines);
        }

        /// <summary>
        /// The field shrinks only until its edge passes the sweeper. 30 ly from the centre of a
        /// field of 2500 mines (radius 50), a huge sweep leaves 899 (a radius just under 30),
        /// and the sweeper is then outside it, so it can sweep no more from there.
        /// </summary>
        [Test]
        public void AFieldShrinksOnlyUntilItsEdgePassesTheSweeper()
        {
            Minefield field = game.AddField(Centre, 2500, MineType.Standard);
            NovaPoint sweeper = new NovaPoint(130, 100);

            Assert.AreEqual(1601, field.Sweep(sweeper, 10000));
            Assert.AreEqual(899, field.NumberOfMines);
            Assert.IsFalse(field.Contains(sweeper));
            Assert.AreEqual(0, field.Sweep(sweeper, 10000));
            Assert.AreEqual(899, field.NumberOfMines);
        }

        /// <summary>
        /// Short of that limit, a sweeper away from the centre takes its full rate.
        /// </summary>
        [Test]
        public void AwayFromTheCentreASweeperStillTakesItsRate()
        {
            Minefield field = game.AddField(Centre, 2500, MineType.Standard);

            Assert.AreEqual(100, field.Sweep(new NovaPoint(118, 124), 100)); // 30 ly away
            Assert.AreEqual(2400, field.NumberOfMines);
        }

        /// <summary>
        /// Right on the edge (20 ly out in a field of 400), one mine goes and the sweeper is
        /// outside; one more light year out, it sweeps nothing.
        /// </summary>
        [Test]
        public void OnTheEdgeASweeperTakesOneMineAndBeyondItNone()
        {
            Minefield field = game.AddField(Centre, 400, MineType.Standard);

            Assert.AreEqual(0, field.Sweep(new NovaPoint(121, 100), 100));
            Assert.AreEqual(400, field.NumberOfMines);
            Assert.AreEqual(1, field.Sweep(new NovaPoint(120, 100), 100));
            Assert.AreEqual(399, field.NumberOfMines);
        }

        // ---------------------------------------------------------------------
        // Whose fields, and the year's sweeping (MineSweepingStep)
        // ---------------------------------------------------------------------

        [Test]
        public void AnArmedFleetInAnEnemyFieldSweepsIt()
        {
            Minefield field = game.AddField(Centre, 1000, MineType.Standard);
            Fleet(Centre, Gatling());

            Sweep();

            Assert.AreEqual(504, field.NumberOfMines);
            Message sweeper = game.Server.AllMessages.Single(m => m.Audience == Flier);
            Message owner = game.Server.AllMessages.Single(m => m.Audience == Layer);
            Assert.AreEqual("Fleet Flier 1 has swept 496 mines from a standard minefield centred at 100, 100.", sweeper.Text);
            Assert.AreEqual("Fleet Flier 1 has swept 496 mines from your standard minefield centred at 100, 100, leaving 504.", owner.Text);
            foreach (Message message in game.Server.AllMessages)
            {
                Assert.AreEqual(MineSweepingStep.MessageType, message.Type);
                Assert.IsNull(message.Event);
                Assert.DoesNotThrow(() => message.ToXml(new XmlDocument()));
            }
        }

        [Test]
        public void AFieldSweptToNothingIsRemoved()
        {
            Minefield field = game.AddField(Centre, 300, MineType.Heavy);
            Fleet(Centre, Gatling());

            Sweep();

            Assert.IsFalse(game.Server.AllMinefields.ContainsKey(field.Key));
            Assert.AreEqual(
                "Fleet Flier 1 has swept 300 mines from a heavy minefield centred at 100, 100, clearing it.",
                game.Server.AllMessages.Single(m => m.Audience == Flier).Text);
            Assert.AreEqual(
                "Fleet Flier 1 has swept 300 mines from your heavy minefield centred at 100, 100, clearing it.",
                game.Server.AllMessages.Single(m => m.Audience == Layer).Text);
        }

        [Test]
        public void YourOwnFieldIsNeverSwept()
        {
            Minefield field = game.AddField(Centre, 1000, MineType.Standard, Flier);
            Fleet fleet = Fleet(Centre, Gatling());
            Attack(fleet, "Everyone");

            Sweep();

            Assert.AreEqual(1000, field.NumberOfMines);
            Assert.IsEmpty(game.Server.AllMessages);
        }

        [TestCase("Enemies")]
        [TestCase("Enemies and Neutrals")]
        [TestCase("Everyone")]
        public void AFriendsFieldIsNeverSwept(string attack)
        {
            FieldOwnerIs(PlayerRelation.Friend);
            Minefield field = game.AddField(Centre, 1000, MineType.Standard);
            Attack(Fleet(Centre, Gatling()), attack);

            Sweep();

            Assert.AreEqual(1000, field.NumberOfMines);
            Assert.IsEmpty(game.Server.AllMessages);
        }

        [TestCase("Enemies", false)]
        [TestCase("Enemies and Neutrals", true)]
        [TestCase("Everyone", true)]
        public void ANeutralsFieldIsSweptOnlyByAFleetSetToAttackNeutrals(string attack, bool swept)
        {
            FieldOwnerIs(PlayerRelation.Neutral);
            Minefield field = game.AddField(Centre, 1000, MineType.Standard);
            Attack(Fleet(Centre, Gatling()), attack);

            Sweep();

            Assert.AreEqual(swept ? 504 : 1000, field.NumberOfMines);
        }

        [TestCase("Enemies")]
        [TestCase("Enemies and Neutrals")]
        [TestCase("Everyone")]
        public void AnEnemysFieldIsSweptWhateverTheBattlePlan(string attack)
        {
            Minefield field = game.AddField(Centre, 1000, MineType.Standard);
            Attack(Fleet(Centre, Gatling()), attack);

            Sweep();

            Assert.AreEqual(504, field.NumberOfMines);
        }

        /// <summary>
        /// A battle plan aimed at one empire sweeps that empire's fields, as it would fight it.
        /// </summary>
        [Test]
        public void AFleetSetToAttackTheFieldsOwnerSweepsIt()
        {
            FieldOwnerIs(PlayerRelation.Neutral);
            Minefield field = game.AddField(Centre, 1000, MineType.Standard);
            Attack(Fleet(Centre, Gatling()), "Enemies", Layer);

            Sweep();

            Assert.AreEqual(504, field.NumberOfMines);
        }

        [Test]
        public void AFleetOutsideAFieldSweepsNothing()
        {
            Minefield field = game.AddField(Centre, 1000, MineType.Standard); // radius 31
            Fleet(new NovaPoint(132, 100), Gatling());

            Sweep();

            Assert.AreEqual(1000, field.NumberOfMines);
            Assert.IsEmpty(game.Server.AllMessages);
        }

        [Test]
        public void AFleetOfTorpedoShipsSweepsNothing()
        {
            Minefield field = game.AddField(Centre, 1000, MineType.Standard);
            Fleet(Centre, new ShipToken(Ship(Slot("Alpha Torpedo", 4)), 5));

            Sweep();

            Assert.AreEqual(1000, field.NumberOfMines);
            Assert.IsEmpty(game.Server.AllMessages);
        }

        /// <summary>
        /// Ten Lasers sweep 100 a year: all of it from the standard field, a third from the
        /// speed trap whose centre is 10 ly away. Each owner's message is per field.
        /// </summary>
        [Test]
        public void AFleetInTwoFieldsSweepsEachAtItsFullRate()
        {
            Minefield standard = game.AddField(Centre, 1000, MineType.Standard);
            Minefield trap = game.AddField(new NovaPoint(110, 100), 1000, MineType.SpeedTrap);
            Fleet(Centre, new ShipToken(Ship(Slot("Laser", 10)), 1));

            Sweep();

            Assert.AreEqual(900, standard.NumberOfMines);
            Assert.AreEqual(967, trap.NumberOfMines);
            Assert.AreEqual(2, game.Server.AllMessages.Count(m => m.Audience == Flier));
            Assert.AreEqual(2, game.Server.AllMessages.Count(m => m.Audience == Layer));
            Assert.IsTrue(game.Server.AllMessages.Any(m => m.Text.Contains("33 mines from your speed trap minefield")));
        }

        [Test]
        public void TwoFleetsInOneFieldEachSweep()
        {
            Minefield field = game.AddField(Centre, 1000, MineType.Standard);
            Fleet(Centre, Gatling());
            Fleet(Centre, new ShipToken(Ship(Slot("Laser", 10)), 1));

            Sweep();

            Assert.AreEqual(1000 - 496 - 100, field.NumberOfMines);
            Assert.AreEqual(2, game.Server.AllMessages.Count(m => m.Audience == Flier));
            Assert.AreEqual(2, game.Server.AllMessages.Count(m => m.Audience == Layer));
        }

        [Test]
        public void AStarbaseSweepsAFieldAroundItsPlanet()
        {
            Minefield field = game.AddField(Centre, 1000, MineType.Standard);
            Fleet(Centre, new ShipToken(Starbase(Slot("Laser", 1)), 1));

            Sweep();

            Assert.AreEqual(960, field.NumberOfMines);
        }

        // ---------------------------------------------------------------------
        // Whole generated turns
        // ---------------------------------------------------------------------

        /// <summary>
        /// Sweeping comes after the year's decay, as in Stars!: 1000 mines decay by 2% to 980,
        /// then a Gatling Gun takes 496. Sweeping first would leave 494.
        /// </summary>
        [Test]
        public void AGeneratedTurnSweepsAfterTheYearsDecay()
        {
            Minefield field = game.AddField(Centre, 1000, MineType.Standard);
            Fleet(Centre, Gatling());
            MessageCatcher turn = new MessageCatcher(game.Server);

            turn.Generate();

            Assert.AreEqual(484, field.NumberOfMines);
            Assert.AreEqual(1, turn.Messages.Count(m => m.Audience == Flier && m.Text.Contains("has swept 496 mines")));
            Assert.AreEqual(1, turn.Messages.Count(m => m.Audience == Layer && m.Text.Contains("has swept 496 mines")));
        }

        /// <summary>
        /// A fleet needn't stay still: one that flies into a field sweeps it the year it
        /// arrives. It flies 16 ly at warp 4, the field's safe speed, so no mine can hit it.
        /// </summary>
        [Test]
        public void AFleetThatFliesIntoAFieldSweepsItThatYear()
        {
            Minefield field = game.AddField(Centre, 1000, MineType.Standard);
            Fleet fleet = Fleet(new NovaPoint(84, 100), Gatling());
            fleet.Waypoints.Add(new Waypoint { Position = new NovaPoint(Centre), Destination = "Centre", WarpFactor = 4, Task = new NoTask() });

            new SimpleTurnGenerator(game.Server).Generate();

            Assert.AreEqual(Centre, fleet.Position);
            Assert.AreEqual(484, field.NumberOfMines);
        }

        /// <summary>
        /// Sweeping is from where a fleet ends the year. One that leaves a field (225 mines,
        /// radius 15; it ends 16 ly from the centre) sweeps none of it; the field only decays.
        /// </summary>
        [Test]
        public void AFleetThatLeavesAFieldDoesntSweepIt()
        {
            Minefield field = game.AddField(Centre, 225, MineType.Standard);
            Fleet fleet = Fleet(Centre, Gatling());
            fleet.Waypoints.Add(new Waypoint { Position = new NovaPoint(200, 100), Destination = "Away", WarpFactor = 4, Task = new NoTask() });
            MessageCatcher turn = new MessageCatcher(game.Server);

            turn.Generate();

            Assert.AreEqual(new NovaPoint(116, 100), fleet.Position);
            Assert.AreEqual(215, field.NumberOfMines, "decayed by 10, the least a field loses");
            Assert.IsFalse(turn.Messages.Any(m => m.Text.Contains("swept")));
        }

        /// <summary>
        /// The players see it next turn: both empires' intel files hold the swept field with its
        /// smaller count and no longer hold the one swept clear, and the field's owner has both
        /// messages.
        /// </summary>
        [Test]
        public void NextTurnsIntelShowsTheSweptFields()
        {
            string folder = Path.Combine(Path.GetTempPath(), "NovaMineSweepingTest-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(folder);
            FileSearcher.ConfigFileOverride = Path.Combine(folder, Global.ConfigFileName);
            try
            {
                NameRace(game.LayerEmpire, "Layer");
                NameRace(game.FlierEmpire, "Flier");
                game.Server.GameFolder = folder;

                Minefield swept = game.AddField(Centre, 1000, MineType.Standard);
                Minefield cleared = game.AddField(new NovaPoint(300, 300), 100, MineType.Standard);
                Fleet(Centre, Gatling());
                Fleet(new NovaPoint(300, 300), Gatling());

                new TurnWithIntel(game.Server).Generate();

                Intel owners = ReadIntel(folder, "Layer");
                Assert.AreEqual(484, owners.AllMinefields[swept.Key].NumberOfMines);
                Assert.IsFalse(owners.AllMinefields.ContainsKey(cleared.Key));
                Assert.AreEqual(2, owners.Messages.Count(m => m.Text.Contains("from your standard minefield")));

                Intel sweepers = ReadIntel(folder, "Flier");
                Assert.AreEqual(484, sweepers.AllMinefields[swept.Key].NumberOfMines);
                Assert.IsFalse(sweepers.AllMinefields.ContainsKey(cleared.Key));
                Assert.AreEqual(2, sweepers.Messages.Count(m => m.Text.Contains("from a standard minefield")));
            }
            finally
            {
                FileSearcher.ConfigFileOverride = null;
                Directory.Delete(folder, true);
            }
        }

        // ---------------------------------------------------------------------

        private void Sweep()
        {
            new MineSweepingStep().Process(game.Server);
        }

        /// <summary>
        /// How the Flier empire regards the Layer empire, the fields' owner.
        /// </summary>
        private void FieldOwnerIs(PlayerRelation relation)
        {
            game.FlierEmpire.EmpireReports[Layer].Relation = relation;
        }

        /// <summary>
        /// Give the fleet a battle plan that attacks these, or the one empire named.
        /// </summary>
        private void Attack(Fleet fleet, string attack, int targetId = 0)
        {
            BattlePlan plan = new BattlePlan();
            plan.Name = "Attack " + attack;
            plan.Attack = attack;
            plan.TargetId = targetId;
            game.FlierEmpire.BattlePlans[plan.Name] = plan;
            fleet.BattlePlan = plan.Name;
        }

        /// <summary>
        /// A fleet of the Flier empire's, sitting at a point.
        /// </summary>
        private Fleet Fleet(NovaPoint at, params ShipToken[] tokens)
        {
            Fleet fleet = game.MakeFleet(nextFleetId++, at, tokens);
            foreach (ShipToken token in tokens)
            {
                game.FlierEmpire.Designs[token.Design.Key] = token.Design;
            }
            return fleet;
        }

        /// <summary>
        /// One ship with one Gatling Gun: 496 mines a year.
        /// </summary>
        private ShipToken Gatling()
        {
            return new ShipToken(Ship(Slot("Gatling Gun", 1)), 1);
        }

        private HullModule Slot(string partName, int count)
        {
            Component part = allComponents.Fetch(partName);
            Assert.IsNotNull(part, "components.xml has the " + partName);

            HullModule module = new HullModule();
            module.ComponentType = "General Purpose"; // a saved design needs every slot's type
            module.AllocatedComponent = part;
            module.ComponentCount = count;
            module.ComponentMaximum = count;
            return module;
        }

        private ShipDesign Ship(params HullModule[] parts)
        {
            return Design(false, parts);
        }

        private ShipDesign Starbase(params HullModule[] parts)
        {
            return Design(true, parts);
        }

        /// <summary>
        /// A design on a plain hull with the given parts. A ship has an engine that burns no
        /// fuel; a starbase has a hull with no fuel, which is how Nova tells a starbase.
        /// </summary>
        private ShipDesign Design(bool starbase, HullModule[] parts)
        {
            Hull hull = new Hull();
            hull.ArmorStrength = 1000;
            hull.FuelCapacity = starbase ? 0 : 200;
            hull.Modules = new List<HullModule>();
            if (!starbase)
            {
                Component engine = new Component();
                engine.Name = "Test Drive";
                engine.Type = ItemType.Engine;
                engine.Properties.Add("Engine", new Engine());
                HullModule engineBay = new HullModule();
                engineBay.ComponentType = "Engine";
                engineBay.AllocatedComponent = engine;
                engineBay.ComponentCount = 1;
                engineBay.ComponentMaximum = 1;
                hull.Modules.Add(engineBay);
            }
            hull.Modules.AddRange(parts);

            Component hullPart = new Component();
            hullPart.Name = "Test Hull";
            hullPart.Properties.Add("Hull", hull);

            ShipDesign design = new ShipDesign(nextDesignId++);
            design.Name = "Sweeper " + design.Key;
            design.Icon = new ShipIcon("Frigate0000.png", null); // saving a design writes its icon
            design.Blueprint = hullPart;
            design.Update();
            return design;
        }

        private void NameRace(EmpireData empire, string name)
        {
            empire.Race.Name = name;
            empire.Race.PluralName = name + "s";
            empire.Race.Icon = new RaceIcon(name + ".png", null);
            game.Server.AllRaces[name] = empire.Race;

            // The intel loader needs every report of another empire to have its race's name
            // and icon. The reports were made before the race had them.
            foreach (EmpireData other in game.Server.AllEmpires.Values)
            {
                EmpireIntel report;
                if (other.EmpireReports.TryGetValue(empire.Id, out report))
                {
                    report.RaceName = name;
                    report.Icon = empire.Race.Icon;
                }
            }
        }

        private static Intel ReadIntel(string folder, string raceName)
        {
            XmlDocument xmldoc = new XmlDocument();
            xmldoc.Load(Path.Combine(folder, raceName + Global.IntelExtension));
            return new Intel(xmldoc);
        }

        /// <summary>
        /// A turn that keeps the year's messages. Generate clears them once the intel is
        /// written, and the test generator writes no intel.
        /// </summary>
        private class MessageCatcher : SimpleTurnGenerator
        {
            private readonly ServerData server;

            public MessageCatcher(ServerData server)
                : base(server)
            {
                this.server = server;
                Messages = new List<Message>();
            }

            public List<Message> Messages { get; private set; }

            protected override void WriteIntel()
            {
                Messages = new List<Message>(server.AllMessages);
            }
        }

        /// <summary>
        /// A test turn that writes the players' intel files, as the console does, into the
        /// server's game folder.
        /// </summary>
        private class TurnWithIntel : SimpleTurnGenerator
        {
            private readonly ServerData server;

            public TurnWithIntel(ServerData server)
                : base(server)
            {
                this.server = server;
            }

            protected override void WriteIntel()
            {
                new IntelWriter(server, new Scores(server)).WriteIntel();
            }
        }
    }
}
