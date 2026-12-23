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
    using Nova.Common;
    using Nova.Common.Components;

    using NUnit.Framework;

    /// <summary>
    /// Hull and part figures in components.xml, as Stars! has them.
    /// </summary>
    /// <remarks>
    /// Every row was checked against two sources: the original game's hull and part tables, and
    /// FreeStars (vkholodkov/freestars, GPL v2: rules/MyModRules.xml). Each row had a figure
    /// wrong or missing in Nova; the comment beside it says which, and what Nova had.
    /// </remarks>
    [TestFixture]
    public class ComponentDataTest
    {
        private AllComponents allComponents;

        [OneTimeSetUp]
        public void LoadComponents()
        {
            allComponents = new AllComponents();
        }

        /// <summary>
        /// A hull's mass, cost (ironium, boranium, germanium, resources), fuel, cargo and armor.
        /// </summary>
        [TestCase("Small Freighter", 25, 12, 0, 17, 20, 130, 70, 25)]            // mass was 255
        [TestCase("Large Freighter", 125, 35, 0, 21, 100, 2600, 1200, 150)]      // mass was 100
        [TestCase("Super Freighter", 175, 45, 0, 21, 125, 8000, 3000, 400)]      // fuel was 10000
        [TestCase("Mini Miner", 80, 25, 0, 6, 50, 210, 0, 130)]                  // fuel was 21
        [TestCase("Meta Morph", 85, 50, 12, 12, 120, 700, 300, 500)]             // armor was 50
        [TestCase("Super Mine Layer", 30, 20, 3, 9, 30, 2200, 0, 1200)]          // ironium was 200
        public void HullFigures(string name, int mass, int ironium, int boranium, int germanium, int resources, int fuel, int cargo, int armor)
        {
            Component component = allComponents.Fetch(name);
            Assert.IsNotNull(component, "components.xml has the " + name);
            Assert.IsTrue(component.Properties.ContainsKey("Hull"), name + " is a hull");
            Hull hull = (Hull)component.Properties["Hull"];

            Assert.Multiple(() =>
            {
                Assert.AreEqual(mass, component.Mass, name + ": mass (kT)");
                AssertCost(component, ironium, boranium, germanium, resources);
                Assert.AreEqual(fuel, hull.FuelCapacity, name + ": fuel (mg)");
                Assert.AreEqual(cargo, hull.BaseCargo, name + ": cargo (kT)");
                Assert.AreEqual(armor, hull.ArmorStrength, name + ": armor");
            });
        }

        /// <summary>
        /// A part's mass and cost (ironium, boranium, germanium, resources).
        /// </summary>
        [TestCase("Maneuvering Jet", 5, 5, 0, 5, 10)]            // mass was 35
        [TestCase("Overthruster", 5, 10, 0, 8, 20)]              // mass was 35
        [TestCase("Beam Deflector", 1, 0, 0, 10, 8)]             // mass was 35
        [TestCase("Super Fuel Tank", 8, 8, 0, 0, 8)]             // mass was 25
        [TestCase("Anti-matter Generator", 10, 8, 3, 3, 10)]     // mass was 0
        [TestCase("LBU-74 Bomb", 45, 1, 33, 12, 14)]                  // mass was 35
        [TestCase("Quick Jump 5", 4, 3, 0, 1, 3)]                     // resources were 2
        [TestCase("Radiating Hydro-Ram Scoop", 10, 3, 2, 9, 8)]       // resources were 12
        [TestCase("Trans-Galactic Super Scoop", 18, 6, 4, 16, 24)]    // mass was 19
        [TestCase("Trans-Galactic Mizer Scoop", 11, 5, 2, 13, 20)]    // mass was 19
        [TestCase("Galaxy Scoop", 8, 4, 2, 9, 12)]                    // mass was 19
        [TestCase("Ferret Scanner", 2, 2, 0, 8, 36)]                  // mass was 3
        [TestCase("Dolphin Scanner", 4, 5, 5, 10, 40)]                // mass was 3
        [TestCase("RNA Scanner", 2, 1, 1, 2, 20)]                     // mass was 5
        [TestCase("Cheetah Scanner", 4, 3, 1, 13, 50)]                // mass was 5
        [TestCase("Cow-hide Shield", 1, 2, 0, 2, 5)]                  // was 2 boranium, no germanium
        [TestCase("Croby Sharmor", 10, 7, 0, 4, 15)]                  // was 3 ironium, 3 germanium, 6 resources
        [TestCase("Stealth Cloak", 2, 2, 0, 2, 5)]                    // resources were 3
        [TestCase("Mine Dispenser 50", 30, 2, 12, 10, 55)]            // mass was 25
        [TestCase("Heavy Dispenser 110", 15, 2, 30, 5, 70)]           // boranium was 20
        [TestCase("Gravity ±11", 0, 0, 0, 0, 100)]               // was missing
        public void PartFigures(string name, int mass, int ironium, int boranium, int germanium, int resources)
        {
            Component component = Fetch(name);

            Assert.Multiple(() =>
            {
                Assert.AreEqual(mass, component.Mass, name + ": mass (kT)");
                AssertCost(component, ironium, boranium, germanium, resources);
            });
        }

        /// <summary>
        /// The tech a part needs: biotechnology, electronics, energy, propulsion, weapons,
        /// construction.
        /// </summary>
        [TestCase("Smart Bomb", 7, 0, 0, 0, 5, 0)]                // biotechnology was electronics
        [TestCase("Neutron Bomb", 10, 0, 0, 0, 10, 0)]            // biotechnology was electronics
        [TestCase("Enriched Neutron Bomb", 12, 0, 0, 0, 15, 0)]   // biotechnology was electronics
        [TestCase("Peerless Bomb", 15, 0, 0, 0, 22, 0)]           // biotechnology was electronics
        [TestCase("Annihilator Bomb", 17, 0, 0, 0, 26, 0)]        // biotechnology was electronics
        [TestCase("Energy Dampener", 0, 0, 14, 8, 0, 0)]          // energy was electronics
        [TestCase("Gravity ±11", 3, 0, 0, 10, 0, 0)]         // was missing
        [TestCase("Gravity ±15", 4, 0, 0, 16, 0, 0)]         // biotechnology was 3
        [TestCase("Super Drvier 7", 0, 0, 9, 0, 0, 0)]            // energy was 7
        public void TechFigures(string name, int biotechnology, int electronics, int energy, int propulsion, int weapons, int construction)
        {
            TechLevel tech = Fetch(name).RequiredTech;

            Assert.Multiple(() =>
            {
                Assert.AreEqual(biotechnology, tech[TechLevel.ResearchField.Biotechnology], name + ": biotechnology");
                Assert.AreEqual(electronics, tech[TechLevel.ResearchField.Electronics], name + ": electronics");
                Assert.AreEqual(energy, tech[TechLevel.ResearchField.Energy], name + ": energy");
                Assert.AreEqual(propulsion, tech[TechLevel.ResearchField.Propulsion], name + ": propulsion");
                Assert.AreEqual(weapons, tech[TechLevel.ResearchField.Weapons], name + ": weapons");
                Assert.AreEqual(construction, tech[TechLevel.ResearchField.Construction], name + ": construction");
            });
        }

        /// <summary>
        /// Who may build a part. The smart and neutron bombs are barred to Inner Strength;
        /// the Energy Dampener is Space Demolition's own. Nova had no restriction on either.
        /// </summary>
        [TestCase("Smart Bomb", "IS", RaceAvailability.not_available)]
        [TestCase("Neutron Bomb", "IS", RaceAvailability.not_available)]
        [TestCase("Enriched Neutron Bomb", "IS", RaceAvailability.not_available)]
        [TestCase("Energy Dampener", "SD", RaceAvailability.required)]
        public void RaceRestrictions(string name, string trait, RaceAvailability availability)
        {
            Assert.AreEqual(availability, Fetch(name).Restrictions.Availability(trait), name + ": " + trait);
        }

        /// <summary>
        /// The Lady Finger Bomb kills 0.6% of the population a bomb (it had 0.2%).
        /// </summary>
        [Test]
        public void TheLadyFingerBombKills06Percent()
        {
            Bomb bomb = (Bomb)Fetch("Lady Finger Bomb").Properties["Bomb"];
            Assert.AreEqual(0.6, bomb.PopKill, 1e-9);
        }

        /// <summary>
        /// The Robber Baron Scanner sees through to 120 ly (it had 110, description and all).
        /// </summary>
        [Test]
        public void TheRobberBaronScannerPenetrates120LightYears()
        {
            Component component = Fetch("Robber Barron Scanner");
            Scanner scanner = (Scanner)component.Properties["Scanner"];

            Assert.AreEqual(120, scanner.PenetratingScan);
            StringAssert.Contains("120 ly", component.Description);
            StringAssert.DoesNotContain("110", component.Description);
        }

        /// <summary>
        /// What share of an attack each planetary defense stops, in percent. Laser Battery
        /// had 25 and Neutron Shield 35.
        /// </summary>
        [TestCase("SDI", 1.0)]
        [TestCase("Missile Battery", 2.0)]
        [TestCase("Laser Battery", 2.4)]
        [TestCase("Planetary Shield", 3.0)]
        [TestCase("Neutron Shield", 3.8)]
        public void DefenseFigures(string name, double percent)
        {
            Defense defense = (Defense)Fetch(name).Properties["Defense"];
            Assert.AreEqual(percent, defense.Value, 1e-9, name);
        }

        /// <summary>
        /// Descriptions say what the part does: the Ferret detects ships up to 185 ly (the text
        /// said 150), and the Croby Sharmor's read "Hello WorldHello World".
        /// </summary>
        [Test]
        public void DescriptionsMatchTheFigures()
        {
            StringAssert.Contains("up to 185 ly", Fetch("Ferret Scanner").Description);
            StringAssert.DoesNotContain("Hello World", Fetch("Croby Sharmor").Description);
        }

        /// <summary>
        /// The Stargate 300/500 sends ships of up to 300 kT up to 500 ly (it had 150 kT and 600 ly).
        /// </summary>
        [Test]
        public void TheStargate300500Takes300KilotonsTo500LightYears()
        {
            Gate gate = (Gate)Fetch("Stargate 300/500").Properties["Gate"];

            Assert.AreEqual(300, gate.SafeHullMass);
            Assert.AreEqual(500, gate.SafeRange);
        }

        /// <summary>
        /// Each terraformer moves the habitability values its name gives (Stars!'s Gravity,
        /// Temp and Radiation Terraform ±3, ±7, ±11 and ±15, and Total Terraform ±3 to ±30, which
        /// moves all three). The parts had no Terraform property at all, so they showed no
        /// figures. Nothing in play reads these yet: terraforming isn't implemented.
        /// </summary>
        [TestCase("Gravity \u00b13", 3, 0, 0)]
        [TestCase("Gravity \u00b17", 7, 0, 0)]
        [TestCase("Gravity \u00b111", 11, 0, 0)]
        [TestCase("Gravity \u00b115", 15, 0, 0)]
        [TestCase("Temp \u00b13", 0, 3, 0)]
        [TestCase("Temp \u00b17", 0, 7, 0)]
        [TestCase("Temp \u00b111", 0, 11, 0)]
        [TestCase("Temp \u00b115", 0, 15, 0)]
        [TestCase("Radiation \u00b13", 0, 0, 3)]
        [TestCase("Radiation \u00b17", 0, 0, 7)]
        [TestCase("Radiation \u00b111", 0, 0, 11)]
        [TestCase("Radiation \u00b115", 0, 0, 15)]
        [TestCase("Total \u00b13", 3, 3, 3)]
        [TestCase("Total \u00b15", 5, 5, 5)]
        [TestCase("Total \u00b17", 7, 7, 7)]
        [TestCase("Total \u00b110", 10, 10, 10)]
        [TestCase("Total \u00b115", 15, 15, 15)]
        [TestCase("Total \u00b120", 20, 20, 20)]
        [TestCase("Total \u00b125", 25, 25, 25)]
        [TestCase("Total \u00b130", 30, 30, 30)]
        public void TerraformerFigures(string name, int gravity, int temperature, int radiation)
        {
            Component component = Fetch(name);
            Assert.IsTrue(component.Properties.ContainsKey("Terraform"), name + " has a Terraform property");
            Terraform terraform = (Terraform)component.Properties["Terraform"];

            Assert.Multiple(() =>
            {
                Assert.AreEqual(gravity, terraform.MaxModifiedGravity, name + ": gravity");
                Assert.AreEqual(temperature, terraform.MaxModifiedTemperature, name + ": temperature");
                Assert.AreEqual(radiation, terraform.MaxModifiedRadiation, name + ": radiation");
            });
        }

        /// <summary>
        /// Every terraformer in components.xml is one of the 20 above, so none is left with
        /// no figures.
        /// </summary>
        [Test]
        public void EveryTerraformerHasItsFigures()
        {
            int count = 0;
            foreach (Component component in allComponents.GetAll.Values)
            {
                if (component.Type == ItemType.Terraforming)
                {
                    count++;
                    Assert.IsTrue(component.Properties.ContainsKey("Terraform"), component.Name + " has a Terraform property");
                }
            }
            Assert.AreEqual(20, count, "terraformers in components.xml");
        }

        /// <summary>
        /// A heavy mine hits each engine for 500 (FreeStars' Heavy ShipDamage, and
        /// MineField.DamagePerEngine). The heavy dispensers said 50, which only the
        /// Component Editor's Mine Layer tab showed: a hit takes its damage from the field.
        /// </summary>
        [TestCase("Heavy Dispenser 50")]
        [TestCase("Heavy Dispenser 110")]
        [TestCase("Heavy Dispenser 200")]
        public void HeavyMinesHitEachEngineFor500(string name)
        {
            MineLayer layer = (MineLayer)Fetch(name).Properties["Mine Layer"];

            Assert.AreEqual(500, layer.DamagePerEngine);
            Assert.AreEqual(600, layer.DamagePerRamScoop);
        }

        /// <summary>
        /// A design picks up a part's mass for every part fitted: a Super Freighter with two
        /// anti-matter generators weighs 175 + 2 x 10 kT. (Nova's generators weighed nothing.)
        /// </summary>
        [Test]
        public void ADesignWeighsItsGenerators()
        {
            Component hullComponent = new Component(allComponents.Fetch("Super Freighter"));
            Hull hull = (Hull)hullComponent.Properties["Hull"];
            Component generator = allComponents.Fetch("Anti-matter Generator");

            HullModule electrical = hull.Modules.Find(module => module.ComponentType.Contains("Electrical"));
            Assert.IsNotNull(electrical, "the Super Freighter has a slot that takes electrical parts");
            electrical.AllocatedComponent = generator;
            electrical.ComponentCount = 2;

            ShipDesign design = new ShipDesign(1);
            design.Name = "Generator Freighter";
            design.Blueprint = hullComponent;
            design.Update();

            Assert.AreEqual(175 + (2 * 10), design.Mass);
        }

        /// <summary>
        /// The jets' battle movement: Maneuvering Jet +0.25, Overthruster +0.5 (FreeStars'
        /// SpeedBonus; craig-stars' MovementBonus of 1 and 2 quarters). Both were 0.
        /// </summary>
        [TestCase("Maneuvering Jet", 0.25)]
        [TestCase("Overthruster", 0.5)]
        public void JetFigures(string name, double movement)
        {
            Component jet = Fetch(name);

            Assert.IsTrue(jet.Properties.ContainsKey("Battle Movement"), name + " has a Battle Movement property");
            Assert.AreEqual(movement, ((DoubleProperty)jet.Properties["Battle Movement"]).Value);
        }

        /// <summary>
        /// A Frigate with a Long Hump 6 moves faster in battle with two jets in its general
        /// purpose slot: 0.5 faster with maneuvering jets, 1.0 with overthrusters. It stays
        /// under 70 kT, so the jets' own mass slows it by nothing.
        /// </summary>
        [TestCase("Maneuvering Jet", 0.5)]
        [TestCase("Overthruster", 1.0)]
        public void TwoJetsSpeedUpAFrigate(string jetName, double faster)
        {
            ShipDesign plain = Frigate(null, 0);
            ShipDesign jetted = Frigate(jetName, 2);

            Assert.AreEqual(plain.BattleSpeed + faster, jetted.BattleSpeed);
        }

        /// <summary>
        /// Each engine's ideal speed, which sets a ship's battle speed. FreeStars' BattleSpeed
        /// and craig-stars' IdealSpeed agree on every one. Only the five warp 10 engines reach
        /// 10 (the original names them); the Trans-Galactic Super Scoop said 10, and is 9.
        /// </summary>
        [TestCase("Quick Jump 5", 5)]
        [TestCase("Long Hump 6", 6)]
        [TestCase("Settler's Delight", 6)]
        [TestCase("Fuel Mizer", 6)]
        [TestCase("Radiating Hydro-Ram Scoop", 6)]
        [TestCase("Daddy Long Legs 7", 7)]
        [TestCase("Sub-Galactic Fuel Scoop", 7)]
        [TestCase("Alpha Drive 8", 8)]
        [TestCase("Trans-Galactic Fuel Scoop", 8)]
        [TestCase("Trans-Galactic Drive", 9)]
        [TestCase("Trans-Galactic Super Scoop", 9)]    // was 10
        [TestCase("Interspace 10", 10)]
        [TestCase("Trans-Star 10", 10)]
        [TestCase("Trans-Galactic Mizer Scoop", 10)]
        [TestCase("Galaxy Scoop", 10)]
        public void EngineIdealSpeeds(string name, int idealSpeed)
        {
            Assert.AreEqual(idealSpeed, ((Engine)Fetch(name).Properties["Engine"]).OptimalSpeed);
        }

        /// <summary>
        /// A Frigate's battle speed, as Stars! has it. With a Long Hump 6 it weighs 17 kT and
        /// moves 1 a round (Nova said 0.5); two overthrusters take it to 2. Three Mine
        /// Dispenser 80s take it to 107 kT, a quarter slower.
        /// </summary>
        [TestCase(null, 0, 17, 1.0)]
        [TestCase("Overthruster", 2, 27, 2.0)]
        [TestCase("Mine Dispenser 80", 3, 107, 0.75)]
        public void AFrigatesBattleSpeed(string partName, int count, int mass, double speed)
        {
            ShipDesign design = Frigate(partName, count);

            Assert.AreEqual(mass, design.Mass);
            Assert.AreEqual(speed, design.BattleSpeed);
        }

        /// <summary>
        /// A Small Freighter with a Long Hump 6 weighs 34 kT and moves 1 a round; full, with
        /// 70 kT of cargo, it weighs 104 kT and moves 3/4.
        /// </summary>
        [Test]
        public void AFullSmallFreighterIsSlower()
        {
            Component hullComponent = new Component(Fetch("Small Freighter"));
            HullModule engine = ((Hull)hullComponent.Properties["Hull"]).Modules.Find(module => module.ComponentType == "Engine");
            engine.AllocatedComponent = Fetch("Long Hump 6");
            engine.ComponentCount = 1;

            ShipDesign design = new ShipDesign(1);
            design.Name = "Test Freighter";
            design.Blueprint = hullComponent;
            design.Update();

            Assert.AreEqual(34, design.Mass);
            Assert.AreEqual(1.0, design.BattleSpeed, "empty");
            Assert.AreEqual(0.75, design.GetBattleSpeed(70, false), "full");
        }

        /// <summary>
        /// The Energy Dampener slows every ship in the battle by a square a round (FreeStars'
        /// Dampener of 1, craig-stars' ReduceMovement of 4 quarters, the original's 4 steps),
        /// and a Frigate carrying one brings that square into the battle. Nova's design
        /// totals dropped it.
        /// </summary>
        [Test]
        public void AFrigatesDampenerSlowsTheBattleASquare()
        {
            Assert.AreEqual(1.0, ((DoubleProperty)Fetch("Energy Dampener").Properties["Energy Dampener"]).Value, "the part");
            Assert.AreEqual(1.0, Frigate("Energy Dampener", 1).Dampener, "a Frigate carrying it");
            Assert.AreEqual(0.0, Frigate(null, 0).Dampener, "a Frigate without");
        }

        /// <summary>
        /// A Frigate with a Long Hump 6, and the given number of a part in its general purpose slot.
        /// </summary>
        private ShipDesign Frigate(string partName, int count)
        {
            Component hullComponent = new Component(Fetch("Frigate"));
            Hull hull = (Hull)hullComponent.Properties["Hull"];

            HullModule engine = hull.Modules.Find(module => module.ComponentType == "Engine");
            engine.AllocatedComponent = Fetch("Long Hump 6");
            engine.ComponentCount = 1;

            if (partName != null)
            {
                HullModule general = hull.Modules.Find(module => module.ComponentType == "General Purpose");
                general.AllocatedComponent = Fetch(partName);
                general.ComponentCount = count;
            }

            ShipDesign design = new ShipDesign(1);
            design.Name = "Jet Frigate";
            design.Blueprint = hullComponent;
            design.Update();
            return design;
        }

        private Component Fetch(string name)
        {
            Component component = allComponents.Fetch(name);
            Assert.IsNotNull(component, "components.xml has the " + name);
            return component;
        }

        private static void AssertCost(Component component, int ironium, int boranium, int germanium, int resources)
        {
            Assert.AreEqual(ironium, component.Cost.Ironium, component.Name + ": ironium");
            Assert.AreEqual(boranium, component.Cost.Boranium, component.Name + ": boranium");
            Assert.AreEqual(germanium, component.Cost.Germanium, component.Name + ": germanium");
            Assert.AreEqual(resources, component.Cost.Energy, component.Name + ": resources");
        }
    }
}
