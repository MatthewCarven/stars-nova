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

namespace Nova.Common.Components
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Linq;
    using System.Text;

    /// <summary>
    /// The figures of a part or hull, written out for a player: what the ship designer, the
    /// Design Manager and the Component Editor show beside a part. The text is made from the
    /// part's properties each time, so it can't fall out of step with them; components.xml's
    /// own Description is only for anything the figures don't say.
    /// </summary>
    public static class ComponentInfo
    {
        /// <summary>
        /// Hull cells that aren't slots for parts: the hold and the dock show as the hull's
        /// cargo and dock capacity instead.
        /// </summary>
        private static readonly string[] NotSlots = { "Base Cargo", "Space Dock" };

        /// <summary>
        /// The order properties are described in, so a part's text reads the same every time.
        /// Anything not listed comes after, by name.
        /// </summary>
        private static readonly string[] Order =
        {
            "Hull", "Engine", "Weapon", "Bomb", "Mine Layer", "Armor", "Shield", "Scanner",
            "Cargo", "Fuel", "Cloak", "Jammer", "Computer", "Capacitor", "Beam Deflector",
            "Battle Movement", "Energy Dampener", "Tachyon Detector", "Mining Robot",
            "Orbital Adjuster", "Colonizer", "Defense", "Gate", "Mass Driver", "Terraform",
            "Radiation", "Mine Layer Efficiency", "Hull Affinity", "Transport Ships Only"
        };

        /// <summary>
        /// One line for each thing the part does, in a fixed order. Mass and cost aren't
        /// included: every screen that shows a part has its own boxes for those.
        /// </summary>
        /// <param name="component">The part or hull.</param>
        /// <returns>The lines; none for a part with no properties.</returns>
        public static List<string> StatLines(Component component)
        {
            List<string> lines = new List<string>();
            if (component == null || component.Properties == null)
            {
                return lines;
            }

            IEnumerable<string> keys = Order.Where(k => component.Properties.ContainsKey(k))
                .Concat(component.Properties.Keys.Where(k => !Order.Contains(k)).OrderBy(k => k, StringComparer.Ordinal));
            foreach (string key in keys)
            {
                lines.AddRange(PropertyLines(key, component.Properties[key]));
            }
            return lines;
        }

        /// <summary>
        /// The text a player reads for a part: its figures, then components.xml's description,
        /// if it has one, after a blank line. Line breaks are "\r\n", as a WinForms text box
        /// needs (XML hands the description over with bare "\n").
        /// </summary>
        /// <param name="component">The part or hull.</param>
        public static string Describe(Component component)
        {
            if (component == null)
            {
                return string.Empty;
            }

            StringBuilder text = new StringBuilder();
            text.Append(string.Join("\r\n", StatLines(component)));

            string description = (component.Description ?? string.Empty).Replace("\r\n", "\n").Trim();
            if (description.Length > 0)
            {
                if (text.Length > 0)
                {
                    text.Append("\r\n\r\n");
                }
                text.Append(description.Replace("\n", "\r\n"));
            }
            return text.ToString();
        }

        /// <summary>
        /// The share of attacks a planet's defenses stop, in percent, when each defense covers
        /// percentEach on its own: 1 - (1 - p)^count, as Nova's Defenses does it (and FreeStars:
        /// each defense's DefensePower).
        /// </summary>
        /// <param name="percentEach">The cover of one defense, in percent.</param>
        /// <param name="count">How many defenses the planet has.</param>
        public static double DefenseCoverage(double percentEach, int count)
        {
            double each = Math.Max(0.0, Math.Min(100.0, percentEach)) / 100.0;
            return (1.0 - Math.Pow(1.0 - each, Math.Max(0, count))) * 100.0;
        }

        /// <summary>
        /// The kind of mine a layer lays, read from its hit chance as ShipDesign does.
        /// </summary>
        /// <param name="layer">The mine layer property.</param>
        public static MineType KindOf(MineLayer layer)
        {
            if (layer.HitChance == MineLayer.HeavyHitChance)
            {
                return MineType.Heavy;
            }
            if (layer.HitChance == MineLayer.SpeedTrapHitChance)
            {
                return MineType.SpeedTrap;
            }
            return MineType.Standard;
        }

        private static IEnumerable<string> PropertyLines(string key, ComponentProperty property)
        {
            switch (key)
            {
                case "Hull":
                    return HullLines(property as Hull);
                case "Engine":
                    return EngineLines(property as Engine);
                case "Weapon":
                    return One(WeaponLine(property as Weapon));
                case "Bomb":
                    return One(BombLine(property as Bomb));
                case "Mine Layer":
                    return MineLayerLines(property as MineLayer);
                case "Armor":
                    return One("Armor " + Int(property) + " dp");
                case "Shield":
                    return One("Shield " + Int(property) + " dp");
                case "Scanner":
                    return One(ScannerLine(property as Scanner));
                case "Cargo":
                    return One("Cargo " + Int(property) + " kT");
                case "Fuel":
                    return FuelLines(property as Fuel);
                case "Cloak":
                    return One("Cloaking " + Num(Probability(property)) + "%");
                case "Jammer":
                    return One("Jammer: deflects " + Num(Probability(property)) + "% of torpedoes and missiles");
                case "Computer":
                    return One(ComputerLine(property as Computer));
                case "Capacitor":
                    return One("Beam weapons do " + Num(Capacitor(property)) + "% more damage");
                case "Beam Deflector":
                    return One("Beam damage taken reduced by " + Num(Probability(property)) + "%");
                case "Battle Movement":
                    return One("Battle speed " + Signed(Double(property)));
                case "Energy Dampener":
                    return One("Energy dampener: movement of every ship in the battle reduced by " + Num(Double(property)));
                case "Tachyon Detector":
                    return One("Enemy cloaking reduced by " + Num(Probability(property)) + "%");
                case "Mining Robot":
                    return One("Mines " + Int(property) + " kT of each mineral a year at 100% concentration");
                case "Orbital Adjuster":
                    return One(AdjusterLine(IntValue(property)));
                case "Colonizer":
                    return One(((Colonizer)property).Orbital ? "Orbital colonization module: can found a colony" : "Colonization module: can found a colony");
                case "Defense":
                    return One(DefenseLine(((Defense)property).Value));
                case "Gate":
                    return One(GateLine(property as Gate));
                case "Mass Driver":
                    return One("Mass driver: flings mineral packets at warp " + ((MassDriver)property).Value.ToString(CultureInfo.InvariantCulture));
                case "Terraform":
                    return TerraformLines(property as Terraform);
                case "Radiation":
                    return One("Dangerous radiation: " + Num(((Radiation)property).Value) + " mR");
                case "Mine Layer Efficiency":
                    return One("Mine layers lay " + Num(Double(property)) + " times as many mines");
                case "Hull Affinity":
                    return One("Fits only the " + ((HullAffinity)property).Value + " hull");
                case "Transport Ships Only":
                    return One("Fits only unarmed ships");
                default:
                    return One(key);
            }
        }

        private static IEnumerable<string> HullLines(Hull hull)
        {
            List<string> lines = new List<string>();
            lines.Add("Armor " + hull.ArmorStrength.ToString(CultureInfo.InvariantCulture) + " dp");
            if (!hull.IsStarbase)
            {
                lines.Add("Fuel capacity " + hull.FuelCapacity.ToString(CultureInfo.InvariantCulture) + " mg");
            }
            if (hull.BaseCargo > 0)
            {
                lines.Add("Cargo " + hull.BaseCargo.ToString(CultureInfo.InvariantCulture) + " kT");
            }
            if (hull.DockCapacity < 0)
            {
                lines.Add("Dock: builds ships of any mass");
            }
            else if (hull.DockCapacity > 0)
            {
                lines.Add("Dock: builds ships up to " + hull.DockCapacity.ToString(CultureInfo.InvariantCulture) + " kT");
            }
            if (hull.BattleInitiative > 0)
            {
                lines.Add("Initiative " + hull.BattleInitiative.ToString(CultureInfo.InvariantCulture));
            }
            if (hull.ARMaxPop > 0)
            {
                // The editor enters this in thousands ("Max AR Pop. ... 000"); FreeStars has
                // the same hulls ten times larger in hundreds (Orbital Fort 2500).
                lines.Add("Alternate Reality colonists: up to " + (hull.ARMaxPop * 1000L).ToString("N0", CultureInfo.InvariantCulture));
            }

            string slots = SlotText(hull.Modules);
            if (slots.Length > 0)
            {
                lines.Add(slots);
            }
            return lines;
        }

        /// <summary>
        /// The hull's slots, by type in the order first met, with how many parts each type
        /// takes in all: "7 slots: Weapon 2, Mechanical 1, ...".
        /// </summary>
        private static string SlotText(List<HullModule> modules)
        {
            if (modules == null)
            {
                return string.Empty;
            }

            List<string> types = new List<string>();
            Dictionary<string, int> parts = new Dictionary<string, int>();
            int slots = 0;
            foreach (HullModule module in modules)
            {
                if (module == null || string.IsNullOrEmpty(module.ComponentType) || NotSlots.Contains(module.ComponentType))
                {
                    continue;
                }
                slots++;
                if (!parts.ContainsKey(module.ComponentType))
                {
                    types.Add(module.ComponentType);
                    parts[module.ComponentType] = 0;
                }
                parts[module.ComponentType] += module.ComponentMaximum;
            }
            if (slots == 0)
            {
                return string.Empty;
            }

            return slots.ToString(CultureInfo.InvariantCulture) + (slots == 1 ? " slot: " : " slots: ")
                + string.Join(", ", types.Select(t => t + " " + parts[t].ToString(CultureInfo.InvariantCulture)));
        }

        private static IEnumerable<string> EngineLines(Engine engine)
        {
            List<string> lines = new List<string>();
            string first = "Engine: optimal speed warp " + engine.OptimalSpeed.ToString(CultureInfo.InvariantCulture)
                + ", safe up to warp " + engine.FastestSafeSpeed.ToString(CultureInfo.InvariantCulture);
            if (engine.RamScoop)
            {
                first += ", ram scoop";
            }
            lines.Add(first);

            int free = engine.FreeWarpSpeed;
            if (free > 1)
            {
                lines.Add("Uses no fuel up to warp " + free.ToString(CultureInfo.InvariantCulture));
            }
            lines.Add("Fuel table, warp 1 to 10: " + string.Join(", ", engine.FuelConsumption.Select(f => f.ToString(CultureInfo.InvariantCulture))));
            return lines;
        }

        private static string WeaponLine(Weapon weapon)
        {
            string kind;
            bool aimed = false;
            switch (weapon.Group)
            {
                case WeaponType.shieldSapper:
                    kind = "Shield sapper";
                    break;
                case WeaponType.gatlingGun:
                    kind = "Gatling beam weapon";
                    break;
                case WeaponType.torpedo:
                    kind = "Torpedo";
                    aimed = true;
                    break;
                case WeaponType.missile:
                    kind = "Capital missile";
                    aimed = true;
                    break;
                default:
                    kind = "Beam weapon";
                    break;
            }

            string line = kind + ": power " + weapon.Power.ToString(CultureInfo.InvariantCulture)
                + ", range " + weapon.Range.ToString(CultureInfo.InvariantCulture)
                + ", initiative " + weapon.Initiative.ToString(CultureInfo.InvariantCulture);
            if (aimed || weapon.Accuracy != 100)
            {
                line += ", accuracy " + weapon.Accuracy.ToString(CultureInfo.InvariantCulture) + "%";
            }
            int swept = weapon.MinesSweptPerYear(false);
            if (swept > 0)
            {
                line += ", sweeps " + swept.ToString(CultureInfo.InvariantCulture) + " mines a year";
            }
            return line;
        }

        /// <summary>
        /// The Component Editor's mines-swept figures for a weapon: "Mines swept a year: 496",
        /// then "On a starbase: 775" on a second line, or "Mines swept a year: none" for a
        /// weapon that sweeps nothing (see Weapon.MinesSweptPerYear).
        /// </summary>
        /// <param name="weapon">The weapon, or null for a part with none.</param>
        public static string MinesSweptText(Weapon weapon)
        {
            if (weapon == null)
            {
                return "Mines swept";
            }

            int onShip = weapon.MinesSweptPerYear(false);
            int onStarbase = weapon.MinesSweptPerYear(true);
            if (onShip == 0 && onStarbase == 0)
            {
                return "Mines swept a year: none";
            }

            return "Mines swept a year: " + onShip.ToString(CultureInfo.InvariantCulture)
                + "\r\nOn a starbase: " + onStarbase.ToString(CultureInfo.InvariantCulture);
        }

        private static string BombLine(Bomb bomb)
        {
            List<string> effects = new List<string>();
            if (bomb.PopKill > 0 && bomb.MinimumKill > 0)
            {
                effects.Add("kills " + Num(bomb.PopKill) + "% of a planet's colonists (at least " + bomb.MinimumKill.ToString(CultureInfo.InvariantCulture) + ")");
            }
            else if (bomb.PopKill > 0)
            {
                effects.Add("kills " + Num(bomb.PopKill) + "% of a planet's colonists");
            }
            else if (bomb.MinimumKill > 0)
            {
                effects.Add("kills at least " + bomb.MinimumKill.ToString(CultureInfo.InvariantCulture) + " of a planet's colonists");
            }
            if (bomb.Installations > 0)
            {
                effects.Add("destroys " + bomb.Installations.ToString(CultureInfo.InvariantCulture) + " installations");
            }

            string kind = bomb.IsSmart ? "Smart bomb" : "Bomb";
            if (effects.Count == 0)
            {
                return kind + ": does no damage";
            }
            return kind + ": " + string.Join(" and ", effects) + " a year";
        }

        private static IEnumerable<string> MineLayerLines(MineLayer layer)
        {
            MineType kind = KindOf(layer);
            Minefield field = new Minefield { MineType = kind, SafeSpeed = layer.SafeSpeed };

            List<string> lines = new List<string>();
            lines.Add("Mine layer: " + layer.LayerRate.ToString(CultureInfo.InvariantCulture) + " " + Minefield.KindName(kind) + " mines a year");

            // The chance for one warp over the safe speed is the field's chance per warp.
            double perWarp = field.HitChancePerLightYear(layer.SafeSpeed + 1) * 100.0;
            lines.Add("Fleets above warp " + layer.SafeSpeed.ToString(CultureInfo.InvariantCulture) + ": "
                + Num(perWarp) + "% chance of a hit per light year, for each warp over");

            int damage = field.DamagePerEngine(false);
            if (damage > 0)
            {
                lines.Add("A hit: " + damage.ToString(CultureInfo.InvariantCulture) + " damage per engine ("
                    + field.DamagePerEngine(true).ToString(CultureInfo.InvariantCulture) + " to ram scoops), at least "
                    + field.MinimumFleetDamagePerEngine(false).ToString(CultureInfo.InvariantCulture) + " per engine to the fleet ("
                    + field.MinimumFleetDamagePerEngine(true).ToString(CultureInfo.InvariantCulture) + ")");
            }
            return lines;
        }

        private static string ScannerLine(Scanner scanner)
        {
            if (scanner.NormalScan <= 0 && scanner.PenetratingScan <= 0)
            {
                return "Scanner range 0 ly: sees only what is at its own location";
            }

            string line = "Scanner range " + scanner.NormalScan.ToString(CultureInfo.InvariantCulture) + " ly";
            if (scanner.PenetratingScan > 0)
            {
                line += ", penetrating " + scanner.PenetratingScan.ToString(CultureInfo.InvariantCulture) + " ly";
            }
            return line;
        }

        private static IEnumerable<string> FuelLines(Fuel fuel)
        {
            List<string> lines = new List<string>();
            if (fuel.Capacity > 0)
            {
                lines.Add("Fuel tank " + fuel.Capacity.ToString(CultureInfo.InvariantCulture) + " mg");
            }
            if (fuel.Generation > 0)
            {
                lines.Add("Makes " + fuel.Generation.ToString(CultureInfo.InvariantCulture) + " mg of fuel a year");
            }
            return lines;
        }

        private static string ComputerLine(Computer computer)
        {
            List<string> effects = new List<string>();
            if (computer.Initiative != 0)
            {
                effects.Add("initiative " + Signed(computer.Initiative));
            }
            if (computer.Accuracy > 0)
            {
                // FreeStars: ComputerPower 0.8 for the Battle Computer, "reduces misses by 20%".
                effects.Add("torpedoes and missiles miss " + Num(computer.Accuracy) + "% less often");
            }
            return "Battle computer: " + (effects.Count > 0 ? string.Join(", ", effects) : "no effect");
        }

        private static string AdjusterLine(int rate)
        {
            if (rate < 0)
            {
                return "Unterraforms an enemy planet by " + (-rate).ToString(CultureInfo.InvariantCulture) + "% a year";
            }
            return "Terraforms a planet by " + rate.ToString(CultureInfo.InvariantCulture) + "% a year from orbit";
        }

        private static string DefenseLine(double percentEach)
        {
            return "Planetary defense: each covers " + Num(percentEach) + "%; 100 cover "
                + DefenseCoverage(percentEach, 100).ToString("0.#", CultureInfo.InvariantCulture) + "%";
        }

        private static string GateLine(Gate gate)
        {
            string mass = gate.SafeHullMass < 0 ? "any mass" : "up to " + Num(gate.SafeHullMass) + " kT";
            string range = gate.SafeRange < 0 ? "any distance" : "up to " + Num(gate.SafeRange) + " ly";
            return "Stargate: safe for ships of " + mass + ", " + range;
        }

        private static IEnumerable<string> TerraformLines(Terraform terraform)
        {
            int all = terraform.MaxModifiedGravity;
            if (all > 0 && terraform.MaxModifiedTemperature == all && terraform.MaxModifiedRadiation == all)
            {
                return One("Terraforms gravity, temperature and radiation by up to "
                    + all.ToString(CultureInfo.InvariantCulture) + "% each");
            }

            List<string> parts = new List<string>();
            if (terraform.MaxModifiedGravity > 0)
            {
                parts.Add("gravity by up to " + terraform.MaxModifiedGravity.ToString(CultureInfo.InvariantCulture) + "%");
            }
            if (terraform.MaxModifiedTemperature > 0)
            {
                parts.Add("temperature by up to " + terraform.MaxModifiedTemperature.ToString(CultureInfo.InvariantCulture) + "%");
            }
            if (terraform.MaxModifiedRadiation > 0)
            {
                parts.Add("radiation by up to " + terraform.MaxModifiedRadiation.ToString(CultureInfo.InvariantCulture) + "%");
            }
            if (parts.Count == 0)
            {
                return Enumerable.Empty<string>();
            }
            return One("Terraforms " + string.Join(", ", parts));
        }

        private static IEnumerable<string> One(string line)
        {
            return new[] { line };
        }

        private static int IntValue(ComponentProperty property)
        {
            IntegerProperty integer = property as IntegerProperty;
            return integer == null ? 0 : integer.Value;
        }

        private static string Int(ComponentProperty property)
        {
            return IntValue(property).ToString(CultureInfo.InvariantCulture);
        }

        private static double Double(ComponentProperty property)
        {
            DoubleProperty value = property as DoubleProperty;
            return value == null ? 0 : value.Value;
        }

        private static double Probability(ComponentProperty property)
        {
            ProbabilityProperty value = property as ProbabilityProperty;
            return value == null ? 0 : value.Value;
        }

        private static double Capacitor(ComponentProperty property)
        {
            CapacitorProperty value = property as CapacitorProperty;
            return value == null ? 0 : value.Value;
        }

        private static string Num(double value)
        {
            return value.ToString("0.###", CultureInfo.InvariantCulture);
        }

        private static string Signed(double value)
        {
            return (value > 0 ? "+" : string.Empty) + Num(value);
        }
    }
}
