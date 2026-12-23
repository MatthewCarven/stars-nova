using System.Collections.Generic;
using System.Linq;

using Nova.Common;
using Nova.Common.Components;

using NUnit.Framework;

namespace Nova.Tests.UnitTests
{
    [TestFixture]
    public class ShipDesignTest
    {
        /// <summary>
        /// ShipDesign.Update() must be idempotent: calling it more than once must not
        /// accumulate weapons, bombs, or mine layers. Regression test for the double-count
        /// bug (Update() used to add to the previous totals instead of resetting them).
        /// </summary>
        [Test]
        public void UpdateIsIdempotent()
        {
            ShipDesign design = new ShipDesign(1);
            design.Blueprint = MakeBlueprint();

            design.Update();
            Assert.AreEqual(1, design.Weapons.Count, "expected one weapon after the first Update()");
            Assert.AreEqual(StandardLayerRate, design.StandardMines.LayerRate, "expected exactly the fitted mine layer's rate after the first Update()");
            int weapons = design.Weapons.Count;
            int bombInstallations = design.ConventionalBombs.Installations;

            design.Update();

            Assert.AreEqual(weapons, design.Weapons.Count, "weapons double-counted after the second Update()");
            Assert.AreEqual(bombInstallations, design.ConventionalBombs.Installations, "bombs double-counted after the second Update()");
            Assert.AreEqual(StandardLayerRate, design.StandardMines.LayerRate, "mine layers double-counted after the second Update()");
        }

        /// <summary>
        /// A design with no mine layer must not be able to lay mines. (A plain MineLayer
        /// defaults to a laying rate of 50, and the totals used to start from one.)
        /// </summary>
        [Test]
        public void NoMineLayerMeansNoMines()
        {
            ShipDesign design = new ShipDesign(1);
            design.Blueprint = new Component();
            design.Blueprint.Properties.Add("Hull", MakeHull());

            Assert.AreEqual(0, design.MineCount, "a design with no mine layer laid mines");
            Assert.AreEqual(0, design.HeavyMines.LayerRate);
            Assert.AreEqual(0, design.SpeedBumbMines.LayerRate);
        }

        /// <summary>
        /// Heavy mine layers must add up into the heavy total, keeping their own stats, and
        /// must not leak into the standard total. (They used to be added to a standard-mine
        /// starting value, which MineLayer refuses with an error dialog.)
        /// </summary>
        [Test]
        public void HeavyMineLayerCountsAsHeavyMines()
        {
            ShipDesign design = new ShipDesign(1);
            design.Blueprint = new Component();
            design.Blueprint.Properties.Add("Hull", MakeHull());
            design.Blueprint.Properties.Add("Mine Layer", new MineLayer { LayerRate = 40, HitChance = MineLayer.HeavyHitChance, SafeSpeed = 6 });

            design.Update();

            Assert.AreEqual(40, design.HeavyMines.LayerRate);
            Assert.AreEqual(MineLayer.HeavyHitChance, design.HeavyMines.HitChance);
            Assert.AreEqual(6, design.HeavyMines.SafeSpeed, "the heavy total lost the layer's safe speed");
            Assert.AreEqual(0, design.StandardMines.LayerRate, "heavy mines leaked into the standard total");
        }

        /// <summary>
        /// Every part in a slot counts towards the design's mass and cost, as it does towards
        /// its armor, scanners and mines. Update used to add each slot's part once, so a slot
        /// of three parts cost and weighed as one (in the queue, fuel use and dock checks),
        /// while the ship designer's own totals counted all three.
        /// </summary>
        [Test]
        public void EveryPartInASlotCountsTowardsMassAndCost()
        {
            Component part = new Component();
            part.Name = "Test Part";
            part.Mass = 10;
            part.Cost = new Resources(1, 2, 3, 4);

            Hull hull = MakeHull();
            hull.Modules.Add(new HullModule { AllocatedComponent = part, ComponentCount = 3, ComponentMaximum = 3, ComponentType = "General Purpose" });

            ShipDesign design = new ShipDesign(1);
            design.Blueprint = new Component();
            design.Blueprint.Mass = 8;
            design.Blueprint.Cost = new Resources(4, 2, 4, 12);
            design.Blueprint.Properties.Add("Hull", hull);

            design.Update();
            design.Update();

            Assert.AreEqual(8 + (3 * 10), design.Mass, "hull plus three parts");
            AssertCost(new Resources(4 + 3, 2 + 6, 4 + 9, 12 + 12), design.Cost, "hull plus three parts");
        }

