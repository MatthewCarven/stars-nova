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
    using System.Collections.Generic;
    using System.Linq;

    using Nova.Common;
    using Nova.Common.DataStructures;

    using NUnit.Framework;

    /// <summary>
    /// What a click on the star map finds, whose fleets the map and the summary say they
    /// are, and the rings drawn at planets with fleets in orbit.
    /// </summary>
    /// <remarks>
    /// Found in play (2026-12-10): an AI empire's race was called "Humanoid", like
    /// Matthew's, and its freighters at its own home planet read as his fleets "that
    /// couldn't be selected". Fleets in orbit had no mark on the map at all.
    /// </remarks>
    [TestFixture]
    public class StarMapViewTest
    {
        private const ushort Me = 1;
        private const ushort Ai = 2;
        private const ushort Stranger = 3;

        private static readonly NovaPoint NobleImpulse = new NovaPoint(100, 100);
        private static readonly NovaPoint Kaitos = new NovaPoint(300, 300);
        private static readonly NovaPoint Gangtok = new NovaPoint(500, 500);
        private static readonly NovaPoint DeepSpace = new NovaPoint(700, 700);

        private EmpireData empire;
        private long nextFleet;

        [SetUp]
        public void Init()
        {
            empire = new EmpireData();
            empire.Id = Me;
            empire.Race.Name = "Humanoid";

            // The AI's race has the same name as ours.
            EmpireData ai = new EmpireData();
            ai.Id = Ai;
            ai.Race.Name = "Humanoid";
            empire.EmpireReports.Add(Ai, new EmpireIntel(ai));

            nextFleet = 0;

            AddStar("Noble Impulse", NobleImpulse, Me);
            AddStar("Kaitos", Kaitos, Ai);
            AddStar("Gangtok", Gangtok, Global.Nobody);
        }

        private void AddStar(string name, NovaPoint where, ushort owner)
        {
            StarIntel report = new StarIntel();
            report.Name = name;
            report.Position = new NovaPoint(where);
            report.Owner = owner;
            empire.StarReports.Add(name, report);
        }

        private FleetIntel AddFleet(ushort owner, string name, NovaPoint where, bool inOrbit, bool starbase = false)
        {
            FleetIntel report = new FleetIntel();
            report.Key = ((long)owner << 32) | ++nextFleet;
            report.Name = name;
            report.Position = new NovaPoint(where);
            report.InOrbit = inOrbit;
            report.IsStarbase = starbase;
            empire.FleetReports.Add(report.Key, report);
            return report;
        }

        private static Minefield Field(ushort owner, uint id, string name, NovaPoint where)
        {
            Minefield field = new Minefield();
            field.Owner = owner;
            field.Id = id;
            field.Name = name;
            field.Position = new NovaPoint(where);
            return field;
        }

        private static List<string> Names(IEnumerable<Mappable> items)
        {
            return items.Select(item => item.Name).ToList();
        }

        // ---- What a click finds -------------------------------------------------------

        [Test]
        public void YourFleetAtAnEnemyPlanetCanBeClicked()
        {
            FleetIntel mine = AddFleet(Me, "Scout #1", Kaitos, true);

            List<Mappable> found = StarMapView.NearObjects(empire, Kaitos);

            CollectionAssert.Contains(found, mine);
            Assert.AreEqual("Kaitos", found[0].Name, "the planet comes first");
        }

        [Test]
        public void YourFleetAtAnUnownedPlanetCanBeClicked()
        {
            FleetIntel mine = AddFleet(Me, "Scanner #7", Gangtok, true);

            CollectionAssert.Contains(StarMapView.NearObjects(empire, Gangtok), mine);
        }

        [Test]
        public void YourFleetAtAnUnexploredPlanetCanBeClicked()
        {
            AddStar("Astair", new NovaPoint(900, 100), Global.Nobody);
            empire.StarReports["Astair"].Year = Global.Unset;
            FleetIntel mine = AddFleet(Me, "Scanner #8", new NovaPoint(900, 100), true);

            CollectionAssert.Contains(StarMapView.NearObjects(empire, new NovaPoint(900, 100)), mine);
        }

        [Test]
        public void YourFleetInDeepSpaceCanBeClicked()
        {
            FleetIntel mine = AddFleet(Me, "Frigate Mine Layer #14", DeepSpace, false);

            CollectionAssert.AreEqual(new List<Mappable> { mine }, StarMapView.NearObjects(empire, DeepSpace));
        }

        [Test]
        public void AnEnemyFleetAtYourPlanetStillShows()
        {
            FleetIntel theirs = AddFleet(Ai, "Santa Maria #9", NobleImpulse, true);

            CollectionAssert.Contains(StarMapView.NearObjects(empire, NobleImpulse), theirs);
        }

        [Test]
        public void StarbasesAreNotPicked()
        {
            AddFleet(Ai, "Kaitos Starbase", Kaitos, true, true);

            CollectionAssert.AreEqual(new List<string> { "Kaitos" }, Names(StarMapView.NearObjects(empire, Kaitos)));
        }

        /// <summary>
        /// Clicking again on the same spot steps through this list: the planet, then the
        /// fleets by name (yours and others' alike), then any minefield centred there.
        /// </summary>
        [Test]
        public void ClicksCyclePlanetThenFleetsThenMinefields()
        {
            AddFleet(Ai, "Large Freighter #10", Kaitos, true);
            AddFleet(Me, "Scout #1", Kaitos, true);
            AddFleet(Ai, "Santa Maria #9", Kaitos, true);
            AddFleet(Me, "New Fleet #6", Kaitos, true);
            List<Minefield> fields = new List<Minefield>
            {
                Field(Ai, 2, "Standard minefield #2", Kaitos),
                Field(Me, 1, "Heavy minefield #1", Kaitos),
                Field(Me, 3, "Standard minefield #3", DeepSpace),
            };

            List<Mappable> cycle = StarMapView.SelectionCycle(empire, fields, Kaitos);

            CollectionAssert.AreEqual(
                new List<string>
                {
                    "Kaitos",
                    "Large Freighter #10", "New Fleet #6", "Santa Maria #9", "Scout #1",
                    "Heavy minefield #1", "Standard minefield #2",
                },
                Names(cycle));
        }

        /// <summary>
        /// A shift-click waypoint snaps to what NearObjects finds first, so a minefield
        /// must never be in it.
        /// </summary>
        [Test]
        public void WaypointTargetsNeverIncludeMinefields()
        {
            AddFleet(Me, "Scout #1", DeepSpace, false);
            List<Minefield> fields = new List<Minefield> { Field(Me, 1, "Standard minefield #1", DeepSpace) };

            Assert.AreEqual(2, StarMapView.SelectionCycle(empire, fields, DeepSpace).Count);
            CollectionAssert.AreEqual(new List<string> { "Scout #1" }, Names(StarMapView.NearObjects(empire, DeepSpace)));
        }

        // ---- Whose fleet --------------------------------------------------------------

        [Test]
        public void YourFleetIsMarkedYours()
        {
            FleetIntel mine = AddFleet(Me, "Scout #1", DeepSpace, false);

            Assert.AreEqual("Scout #1 (yours)", StarMapView.FleetLabel(empire, mine));
            Assert.AreEqual("You", StarMapView.OwnerName(empire, Me));
        }

        /// <summary>
        /// The case from play: both races are "Humanoid", and two fleets share a name.
        /// The labels still differ, because they go by owner, not by race name.
        /// </summary>
        [Test]
        public void AnotherEmpiresFleetNamesItsOwnerEvenWhenItsRaceSharesYourName()
        {
            FleetIntel theirs = AddFleet(Ai, "Large Freighter #10", Kaitos, true);
            FleetIntel mine = AddFleet(Me, "Large Freighter #10", NobleImpulse, true);

            Assert.AreEqual("Large Freighter #10 (Humanoid)", StarMapView.FleetLabel(empire, theirs));
            Assert.AreEqual("Large Freighter #10 (yours)", StarMapView.FleetLabel(empire, mine));
            Assert.AreEqual("Humanoid", StarMapView.OwnerName(empire, Ai));
        }

        [Test]
        public void AnEmpireYouHaveNoReportOnIsUnknown()
        {
            FleetIntel strange = AddFleet(Stranger, "Probe #1", DeepSpace, false);

            Assert.AreEqual("Probe #1 (unknown empire)", StarMapView.FleetLabel(empire, strange));
            Assert.AreEqual("Unknown empire", StarMapView.OwnerName(empire, Stranger));
        }

        // ---- Rings at planets with fleets in orbit ------------------------------------

        [Test]
        public void YourFleetAtAnEnemyPlanetRingsItAsYours()
        {
            AddFleet(Me, "Scout #1", Kaitos, true);

            Dictionary<string, OrbitRing> rings = StarMapView.OrbitRings(empire);

            Assert.AreEqual(1, rings.Count);
            Assert.AreEqual(OrbitRing.Yours, rings["Kaitos"]);
        }

        [Test]
        public void YourFleetAtAnUnownedPlanetRingsItAsYours()
        {
            AddFleet(Me, "Scanner #7", Gangtok, true);

            Assert.AreEqual(OrbitRing.Yours, StarMapView.OrbitRings(empire)["Gangtok"]);
        }

        [Test]
        public void AnEnemyFleetAtYourPlanetRingsItAsOthers()
        {
            AddFleet(Ai, "Santa Maria #9", NobleImpulse, true);

            Assert.AreEqual(OrbitRing.Others, StarMapView.OrbitRings(empire)["Noble Impulse"]);
        }

        [Test]
        public void YoursAndOthersAtOnePlanetRingItBoth()
        {
            AddFleet(Ai, "Large Freighter #10", Kaitos, true);
            AddFleet(Me, "Scout #1", Kaitos, true);
            AddFleet(Ai, "Large Freighter #11", Kaitos, true);

            Assert.AreEqual(OrbitRing.Yours | OrbitRing.Others, StarMapView.OrbitRings(empire)["Kaitos"]);
        }

        [Test]
        public void APlanetWithNoFleetsHasNoRing()
        {
            AddFleet(Me, "Frigate Mine Layer #14", DeepSpace, false);

            CollectionAssert.IsEmpty(StarMapView.OrbitRings(empire));
        }

        /// <summary>
        /// A starbase has its own mark (the yellow dot), so a planet with only a starbase
        /// gets no ring.
        /// </summary>
        [Test]
        public void AStarbaseAloneGivesNoRing()
        {
            AddFleet(Me, "Noble Impulse Starbase", NobleImpulse, true, true);
            AddFleet(Ai, "Kaitos Starbase", Kaitos, true, true);

            CollectionAssert.IsEmpty(StarMapView.OrbitRings(empire));
        }

        /// <summary>
        /// The ring marks exactly the fleets the map doesn't draw as triangles: those in
        /// orbit. A fleet not in orbit is drawn where it is.
        /// </summary>
        [Test]
        public void OnlyFleetsInOrbitRingAPlanet()
        {
            AddFleet(Me, "Scout #1", Gangtok, false);

            CollectionAssert.IsEmpty(StarMapView.OrbitRings(empire));
        }
    }
}
