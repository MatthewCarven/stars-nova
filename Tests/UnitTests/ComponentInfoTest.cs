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
    using System.Linq;

    using Nova.Common;
    using Nova.Common.Components;

    using NUnit.Framework;

    /// <summary>
    /// The figures the ship designer, the Design Manager and the Component Editor show for a
    /// part (ComponentInfo), and the small fixes the editor needed to show and save parts.
    /// </summary>
    [TestFixture]
    public class ComponentInfoTest
    {
        private static Component Part(string name, string key, ComponentProperty property)
        {
            Component part = new Component();
            part.Name = name;
            part.Properties.Add(key, property);
            return part;
        }

        private static string Text(Component part)
        {
            return string.Join("\n", ComponentInfo.StatLines(part));
        }

        [Test]
        public void BeamWeaponShowsPowerRangeAndInitiative()
        {
            Weapon laser = new Weapon { Power = 10, Range = 1, Initiative = 9, Accuracy = 100, Group = WeaponType.standardBeam };
            Assert.AreEqual("Beam weapon: power 10, range 1, initiative 9, sweeps 10 mines a year", Text(Part("Laser", "Weapon", laser)));
        }

        /// <summary>
        /// A beam's line ends with the mines it sweeps (power x range x range, a gatling as if
        /// its range were 2 more). A beam of range 0 sweeps none on a ship, so says nothing.
        /// </summary>
        [TestCase(WeaponType.standardBeam, 3, "Beam weapon: power 82, range 3, initiative 14, sweeps 738 mines a year")]
        [TestCase(WeaponType.standardBeam, 0, "Beam weapon: power 82, range 0, initiative 14")]
        [TestCase(WeaponType.gatlingGun, 2, "Gatling beam weapon: power 82, range 2, initiative 14, sweeps 1312 mines a year")]
        public void ABeamSaysHowManyMinesItSweeps(WeaponType kind, int range, string expected)
        {
            Weapon weapon = new Weapon { Power = 82, Range = range, Initiative = 14, Accuracy = 100, Group = kind };
            Assert.AreEqual(expected, Text(Part("Weapon", "Weapon", weapon)));
        }

        /// <summary>
        /// The Component Editor's weapon tab: the year's sweep on a ship, then on a starbase,
        /// whose beams reach a square further.
        /// </summary>
        [TestCase("Laser", "Mines swept a year: 10\r\nOn a starbase: 40")]
        [TestCase("Gatling Gun", "Mines swept a year: 496\r\nOn a starbase: 775")]
        [TestCase("Blackjack", "Mines swept a year: 0\r\nOn a starbase: 90")]
        [TestCase("Alpha Torpedo", "Mines swept a year: none")]
        [TestCase("Jihad Missile", "Mines swept a year: none")]
        [TestCase("Pulsed Sapper", "Mines swept a year: none")]
        public void TheEditorShowsTheGamesWeaponsSweep(string partName, string expected)
        {
            Component part = new AllComponents().Fetch(partName);
            Assert.IsNotNull(part, "components.xml has the " + partName);
            Assert.AreEqual(expected, ComponentInfo.MinesSweptText(part.Properties["Weapon"] as Weapon));
        }

        [Test]
        public void APartWithNoWeaponJustSaysMinesSwept()
        {
            Assert.AreEqual("Mines swept", ComponentInfo.MinesSweptText(null));
        }

        [TestCase(WeaponType.shieldSapper, "Shield sapper: power 82, range 3, initiative 14")]
        [TestCase(WeaponType.gatlingGun, "Gatling beam weapon: power 82, range 3, initiative 14, sweeps 2050 mines a year")]
        [TestCase(WeaponType.torpedo, "Torpedo: power 82, range 3, initiative 14, accuracy 100%")]
        [TestCase(WeaponType.missile, "Capital missile: power 82, range 3, initiative 14, accuracy 100%")]
        public void WeaponKinds(WeaponType kind, string expected)
        {
            Weapon weapon = new Weapon { Power = 82, Range = 3, Initiative = 14, Accuracy = 100, Group = kind };
            Assert.AreEqual(expected, Text(Part("Weapon", "Weapon", weapon)));
        }

        [Test]
        public void TorpedoShowsItsAccuracy()
        {
            Weapon alpha = new Weapon { Power = 5, Range = 4, Initiative = 0, Accuracy = 35, Group = WeaponType.torpedo };
            Assert.AreEqual("Torpedo: power 5, range 4, initiative 0, accuracy 35%", Text(Part("Alpha Torpedo", "Weapon", alpha)));
        }

        [Test]
        public void ConventionalBomb()
        {
            Bomb bomb = new Bomb(4, 0.9, 300, false);
            Assert.AreEqual("Bomb: kills 0.9% of a planet's colonists (at least 300) and destroys 4 installations a year", Text(Part("Black Cat Bomb", "Bomb", bomb)));
        }

        [Test]
        public void BombWithNoMinimum()
        {
            Bomb bomb = new Bomb(16, 0.2, 0, false);
            Assert.AreEqual("Bomb: kills 0.2% of a planet's colonists and destroys 16 installations a year", Text(Part("LBU-17 Bomb", "Bomb", bomb)));
        }

        [Test]
        public void SmartBomb()
        {
            Bomb bomb = new Bomb(0, 1.3, 0, true);
            Assert.AreEqual("Smart bomb: kills 1.3% of a planet's colonists a year", Text(Part("Smart Bomb", "Bomb", bomb)));
        }

        [Test]
        public void BombWithOnlyAMinimum()
        {
            // The Orbital Construction Module's bomb (FreeStars: KillMin 2000).
            Bomb bomb = new Bomb(0, 0, 2000, true);
            Assert.AreEqual("Smart bomb: kills at least 2000 of a planet's colonists a year", Text(Part("Orbital Construction Module", "Bomb", bomb)));
        }

        [Test]
        public void Engine()
        {
            Engine engine = new Engine { OptimalSpeed = 6, FastestSafeSpeed = 9, RamScoop = true };
            new[] { 0, 0, 0, 0, 35, 120, 175, 235, 360, 420 }.CopyTo(engine.FuelConsumption, 0);

            Assert.AreEqual(
                "Engine: optimal speed warp 6, safe up to warp 9, ram scoop\n"
                + "Uses no fuel up to warp 4\n"
                + "Fuel table, warp 1 to 10: 0, 0, 0, 0, 35, 120, 175, 235, 360, 420",
                Text(Part("Fuel Mizer", "Engine", engine)));
        }

        [Test]
        public void EngineThatBurnsFuelFromWarpTwo()
        {
            Engine engine = new Engine { OptimalSpeed = 9, FastestSafeSpeed = 9 };
            new[] { 0, 15, 35, 45, 55, 70, 80, 90, 100, 120 }.CopyTo(engine.FuelConsumption, 0);

            List<string> lines = ComponentInfo.StatLines(Part("Trans-Galactic Drive", "Engine", engine));
            Assert.AreEqual("Engine: optimal speed warp 9, safe up to warp 9", lines[0]);
            Assert.IsFalse(lines.Any(l => l.StartsWith("Uses no fuel")), "warp 1 is free for every engine, so it isn't worth a line");
        }

        [TestCase(220, 100, "Scanner range 220 ly, penetrating 100 ly")]
        [TestCase(275, 0, "Scanner range 275 ly")]
        [TestCase(0, 0, "Scanner range 0 ly: sees only what is at its own location")]
        public void Scanner(int normal, int penetrating, string expected)
        {
            Scanner scanner = new Scanner { NormalScan = normal, PenetratingScan = penetrating };
            Assert.AreEqual(expected, Text(Part("Scanner", "Scanner", scanner)));
        }

        [Test]
        public void StandardMineLayerUsesTheMinefieldRules()
        {
            MineLayer layer = new MineLayer { LayerRate = 50, SafeSpeed = 4, HitChance = MineLayer.StandardHitChance };
            Assert.AreEqual(
                "Mine layer: 50 standard mines a year\n"
                + "Fleets above warp 4: 0.3% chance of a hit per light year, for each warp over\n"
                + "A hit: 100 damage per engine (125 to ram scoops), at least 500 per engine to the fleet (600)",
                Text(Part("Mine Dispenser 50", "Mine Layer", layer)));
        }

        [Test]
        public void HeavyMineLayerTakesItsDamageFromTheKindNotTheData()
        {
            // components.xml's heavy layers say DamagePerEngine 50; the hit model uses 500.
            MineLayer layer = new MineLayer { LayerRate = 110, SafeSpeed = 6, HitChance = MineLayer.HeavyHitChance, DamagePerEngine = 50 };
            Assert.AreEqual(
                "Mine layer: 110 heavy mines a year\n"
                + "Fleets above warp 6: 1% chance of a hit per light year, for each warp over\n"
                + "A hit: 500 damage per engine (600 to ram scoops), at least 2000 per engine to the fleet (2500)",
                Text(Part("Heavy Dispenser 110", "Mine Layer", layer)));
        }

        [Test]
        public void SpeedTrapLayerHasNoDamageLine()
        {
            MineLayer layer = new MineLayer { LayerRate = 20, SafeSpeed = 5, HitChance = MineLayer.SpeedTrapHitChance };
            Assert.AreEqual(
                "Mine layer: 20 speed trap mines a year\n"
                + "Fleets above warp 5: 3.5% chance of a hit per light year, for each warp over",
                Text(Part("Speed Trap 20", "Mine Layer", layer)));
        }

        [Test]
        public void ShipHull()
        {
            Hull hull = new Hull { ArmorStrength = 200, FuelCapacity = 280, BattleInitiative = 3, Modules = new List<HullModule>() };
            hull.Modules.Add(new HullModule(2, 1, 0, "Weapon", null));
            hull.Modules.Add(new HullModule(6, 1, 0, "Mechanical", null));
            hull.Modules.Add(new HullModule(10, 1, 0, "Engine", null));
            hull.Modules.Add(new HullModule(11, 2, 0, "Armor", null));
            hull.Modules.Add(new HullModule(14, 1, 0, "Weapon", null));

            Assert.AreEqual(
                "Armor 200 dp\n"
                + "Fuel capacity 280 mg\n"
                + "Initiative 3\n"
                + "5 slots: Weapon 2, Mechanical 1, Engine 1, Armor 2",
                Text(Part("Destroyer", "Hull", hull)));
        }

        [Test]
        public void FreighterHullShowsCargoButNotItsHoldAsASlot()
        {
            Hull hull = new Hull { ArmorStrength = 25, FuelCapacity = 130, BaseCargo = 70, Modules = new List<HullModule>() };
            hull.Modules.Add(new HullModule(1, 1, 0, "Engine", null));
            hull.Modules.Add(new HullModule(2, 1, 0, "Base Cargo", null));

            Assert.AreEqual("Armor 25 dp\nFuel capacity 130 mg\nCargo 70 kT\n1 slot: Engine 1", Text(Part("Small Freighter", "Hull", hull)));
        }

        [Test]
        public void StarbaseHull()
        {
            Hull hull = new Hull { ArmorStrength = 500, FuelCapacity = 0, DockCapacity = -1, ARMaxPop = 1000, BattleInitiative = 14, Modules = new List<HullModule>() };
            hull.Modules.Add(new HullModule(1, 16, 0, "Weapon", null));
            hull.Modules.Add(new HullModule(2, 1, 0, "Space Dock", null));

            Assert.AreEqual(
                "Armor 500 dp\n"
                + "Dock: builds ships of any mass\n"
                + "Initiative 14\n"
                + "Alternate Reality colonists: up to 1,000,000\n"
                + "1 slot: Weapon 16",
                Text(Part("Space Station", "Hull", hull)));
        }

        [Test]
        public void StarbaseWithALimitedDock()
        {
            Hull hull = new Hull { ArmorStrength = 250, DockCapacity = 200, Modules = new List<HullModule>() };
            StringAssert.Contains("Dock: builds ships up to 200 kT", Text(Part("Space Dock", "Hull", hull)));
        }

        [Test]
        public void FuelTransportHullListsTheHullBeforeItsFuel()
        {
            Component part = Part("Fuel Transport", "Fuel", new Fuel(0, 200));
            part.Properties.Add("Hull", new Hull { ArmorStrength = 5, FuelCapacity = 750, Modules = new List<HullModule>() });

            Assert.AreEqual("Armor 5 dp\nFuel capacity 750 mg\nMakes 200 mg of fuel a year", Text(part));
        }

        [Test]
        public void AntiMatterGenerator()
        {
            Assert.AreEqual("Fuel tank 200 mg\nMakes 50 mg of fuel a year", Text(Part("Anti-matter Generator", "Fuel", new Fuel(200, 50))));
        }

        [Test]
        public void ArmorThatCloaks()
        {
            Component part = Part("Depleted Neutronium", "Cloak", new ProbabilityProperty(25));
            part.Properties.Add("Armor", new IntegerProperty(200));

            Assert.AreEqual("Armor 200 dp\nCloaking 25%", Text(part), "armor comes before cloaking whatever order the properties were added in");
        }

        [TestCase("Shield", "Shield 75 dp")]
        [TestCase("Cargo", "Cargo 75 kT")]
        [TestCase("Mining Robot", "Mines 75 kT of each mineral a year at 100% concentration")]
        public void IntegerProperties(string key, string expected)
        {
            Assert.AreEqual(expected, Text(Part("Part", key, new IntegerProperty(75))));
        }

        [TestCase("Cloak", "Cloaking 35%")]
        [TestCase("Jammer", "Jammer: deflects 35% of torpedoes and missiles")]
        [TestCase("Beam Deflector", "Beam damage taken reduced by 35%")]
        [TestCase("Tachyon Detector", "Enemy cloaking reduced by 35%")]
        public void PercentProperties(string key, string expected)
        {
            Assert.AreEqual(expected, Text(Part("Part", key, new ProbabilityProperty(35))));
        }

        [TestCase(0.5, "Battle speed +0.5")]
        [TestCase(-0.25, "Battle speed -0.25")]
        public void BattleMovement(double value, string expected)
        {
            Assert.AreEqual(expected, Text(Part("Overthruster", "Battle Movement", new DoubleProperty(value))));
        }

        [TestCase("Maneuvering Jet", "Battle speed +0.25")]
        [TestCase("Overthruster", "Battle speed +0.5")]
        public void TheGamesJetsSayHowMuchFasterTheyGo(string partName, string expected)
        {
            Component part = new AllComponents().Fetch(partName);
            Assert.IsNotNull(part, "components.xml has the " + partName);
            Assert.AreEqual(expected, Text(part));
        }

        [Test]
        public void ElectricalParts()
        {
            Assert.AreEqual("Battle computer: initiative +1, torpedoes and missiles miss 20% less often",
                Text(Part("Battle Computer", "Computer", new Computer { Initiative = 1, Accuracy = 20 })));
            Assert.AreEqual("Beam weapons do 10% more damage", Text(Part("Energy Capacitor", "Capacitor", new CapacitorProperty(10))));
            Assert.AreEqual("Energy dampener: movement of every ship in the battle reduced by 1",
                Text(Part("Energy Dampener", "Energy Dampener", new DoubleProperty(1))));
        }

        [TestCase(1, "Terraforms a planet by 1% a year from orbit")]
        [TestCase(-1, "Unterraforms an enemy planet by 1% a year")]
        public void OrbitalAdjuster(int rate, string expected)
        {
            Assert.AreEqual(expected, Text(Part("Adjuster", "Orbital Adjuster", new IntegerProperty(rate))));
        }

        [Test]
        public void Colonizers()
        {
            Assert.AreEqual("Colonization module: can found a colony", Text(Part("Colonization Module", "Colonizer", new Colonizer())));
            Assert.AreEqual("Orbital colonization module: can found a colony", Text(Part("Orbital Construction Module", "Colonizer", new Colonizer { Orbital = true })));
        }

        [Test]
        public void PlanetaryDefenseShowsWhatAHundredCover()
        {
            Assert.AreEqual("Planetary defense: each covers 1%; 100 cover 63.4%", Text(Part("SDI", "Defense", new Defense(1))));
        }

        [TestCase(1, 1, 1.0)]
        [TestCase(1, 100, 63.397)]
        [TestCase(2.4, 40, 62.156)]
        [TestCase(3.8, 80, 95.492)]
        [TestCase(50, 0, 0.0)]
        public void DefenseCoverage(double each, int count, double expected)
        {
            Assert.AreEqual(expected, ComponentInfo.DefenseCoverage(each, count), 0.001);
        }

        [TestCase(-1, 800, "Stargate: safe for ships of any mass, up to 800 ly")]
        [TestCase(100, -1, "Stargate: safe for ships of up to 100 kT, any distance")]
        [TestCase(-1, -1, "Stargate: safe for ships of any mass, any distance")]
        [TestCase(300, 500, "Stargate: safe for ships of up to 300 kT, up to 500 ly")]
        public void Stargate(double mass, double range, string expected)
        {
            Assert.AreEqual(expected, Text(Part("Stargate", "Gate", new Gate { SafeHullMass = mass, SafeRange = range })));
        }

        [Test]
        public void OrbitalAndLimitingParts()
        {
            Assert.AreEqual("Mass driver: flings mineral packets at warp 13", Text(Part("Ultra Driver 13", "Mass Driver", new MassDriver(13))));
            Assert.AreEqual("Mine layers lay 2 times as many mines", Text(Part("Mini Mine Layer", "Mine Layer Efficiency", new DoubleProperty(2))));
            Assert.AreEqual("Fits only the Mini-Colony Ship hull", Text(Part("Settler's Delight", "Hull Affinity", new HullAffinity("Mini-Colony Ship"))));
            Assert.AreEqual("Fits only unarmed ships", Text(Part("Transport Cloaking", "Transport Ships Only", new SimpleProperty())));
            Assert.AreEqual("Dangerous radiation: 70 mR", Text(Part("Radiating Hydro-Ram Scoop", "Radiation", new Radiation(70))));
            Assert.AreEqual("Terraforms gravity by up to 7%, radiation by up to 3%",
                Text(Part("Terraformer", "Terraform", new Terraform { MaxModifiedGravity = 7, MaxModifiedRadiation = 3 })));
        }

        /// <summary>
        /// The game's terraformers read as their names say: "Gravity ±7" moves gravity up to
        /// 7%, "Total ±10" all three up to 10% each. They had no figures at all before.
        /// </summary>
        [TestCase("Gravity \u00b17", "Terraforms gravity by up to 7%")]
        [TestCase("Temp \u00b111", "Terraforms temperature by up to 11%")]
        [TestCase("Radiation \u00b115", "Terraforms radiation by up to 15%")]
        [TestCase("Total \u00b110", "Terraforms gravity, temperature and radiation by up to 10% each")]
        public void TheGamesTerraformersSayWhatTheyMove(string partName, string expected)
        {
            Component part = new AllComponents().Fetch(partName);
            Assert.IsNotNull(part, "components.xml has the " + partName);
            Assert.AreEqual(expected, Text(part));
        }

        [Test]
        public void PartWithNoPropertiesHasNoLines()
        {
            Component part = new Component();
            part.Name = "Total ±3";
            Assert.IsEmpty(ComponentInfo.StatLines(part));
            Assert.IsEmpty(ComponentInfo.StatLines(null));
        }

        [Test]
        public void DescribePutsTheFiguresFirstAndTheDescriptionAfterABlankLine()
        {
            Component part = Part("Chameleon Scanner", "Scanner", new Scanner { NormalScan = 160, PenetratingScan = 45 });
            part.Properties.Add("Cloak", new ProbabilityProperty(20));
            part.Description = "First paragraph.\n\nSecond paragraph.\n";

            Assert.AreEqual(
                "Scanner range 160 ly, penetrating 45 ly\r\nCloaking 20%\r\n\r\nFirst paragraph.\r\n\r\nSecond paragraph.",
                ComponentInfo.Describe(part),
                "a text box needs \\r\\n for each line break; XML hands over bare \\n");
        }

        [Test]
        public void DescribeWithNoDescriptionIsJustTheFigures()
        {
            Component part = Part("Laser", "Weapon", new Weapon { Power = 10, Range = 1, Initiative = 9, Accuracy = 100 });
            part.Description = "\n    ";
            Assert.AreEqual("Beam weapon: power 10, range 1, initiative 9, sweeps 10 mines a year", ComponentInfo.Describe(part));
        }

        [Test]
        public void DescribeWithNoFiguresIsJustTheDescription()
        {
            Component part = new Component();
            part.Description = "Reverse terraforms.";
            Assert.AreEqual("Reverse terraforms.", ComponentInfo.Describe(part));
            Assert.AreEqual(string.Empty, ComponentInfo.Describe(null));
        }

        /// <summary>
        /// Every part in components.xml gets text, and no line falls back to a bare property name.
        /// </summary>
        [Test]
        public void EveryPartInTheGameDescribesEachOfItsProperties()
        {
            AllComponents all = new AllComponents();
            Assert.That(all.GetAll.Count, Is.GreaterThan(200), "components.xml loaded");

            List<string> problems = new List<string>();
            foreach (Component part in all.GetAll.Values)
            {
                List<string> lines = ComponentInfo.StatLines(part);
                if (part.Properties.Count > 0 && lines.Count == 0)
                {
                    problems.Add(part.Name + ": no lines");
                }
                foreach (string key in part.Properties.Keys)
                {
                    if (lines.Contains(key))
                    {
                        problems.Add(part.Name + ": property " + key + " has no description");
                    }
                }
                if (part.Type == ItemType.Weapon || part.Type == ItemType.BeamWeapons || part.Type == ItemType.Torpedoes)
                {
                    if (!lines.Any(l => l.Contains("power")))
                    {
                        problems.Add(part.Name + ": weapon without power");
                    }
                }
                if (part.Type == ItemType.Hull && !lines.Any(l => l.StartsWith("Armor ")))
                {
                    problems.Add(part.Name + ": hull without armor");
                }
            }
            Assert.IsEmpty(problems, string.Join("\n", problems));
        }

        [Test]
        public void TheGamesLaserReadsAsInStars()
        {
            AllComponents all = new AllComponents();
            Component laser = all.Fetch("Laser");
            Assert.IsNotNull(laser);
            StringAssert.StartsWith("Beam weapon: power 10, range 1, initiative 9", ComponentInfo.Describe(laser));
        }

        [Test]
        public void EngineCopyKeepsItsSpeeds()
        {
            Engine engine = new Engine { OptimalSpeed = 6, FastestSafeSpeed = 9, RamScoop = true };
            engine.FuelConsumption[9] = 420;

            Engine copy = (Engine)engine.Clone();
            Assert.AreEqual(6, copy.OptimalSpeed, "optimal speed (the battle speed reads it)");
            Assert.AreEqual(9, copy.FastestSafeSpeed, "fastest safe speed");
            Assert.IsTrue(copy.RamScoop);
            Assert.AreEqual(420, copy.FuelConsumption[9]);
        }

        [Test]
        public void AFetchedEngineKeepsItsSpeeds()
        {
            // AllComponents.Fetch copies the part, so every design's engine is a copy.
            Component fetched = new AllComponents().Fetch("Fuel Mizer");
            Engine engine = (Engine)fetched.Properties["Engine"];
            Assert.AreEqual(6, engine.OptimalSpeed);
            Assert.AreEqual(9, engine.FastestSafeSpeed);
        }

        /// <summary>
        /// The Component Editor's type list shows descriptions; saving a part has to find the
        /// item type again from that text.
        /// </summary>
        [Test]
        public void EveryItemTypeIsFoundFromItsDescriptionOrName()
        {
            foreach (ItemType type in Enum.GetValues(typeof(ItemType)))
            {
                Assert.AreEqual(type, ItemTypeExtensions.FromDescription(type.ToDescription()), type.ToDescription());
                Assert.AreEqual(type, ItemTypeExtensions.FromDescription(type.ToString()), type.ToString());
            }
        }

        [TestCase("Beam Weapons", ItemType.BeamWeapons)]
        [TestCase("Mine Layer", ItemType.MineLayer)]
        [TestCase("Mining Robot", ItemType.MiningRobot)]
        [TestCase("Planetary Installations", ItemType.PlanetaryInstallations)]
        [TestCase("armor", ItemType.Armor)]
        public void EditorTypeNames(string text, ItemType expected)
        {
            Assert.AreEqual(expected, ItemTypeExtensions.FromDescription(text));
        }

        [Test]
        public void UnknownItemTypeIsRefused()
        {
            Assert.Throws<ArgumentException>(() => ItemTypeExtensions.FromDescription("Death Ray"));
        }

        /// <summary>
        /// The Component Editor's restriction summary names each trait from this table, which
        /// had two misspellings and two names in each other's place.
        /// </summary>
        [Test]
        public void TraitNamesMatchTheTraitTables()
        {
            Dictionary<string, string> names = PrimaryTraits.Traits.Concat(SecondaryTraits.Traits).ToDictionary(t => t.Code, t => t.Name);
            names["NRSE"] = names["NRS"]; // the restriction key and the race file code differ

            Assert.AreEqual(AllTraits.TraitKeys.Length, AllTraits.TraitString.Length);
            for (int i = 0; i < AllTraits.TraitKeys.Length; i++)
            {
                string key = AllTraits.TraitKeys[i];
                if (key == "IT")
                {
                    continue; // "Interstellar Traveler" here, "Inter-Stellar Traveller" in the race designer
                }
                Assert.AreEqual(names[key], AllTraits.TraitString[i], key);
            }
        }

        [Test]
        public void MaxiMinerRestrictionNamesOnlyBasicRemoteMining()
        {
            RaceRestriction restriction = new RaceRestriction();
            restriction.SetRestriction("OBRM", RaceAvailability.not_available);
            StringAssert.Contains("'Only Basic Remote Mining'", restriction.ToString());
        }
    }
}