        /// <summary>
        /// Matthew's Frigate Mine Layer, from components.xml: a Frigate (8 kT) with a
        /// Trans-Galactic Fuel Scoop, two Tritanium, three Mine Dispenser 80s and two Ferret
        /// Scanners. Counting every part, it weighs 241 kT and costs 317 resources. Nova used
        /// to say 120 kT and 141. (It was 243 kT until the Ferret Scanner's mass was put right:
        /// 2 kT, not 3.)
        /// </summary>
        [Test]
        public void TheFrigateMineLayerCostsAllItsParts()
        {
            AllComponents allComponents = new AllComponents();
            Component frigate = allComponents.Fetch("Frigate");
            Assert.IsNotNull(frigate, "components.xml has the Frigate");

            foreach (HullModule module in ((Hull)frigate.Properties["Hull"]).Modules)
            {
                switch (module.ComponentType)
                {
                    case "Engine":
                        module.AllocatedComponent = allComponents.Fetch("Trans-Galactic Fuel Scoop");
                        break;
                    case "Shield or Armor":
                        module.AllocatedComponent = allComponents.Fetch("Tritanium");
                        break;
                    case "General Purpose":
                        module.AllocatedComponent = allComponents.Fetch("Mine Dispenser 80");
                        break;
                    case "Scanner":
                        module.AllocatedComponent = allComponents.Fetch("Ferret Scanner");
                        break;
                }

                Assert.IsNotNull(module.AllocatedComponent, "components.xml has the part for the " + module.ComponentType + " slot");
                module.ComponentCount = module.ComponentMaximum;
            }

            ShipDesign design = new ShipDesign(0x10000000B);
            design.Blueprint = frigate;
            design.Update();

            Assert.AreEqual(241, design.Mass, "8 + 19 + 2 x 60 + 3 x 30 + 2 x 2");
            AssertCost(new Resources(29, 48, 62, 317), design.Cost, "every part counted");
        }

        /// <summary>
        /// Maneuvering jets and overthrusters add to a ship's battle speed, and every part
        /// fitted counts: in Stars! a jet adds 0.25 and an overthruster 0.5 (FreeStars'
        /// SpeedBonus, summed over the ship; craig-stars' MovementBonus of 1 and 2 quarters).
        /// The design's totals used to drop "Battle Movement" (they summed a "Movement" key,
        /// which no part has), so jets did nothing in battle.
        /// </summary>
        /// <remarks>
        /// The parts here weigh nothing, so only the jets change between the two designs.
        /// </remarks>
        [TestCase(0.25, 1, 0.25)]
        [TestCase(0.25, 3, 0.75)]
        [TestCase(0.5, 1, 0.5)]
        [TestCase(0.5, 2, 1.0)]
        public void JetsAddToBattleSpeed(double perPart, int count, double expected)
        {
            ShipDesign plain = MakeMovingDesign(7);
            ShipDesign jetted = MakeMovingDesign(7, new HullModule { AllocatedComponent = MakeJet(perPart), ComponentCount = count, ComponentMaximum = 3, ComponentType = "Mechanical" });

            Assert.AreEqual(expected, ((DoubleProperty)jetted.Summary.Properties["Battle Movement"]).Value, "the design's total");
            Assert.AreEqual(plain.BattleSpeed + expected, jetted.BattleSpeed);
        }

        /// <summary>
        /// Jets in different slots add up: two maneuvering jets and an overthruster give 1.0.
        /// </summary>
        [Test]
        public void JetsInTwoSlotsAddUp()
        {
            ShipDesign plain = MakeMovingDesign(7);
            ShipDesign jetted = MakeMovingDesign(
                7,
                new HullModule { AllocatedComponent = MakeJet(0.25), ComponentCount = 2, ComponentMaximum = 2, ComponentType = "Mechanical" },
                new HullModule { AllocatedComponent = MakeJet(0.5), ComponentCount = 1, ComponentMaximum = 1, ComponentType = "Mechanical" });

            Assert.AreEqual(1.0, ((DoubleProperty)jetted.Summary.Properties["Battle Movement"]).Value);
            Assert.AreEqual(plain.BattleSpeed + 1.0, jetted.BattleSpeed);
        }

