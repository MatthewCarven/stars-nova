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
    using System.Reflection;
    using System.Xml;

    using Nova.Common;
    using Nova.Common.Commands;
    using Nova.Common.Components;
    using Nova.Server;
    using Nova.Server.NewGame;

    using NUnit.Framework;

    /// <summary>
    /// A Regenerating Shields race's ships have shields 40% stronger than their parts are rated,
    /// and its armour parts give half their armour. The hull's own armour is unchanged.
    /// </summary>
    /// <remarks>
    /// The original game (read as a reference only), FreeStars and craig-stars agree on the rule.
    /// The rounding is the original's: each slot of armour parts is halved and rounded down,
    /// and two fifths of the whole shield total is added, rounded down once.
    /// </remarks>
    [TestFixture]
    public class RegeneratingShieldsTest
    {
        private const ushort Me = 1;
        private const int Id = 1;

        private AllComponents allComponents;

        [OneTimeSetUp]
        public void LoadComponents()
        {
            allComponents = new AllComponents();
        }

        // ---------------------------------------------------------------------
        // The design's figures
        // ---------------------------------------------------------------------

        [TestCase(25, 1, 35)]
        [TestCase(25, 3, 105)]
        [TestCase(40, 1, 56)]
        [TestCase(500, 1, 700)]
        public void ShieldsAreFortyPercentStronger(int shield, int count, int expected)
        {
            ShipDesign design = DesignWith(0, true, Slot(Part(ItemType.Shield, 0, shield), count));

            Assert.AreEqual(expected, design.Shield);
        }

        /// <summary>
        /// Shields of 1 and 2 make 3, and two fifths of 3 rounds down to 1: 4 in all. Rounding
        /// each slot on its own would give 1 + 2 = 3.
        /// </summary>
        [Test]
        public void TheShieldBonusIsRoundedDownOnceOnTheWholeTotal()
        {
            ShipDesign design = DesignWith(
                0,
                true,
                Slot(Part(ItemType.Shield, 0, 1), 1),
                Slot(Part(ItemType.Shield, 0, 2), 1));

            Assert.AreEqual(4, design.Shield);
        }

        [TestCase(50, 1, 25)]
        [TestCase(75, 1, 37)]
        [TestCase(75, 3, 112)]
        [TestCase(1500, 2, 1500)]
        public void ArmourPartsGiveHalfTheirArmour(int armour, int count, int expected)
        {
            ShipDesign design = DesignWith(0, true, Slot(Part(ItemType.Armor, armour, 0), count));

            Assert.AreEqual(expected, design.Armor);
        }

        /// <summary>
        /// Two slots of one 75 each: 37 and 37. Halving the total would give 75.
        /// </summary>
        [Test]
        public void EachSlotOfArmourIsRoundedDownOnItsOwn()
        {
            Component crobmnium = Part(ItemType.Armor, 75, 0);
            ShipDesign design = DesignWith(0, true, Slot(crobmnium, 1), Slot(crobmnium, 1));

            Assert.AreEqual(74, design.Armor);
        }

        [Test]
        public void TheHullsOwnArmourIsNotHalved()
        {
            ShipDesign design = DesignWith(100, true, Slot(Part(ItemType.Armor, 50, 0), 1));

            Assert.AreEqual(125, design.Armor);
        }

        /// <summary>
        /// A Croby Sharmor is a shield with armour: its armour is not halved, its shields are
        /// stronger.
        /// </summary>
        [Test]
        public void AShieldsArmourIsNotHalved()
        {
            ShipDesign design = DesignWith(0, true, Slot(Part(ItemType.Shield, 65, 60), 1));

            Assert.AreEqual(65, design.Armor, "armour");
            Assert.AreEqual(84, design.Shield, "shields");
        }

        /// <summary>
        /// A Fielded Kelarium is armour with shields: its armour is halved and its shields are
        /// stronger.
        /// </summary>
        [Test]
        public void AnArmoursShieldsAreStrongerToo()
        {
            ShipDesign design = DesignWith(0, true, Slot(Part(ItemType.Armor, 175, 50), 1));

            Assert.AreEqual(87, design.Armor, "armour");
            Assert.AreEqual(70, design.Shield, "shields");
        }

        [Test]
        public void WithoutTheTraitThePartsGiveWhatTheyAreRated()
        {
            ShipDesign design = DesignWith(
                100,
                false,
                Slot(Part(ItemType.Armor, 175, 50), 1),
                Slot(Part(ItemType.Shield, 65, 60), 1));

            Assert.AreEqual(100 + 175 + 65, design.Armor, "armour");
            Assert.AreEqual(50 + 60, design.Shield, "shields");
        }

        [Test]
        public void UpdatingAgainOrCopyingKeepsTheTrait()
        {
            ShipDesign design = DesignWith(
                100,
                true,
                Slot(Part(ItemType.Armor, 50, 0), 2),
                Slot(Part(ItemType.Shield, 0, 25), 2));
            design.Icon = new ShipIcon("Large_Freighter0000.png", null);

            design.Update();
            ShipDesign copy = new ShipDesign(design);

            Assert.AreEqual(150, design.Armor, "armour after a second update");
            Assert.AreEqual(70, design.Shield, "shields after a second update");
            Assert.IsTrue(copy.RegeneratingShields, "the copy has the trait");
            Assert.AreEqual(150, copy.Armor, "the copy's armour");
            Assert.AreEqual(70, copy.Shield, "the copy's shields");
        }

        /// <summary>
        /// The real parts, as a Regenerating Shields race fits them.
        /// </summary>
        [TestCase("Tritanium", 1, 25, 0)]
        [TestCase("Crobmnium", 3, 112, 0)]
        [TestCase("Superlatanium", 1, 750, 0)]
        [TestCase("Fielded Kelarium", 1, 87, 70)]
        [TestCase("Croby Sharmor", 2, 130, 168)]
        [TestCase("Mole-skin Shield", 3, 0, 105)]
        [TestCase("Complete Phase Shield", 1, 0, 700)]
        public void TheRealParts(string name, int count, int armour, int shield)
        {
            Component part = allComponents.Fetch(name);
            Assert.IsNotNull(part, "components.xml has the " + name);

            ShipDesign design = DesignWith(0, true, Slot(part, count));

            Assert.AreEqual(armour, design.Armor, name + ": armour");
            Assert.AreEqual(shield, design.Shield, name + ": shields");
        }

        // ---------------------------------------------------------------------
        // Where a design learns its owner's race
        // ---------------------------------------------------------------------

        /// <summary>
        /// A game loads (the console's save, or the player's turn) and the race's designs take
        /// the trait.
        /// </summary>
        [TestCase(false, 45 + 100, 50)]
        [TestCase(true, 45 + 50, 70)]
        public void ARacesDesignsLoadWithItsTrait(bool regenerating, int armour, int shield)
        {
            EmpireData empire = Empire(regenerating);
            ShipDesign design = FrigateOfTritaniumAndMoleSkin();
            empire.Designs.Add(design.Key, design);

            EmpireData loaded = Reload(empire);

            ShipDesign mine = loaded.Designs[design.Key];
            Assert.AreEqual(armour, mine.Armor, "armour");
            Assert.AreEqual(shield, mine.Shield, "shields");
        }

        /// <summary>
        /// A design made in the ship designer reaches the server in the orders, and takes the
        /// race's trait there.
        /// </summary>
        [TestCase(CommandMode.Add)]
        [TestCase(CommandMode.Edit)]
        public void ADesignFromTheOrdersTakesTheRacesTrait(CommandMode mode)
        {
            EmpireData server = Empire(true);
            ShipDesign clients = FrigateOfTritaniumAndMoleSkin();
            if (mode == CommandMode.Edit)
            {
                ShipDesign old = new ShipDesign(clients.Key);
                old.Blueprint = new Component(allComponents.Fetch("Frigate"));
                server.Designs.Add(old.Key, old);
            }

            ICommand command = ThroughTheOrdersFile(new DesignCommand(mode, clients));
            Assert.IsTrue(command.IsValid(server), "the server accepts the design");
            command.ApplyToState(server);

            ShipDesign servers = server.Designs[clients.Key];
            Assert.AreEqual(45 + 50, servers.Armor, "armour");
            Assert.AreEqual(70, servers.Shield, "shields");
        }

        /// <summary>
        /// The designs a race starts the game with (its starbase, scout and colony ship) have
        /// the trait from the start, so the ships built at the start have it too.
        /// </summary>
        [Test]
        public void ARacesFirstDesignsHaveItsTrait()
        {
            EmpireData plain = Empire(false);
            EmpireData regenerating = Empire(true);

            PrepareDesigns(plain);
            PrepareDesigns(regenerating);

            Assert.That(regenerating.Designs.Values.All(design => design.RegeneratingShields), "every first design has the trait");
            Assert.That(plain.Designs.Values.All(design => !design.RegeneratingShields), "no first design of another race has it");

            ShipDesign plainStarbase = plain.Designs.Values.Single(design => design.Name == "Starbase");
            ShipDesign starbase = regenerating.Designs.Values.Single(design => design.Name == "Starbase");
            Assert.That(plainStarbase.Shield, Is.GreaterThan(0), "the starbase has shields");
            Assert.AreEqual(plainStarbase.Shield + (plainStarbase.Shield * 2 / 5), starbase.Shield, "the starbase's shields");
            Assert.That(starbase.Armor, Is.LessThan(plainStarbase.Armor), "the starbase's armour");
        }

        // ---------------------------------------------------------------------
        // Helpers
        // ---------------------------------------------------------------------

        private static Component Part(ItemType type, int armour, int shield)
        {
            Component part = new Component();
            part.Name = "Test " + type + " " + armour + "/" + shield;
            part.Type = type;
            if (armour > 0)
            {
                part.Properties.Add("Armor", new IntegerProperty(armour));
            }
            if (shield > 0)
            {
                part.Properties.Add("Shield", new IntegerProperty(shield));
            }
            return part;
        }

        private static HullModule Slot(Component part, int count)
        {
            return new HullModule { AllocatedComponent = part, ComponentCount = count, ComponentMaximum = count, ComponentType = "Shield or Armor" };
        }

        private static ShipDesign DesignWith(int hullArmour, bool regenerating, params HullModule[] slots)
        {
            Hull hull = new Hull();
            hull.ArmorStrength = hullArmour;
            hull.Modules = new List<HullModule>(slots);

            ShipDesign design = new ShipDesign(1);
            design.Blueprint = new Component();
            design.Blueprint.Properties.Add("Hull", hull);
            design.RegeneratingShields = regenerating;
            design.Update();
            return design;
        }

        private static EmpireData Empire(bool regenerating)
        {
            EmpireData empire = new EmpireData();
            empire.Id = Me;
            if (regenerating)
            {
                empire.Race.Traits.Add("RS");
            }
            return empire;
        }

        /// <summary>
        /// A Frigate (45 armour) with two Tritanium (50 each) and two Mole-skin Shields (25
        /// each), as a player's client makes it: not yet told about the race.
        /// </summary>
        private ShipDesign FrigateOfTritaniumAndMoleSkin()
        {
            Component blueprint = new Component(allComponents.Fetch("Frigate"));
            Hull hull = (Hull)blueprint.Properties["Hull"];
            Assert.AreEqual(45, hull.ArmorStrength, "components.xml's Frigate");
            hull.Modules = new List<HullModule>
            {
                Slot(allComponents.Fetch("Tritanium"), 2),
                Slot(allComponents.Fetch("Mole-skin Shield"), 2),
            };

            ShipDesign design = new ShipDesign(((long)Me << 32) | Id);
            design.Name = "Shielded Frigate";
            design.Owner = Me;
            design.Icon = new ShipIcon("Large_Freighter0000.png", null);   // saving a design writes its icon
            design.Blueprint = blueprint;
            design.Update();
            return design;
        }

        private static EmpireData Reload(EmpireData saved)
        {
            XmlDocument xmldoc = new XmlDocument();
            XmlElement element = saved.ToXml(xmldoc);
            xmldoc.AppendChild(element);
            return new EmpireData(element);
        }

        private static ICommand ThroughTheOrdersFile(ICommand command)
        {
            XmlDocument xmldoc = new XmlDocument();
            xmldoc.AppendChild(command.ToXml(xmldoc));
            return CommandReader.Read(xmldoc.DocumentElement);
        }

        private static void PrepareDesigns(EmpireData empire)
        {
            MethodInfo prepare = typeof(StarMapinitializer).GetMethod("PrepareDesigns", BindingFlags.NonPublic | BindingFlags.Instance);
            Assert.IsNotNull(prepare, "StarMapinitializer.PrepareDesigns");
            prepare.Invoke(new StarMapinitializer(new SimpleServerData()), new object[] { empire, "Test" });
        }
    }
}