        /// <summary>
        /// Jets can't take a ship past Stars!' top battle speed of 2.5.
        /// </summary>
        [Test]
        public void JetsStopAtTheTopBattleSpeed()
        {
            ShipDesign design = MakeMovingDesign(10, new HullModule { AllocatedComponent = MakeJet(0.5), ComponentCount = 4, ComponentMaximum = 4, ComponentType = "Mechanical" });

            Assert.AreEqual(2.5, design.BattleSpeed);
        }

        /// <summary>
        /// A design with no jets has no battle movement to add.
        /// </summary>
        [Test]
        public void NoJetsMeansNoBattleMovement()
        {
            Assert.IsFalse(MakeMovingDesign(7).Summary.Properties.ContainsKey("Battle Movement"));
        }

        /// <summary>
        /// A light ship moves at (ideal speed - 2) quarters: 1 with a warp 6 engine, 2 with a
        /// warp 10. Stars! keeps the speed as quarters above the slowest, 1/2, so the manual's
        /// "(ideal speed - 4) / 4" is that inner figure; Nova took it as the speed itself, and
        /// every ship moved half a square a round too slowly. FreeStars (Ship::GetNetSpeed:
        /// the engine's speed - 2 quarters), craig-stars (getBattleSpeed) and the original's
        /// battle code agree.
        /// </summary>
        [TestCase(5, 0.75)]
        [TestCase(6, 1.0)]
        [TestCase(7, 1.25)]
        [TestCase(8, 1.5)]
        [TestCase(9, 1.75)]
        [TestCase(10, 2.0)]
        public void TheEngineSetsALightShipsSpeed(int idealSpeed, double expected)
        {
            Assert.AreEqual(expected, MakeMovingDesign(idealSpeed).BattleSpeed);
        }

        /// <summary>
        /// Every 70 kT a ship weighs, per engine, costs it a quarter, in whole quarters:
        /// (mass / 70) / engines, each division rounding down (FreeStars' Stack, craig-stars'
        /// getBattleSpeed and the original agree). Nova divided by 280 instead, so a ship lost
        /// nothing below 280 kT per engine. The cases are craig-stars' (its battle_test.go),
        /// with the 2.5 cap and the 0.5 floor.
        /// </summary>
        [TestCase(9, 248, 1, 1, 1.25)]   // a 248 kT Destroyer with a Trans-Galactic Drive and a maneuvering jet
        [TestCase(10, 69, 1, 0, 2.0)]
        [TestCase(10, 70, 1, 0, 1.75)]
        [TestCase(10, 71, 2, 0, 2.0)]    // two engines: 71 / 70 = 1, 1 / 2 = 0
        [TestCase(10, 140, 2, 0, 1.75)]
        [TestCase(6, 572, 1, 0, 0.5)]    // a 572 kT miner with a Radiating Hydro-Ram Scoop: never slower than 0.5
        [TestCase(10, 10, 1, 4, 2.5)]    // never faster than 2.5
        public void EverySeventyKilotonsPerEngineCostsAQuarter(int idealSpeed, int mass, int engines, int jets, double expected)
        {
            // (A slot holding a part counts at least 1 of it, so no jets means no jet slot.)
            HullModule[] jetSlots = jets == 0
                ? new HullModule[0]
                : new[] { new HullModule { AllocatedComponent = MakeJet(0.25), ComponentCount = jets, ComponentMaximum = 4, ComponentType = "Mechanical" } };

            Assert.AreEqual(expected, MakeMovingDesign(idealSpeed, mass, engines, jetSlots).BattleSpeed);
        }

        /// <summary>
        /// Cargo weighs as much as the ship: 60 kT on a 10 kT ship makes 70 kT, a quarter off.
        /// </summary>
        [TestCase(0, 2.0)]
        [TestCase(59, 2.0)]
        [TestCase(60, 1.75)]
        [TestCase(130, 1.5)]
        public void CargoSlowsAShip(int cargo, double expected)
        {
            Assert.AreEqual(expected, MakeMovingDesign(10).GetBattleSpeed(cargo, false));
        }

        /// <summary>
        /// A War Monger's ships move half a square a round faster (FreeStars' BattleSpeedBonus,
        /// craig-stars' MovementBonus, the original), still no faster than 2.5.
        /// </summary>
        [TestCase(7, 1.75)]
        [TestCase(9, 2.25)]
        [TestCase(10, 2.5)]
        public void WarMongersMoveHalfASquareFaster(int idealSpeed, double expected)
        {
            Assert.AreEqual(expected, MakeMovingDesign(idealSpeed).GetBattleSpeed(0, true));
        }

        /// <summary>
        /// A ship with no engine moves at the slowest speed, 1/2, whatever its jets (the
        /// original gives a design with no engine the bottom speed). A starbase never moves.
        /// </summary>
        [Test]
        public void NoEngineMeansTheSlowestSpeed()
        {
            Hull hull = MakeHull();
            hull.FuelCapacity = 100;
            hull.Modules.Add(new HullModule { AllocatedComponent = MakeJet(0.5), ComponentCount = 3, ComponentMaximum = 3, ComponentType = "Mechanical" });

            ShipDesign design = new ShipDesign(1);
            design.Blueprint = new Component();
            design.Blueprint.Mass = 10;
            design.Blueprint.Properties.Add("Hull", hull);
            design.Update();

            Assert.AreEqual(0.5, design.BattleSpeed, "no engine");
            Assert.AreEqual(0.5, design.GetBattleSpeed(0, true), "no engine, War Monger");

            hull.FuelCapacity = 0;
            design.Update();
            Assert.AreEqual(0.0, design.BattleSpeed, "a starbase");
            Assert.AreEqual(0.0, design.GetBattleSpeed(0, true), "a War Monger's starbase");
        }

        /// <summary>
        /// An Energy Dampener in the battle slows every ship by a square a round, to no less
        /// than 1/2 (FreeStars' Battle, craig-stars' prepareBattle and the original's battle
        /// code agree).
        /// </summary>
        [TestCase(5, 0.5)]
        [TestCase(7, 0.5)]
        [TestCase(8, 0.5)]
        [TestCase(9, 0.75)]
        [TestCase(10, 1.0)]
        public void ADampenerSlowsAShipASquare(int idealSpeed, double expected)
        {
            Assert.AreEqual(expected, MakeMovingDesign(idealSpeed).GetBattleSpeed(0, false, 1.0));
        }

        /// <summary>
        /// The dampener comes off a ship's speed after it is held to 2.5, as in all three
        /// sources: a War Monger's warp 10 ship with a square of jets would make 3.5, so it
        /// moves 2.5, and 1.5 dampened (not 2.5).
        /// </summary>
        [Test]
        public void ADampenerSlowsTheFastestShipsFromTheTopSpeed()
        {
            ShipDesign design = MakeMovingDesign(10, new HullModule { AllocatedComponent = MakeJet(0.5), ComponentCount = 2, ComponentMaximum = 2, ComponentType = "Mechanical" });

            Assert.AreEqual(2.5, design.GetBattleSpeed(0, true), "undampened");
            Assert.AreEqual(1.5, design.GetBattleSpeed(0, true, 1.0), "dampened");
        }

        /// <summary>
        /// A ship with no engine is already as slow as can be, and a starbase never moves,
        /// dampener or not.
        /// </summary>
        [Test]
        public void ADampenerCannotSlowTheSlowest()
        {
            Hull hull = MakeHull();
            hull.FuelCapacity = 100;

            ShipDesign design = new ShipDesign(1);
            design.Blueprint = new Component();
            design.Blueprint.Mass = 10;
            design.Blueprint.Properties.Add("Hull", hull);
            design.Update();

            Assert.AreEqual(0.5, design.GetBattleSpeed(0, false, 1.0), "no engine");

            hull.FuelCapacity = 0;
            design.Update();
            Assert.AreEqual(0.0, design.GetBattleSpeed(0, false, 1.0), "a starbase");
        }

        /// <summary>
        /// A design's dampener is its strongest one, in squares a round: dampeners don't add up
        /// (craig-stars keeps the largest, FreeStars takes the most, and the original only
        /// notes that one is there). A design with none has 0.
        /// </summary>
        [TestCase(new double[0], 0.0)]
        [TestCase(new[] { 1.0 }, 1.0)]
        [TestCase(new[] { 1.0, 1.0 }, 1.0)]
        [TestCase(new[] { 0.5, 1.0 }, 1.0)]
        [TestCase(new[] { 1.0, 0.5 }, 1.0)]
        public void ADesignsDampenerIsItsStrongest(double[] dampeners, double expected)
        {
            HullModule[] slots = dampeners
                .Select(value => new HullModule { AllocatedComponent = MakeDampener(value), ComponentCount = 1, ComponentMaximum = 1, ComponentType = "Electrical" })
                .ToArray();

            Assert.AreEqual(expected, MakeMovingDesign(10, slots).Dampener);
        }

        /// <summary>
        /// Three dampeners in one slot are no stronger than one.
        /// </summary>
        [Test]
        public void DampenersInOneSlotDoNotAddUp()
        {
            ShipDesign design = MakeMovingDesign(10, new HullModule { AllocatedComponent = MakeDampener(1.0), ComponentCount = 3, ComponentMaximum = 3, ComponentType = "Electrical" });

            Assert.AreEqual(1.0, design.Dampener);
        }

        /// <summary>
        /// A light ship hull (10 kT) with one massless engine of the given optimal speed, and the
        /// given extra slots. Updated twice, as the game does, to show nothing is counted twice.
        /// </summary>
        private static ShipDesign MakeMovingDesign(int optimalSpeed, params HullModule[] extraModules)
        {
            return MakeMovingDesign(optimalSpeed, 10, 1, extraModules);
        }

        /// <summary>
        /// A ship hull of the given mass with massless engines of the given optimal speed, and
        /// the given extra slots.
        /// </summary>
        private static ShipDesign MakeMovingDesign(int optimalSpeed, int mass, int engines, params HullModule[] extraModules)
        {
            Component engine = new Component();
            engine.Name = "Test Engine";
            engine.Type = ItemType.Engine;
            engine.Properties.Add("Engine", new Engine { OptimalSpeed = optimalSpeed });

            Hull hull = MakeHull();
            hull.FuelCapacity = 100; // a hull with no fuel is a starbase, which never moves in battle
            hull.Modules.Add(new HullModule { AllocatedComponent = engine, ComponentCount = engines, ComponentMaximum = engines, ComponentType = "Engine" });
            hull.Modules.AddRange(extraModules);

            ShipDesign design = new ShipDesign(1);
            design.Blueprint = new Component();
            design.Blueprint.Mass = mass;
            design.Blueprint.Properties.Add("Hull", hull);

            design.Update();
            design.Update();
            return design;
        }

        private static Component MakeJet(double movement)
        {
            Component jet = new Component();
            jet.Name = "Test Jet " + movement;
            jet.Type = ItemType.Mechanical;
            jet.Properties.Add("Battle Movement", new DoubleProperty(movement));
            return jet;
        }

        private static Component MakeDampener(double squares)
        {
            Component dampener = new Component();
            dampener.Name = "Test Dampener " + squares;
            dampener.Type = ItemType.Electrical;
            dampener.Properties.Add("Energy Dampener", new DoubleProperty(squares));
            return dampener;
        }

        private static void AssertCost(Resources expected, Resources actual, string what)
        {
            Assert.AreEqual(expected.Ironium, actual.Ironium, what + ": ironium");
            Assert.AreEqual(expected.Boranium, actual.Boranium, what + ": boranium");
            Assert.AreEqual(expected.Germanium, actual.Germanium, what + ": germanium");
            Assert.AreEqual(expected.Energy, actual.Energy, what + ": resources");
        }

        private const int StandardLayerRate = 30; // deliberately not MineLayer's default of 50

        private Component MakeBlueprint()
        {
            Component blueprint = new Component();

            blueprint.Properties.Add("Hull", MakeHull());
            blueprint.Properties.Add("Weapon", new Weapon { Power = 100, Range = 3, Initiative = 1, Accuracy = 90 });
            blueprint.Properties.Add("Bomb", new Bomb(10, 0.1, 100, false));
            blueprint.Properties.Add("Mine Layer", new MineLayer { LayerRate = StandardLayerRate });

            return blueprint;
        }

        private static Hull MakeHull()
        {
            Hull hull = new Hull();
            hull.Modules = new List<HullModule>();
            return hull;
        }
    }
}
