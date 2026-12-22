#region Copyright Notice
// ============================================================================
// Copyright (C) 2008 Ken Reed
// Copyright (C) 2009, 2010 stars-nova
//
// This file is part of Stars-Nova.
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

#region Module Description
// ===========================================================================
// This class defines a weapon component.
// ===========================================================================
#endregion

namespace Nova.Common.Components
{
    #region Using Statements
    using System;
    using System.Xml;
    using Nova.Common;
    #endregion

    /// <summary>
    /// Enumeration of weapon types.
    /// </summary>
    public enum WeaponType
    {
        standardBeam,
        shieldSapper,
        gatlingGun,
        torpedo,
        missile
    }

    /// <summary>
    /// Weapon class.
    /// </summary>
    [Serializable]
    public class Weapon : ComponentProperty
    {
        /// <summary>
        /// A gatling sweeps mines as if its range were this much more.
        /// </summary>
        public const int GatlingSweepRangeBonus = 2;

        public int Power = 0;
        public int Range = 0;
        public int Initiative = 0;
        public int Accuracy = 0;
        public WeaponType Group = WeaponType.standardBeam;

        /// <summary>
        /// How many weapons of this kind this entry stands for. A part is 1; a design's
        /// slot of three lasers is one entry with Count 3 and three times the Power. The
        /// battle engine needs the count to roll each torpedo separately, as Stars! does.
        /// </summary>
        public int Count = 1;

        #region Construction

        /// <summary>
        /// Default constructor.
        /// </summary>
        public Weapon()
        {
            this.Group = WeaponType.standardBeam;
        }

        /// <summary>
        /// Copy constructor.
        /// </summary>
        /// <param name="existing">An existing <see cref="Weapon"/> component.</param>
        public Weapon(Weapon existing)
        {
            this.Power = existing.Power;
            this.Range = existing.Range;
            this.Initiative = existing.Initiative;
            this.Accuracy = existing.Accuracy;
            this.Group = existing.Group;
            this.Count = existing.Count;
        }

        #endregion

        #region Interface ICloneable

        /// <summary>
        /// Implement the ICloneable interface so properties can be cloned.
        /// </summary>
        /// <returns>A clone of this <see cref="Weapon"/>.</returns>
        public override object Clone()
        {
            return new Weapon(this);
        }

        #endregion

        /// <summary>
        /// See if this weapon is of the same type - everything but power must match (power can be added together for weapon groups).
        /// </summary>
        /// <param name="other"></param>
        /// <returns></returns>
        private bool IsSameWeaponType(Weapon other)
        {
            if (Range != other.Range)
            {
                return false;
            }
            if (Initiative != other.Initiative)
            {
                return false;
            }
            if (Accuracy != other.Accuracy)
            {
                return false;
            }
            if (Group != other.Group)
            {
                return false;
            }
            return true;
        }

        #region Operators

        /// <summary>
        /// Polymorphic addition of properties.
        /// </summary>
        /// <param name="op2"></param>
        public override void Add(ComponentProperty op2)
        {
            if (!IsSameWeaponType((Weapon)op2))
            {
                Report.Error("Attempted to add different weapon types.");
                return;
            }
            Power += ((Weapon)op2).Power;
            Count += ((Weapon)op2).Count;
        }

        /// <summary>
        /// Polymorphic multiplication of properties.
        /// </summary>
        /// <param name="scalar"></param>
        public override void Scale(int scalar)
        {
            Power *= scalar;
            Count *= scalar;
        }

        /// <summary>
        /// Provide a way to add properties in the ship design.
        /// only power adds, and this only makes sense if the weapons are the same.
        /// </summary>
        /// <param name="op1">LHS operator.</param>
        /// <param name="op2">RHS operator.</param>
        /// <returns>A single <see cref="Weapon"/> object that represents the stack.</returns>
        public static Weapon operator +(Weapon op1, Weapon op2)
        {
            if (!op1.IsSameWeaponType(op2))
            {
                Report.Error("Attempted to add different weapon types.");
                return op1;
            }
            if (op1.Group != op2.Group)
            {
                Report.Error("Weapon.operator+ Attempted to add weapons of different Groups.");
                return op1;
            }
            Weapon sum = new Weapon(op1);
            sum.Power = op1.Power + op2.Power;
            sum.Count = op1.Count + op2.Count;
            return sum;
        }

        /// <summary>
        /// Operator* to scale (multiply) properties in the ship design.
        /// only power adds, and this only makes sense if the weapons are the same.
        /// </summary>
        /// <param name="op1">The <see cref="Weapon"/> to be scaled.</param>
        /// <param name="scalar">The number of components in the stack.</param>
        /// <returns>A single <see cref="Weapon"/> that represents the stack.</returns>
        public static Weapon operator *(Weapon op1, int scalar)
        {
            Weapon sum = new Weapon(op1);
            sum.Power = op1.Power * scalar;
            sum.Count = op1.Count * scalar;
            return sum;
        }

        #endregion

        #region Load Save Xml

        /// <summary>
        /// Load from Xml.
        /// </summary>
        /// <param name="node">
        /// A node is a "Property" node with Type=="Weapon" in a Nova 
        /// component definition file (xml document).
        /// </param>
        public Weapon(XmlNode node)
        {
            XmlNode subnode = node.FirstChild;
            while (subnode != null)
            {
                try
                {
                    switch (subnode.Name.ToLower())
                    {
                        case "power":
                            Power = int.Parse(subnode.FirstChild.Value, System.Globalization.CultureInfo.InvariantCulture);
                            break;
                        case "range":
                            Range = int.Parse(subnode.FirstChild.Value, System.Globalization.CultureInfo.InvariantCulture);
                            break;
                        case "initiative":
                            Initiative = int.Parse(subnode.FirstChild.Value, System.Globalization.CultureInfo.InvariantCulture);
                            break;
                        case "accuracy":
                            Accuracy = int.Parse(subnode.FirstChild.Value, System.Globalization.CultureInfo.InvariantCulture);
                            break;
                        case "group":
                            switch (subnode.FirstChild.Value.ToLower())
                            {
                                case "standardweapon":
                                    Group = WeaponType.standardBeam;
                                    break;
                                case "shieldsapper":
                                    Group = WeaponType.shieldSapper;
                                    break;
                                case "gatlinggun":
                                    Group = WeaponType.gatlingGun;
                                    break;
                                case "torpedo":
                                    Group = WeaponType.torpedo;
                                    break;
                                case "missile":
                                    Group = WeaponType.missile;
                                    break;
                            }
                            break;
                    }
                }
                catch (Exception e)
                {
                    Report.Error("Error loading weapon component" + Environment.NewLine + e.Message);
                }
                subnode = subnode.NextSibling;
            }
        }

        /// /// <summary>
        /// Save as Xml.
        /// </summary>
        /// <param name="xmldoc">The parent <see cref="XmlDocument"/>.</param>
        /// <returns>An XmlElement representation of the Property.</returns>
        public override XmlElement ToXml(XmlDocument xmldoc)
        {
            XmlElement xmlelProperty = xmldoc.CreateElement("Property");

            // Initiative
            XmlElement xmlelInitiative = xmldoc.CreateElement("Initiative");
            XmlText xmltxtInitiative = xmldoc.CreateTextNode(this.Initiative.ToString(System.Globalization.CultureInfo.InvariantCulture));
            xmlelInitiative.AppendChild(xmltxtInitiative);
            xmlelProperty.AppendChild(xmlelInitiative);
            // Power
            XmlElement xmlelPower = xmldoc.CreateElement("Power");
            XmlText xmltxtPower = xmldoc.CreateTextNode(this.Power.ToString(System.Globalization.CultureInfo.InvariantCulture));
            xmlelPower.AppendChild(xmltxtPower);
            xmlelProperty.AppendChild(xmlelPower);
            // Accuracy
            XmlElement xmlelAccuracy = xmldoc.CreateElement("Accuracy");
            XmlText xmltxtAccuracy = xmldoc.CreateTextNode(this.Accuracy.ToString(System.Globalization.CultureInfo.InvariantCulture));
            xmlelAccuracy.AppendChild(xmltxtAccuracy);
            xmlelProperty.AppendChild(xmlelAccuracy);
            // Range
            XmlElement xmlelRange = xmldoc.CreateElement("Range");
            XmlText xmltxtRange = xmldoc.CreateTextNode(this.Range.ToString(System.Globalization.CultureInfo.InvariantCulture));
            xmlelRange.AppendChild(xmltxtRange);
            xmlelProperty.AppendChild(xmlelRange);
            // Group
            XmlElement xmlelGroup = xmldoc.CreateElement("Group");
            XmlText xmltxtGroup = xmldoc.CreateTextNode(this.Group.ToString());
            xmlelGroup.AppendChild(xmltxtGroup);
            xmlelProperty.AppendChild(xmlelGroup);

            return xmlelProperty;
        }

        #endregion

        #region Properties

        // ============================================================================
        // Classify the various types as either beam or missile. Use weapon.Type to
        //   determine the exact weapon type.
        // ============================================================================

        public bool IsBeam
        {
            get { return Group == WeaponType.standardBeam || Group == WeaponType.shieldSapper || Group == WeaponType.gatlingGun; }
        }

        public bool IsMissile
        {
            get { return Group == WeaponType.torpedo || Group == WeaponType.missile; }
        }

        /// <summary>
        /// The power of one weapon of the entry (Power is the whole entry's).
        /// </summary>
        public int PowerEach
        {
            get { return Count > 0 ? Power / Count : Power; }
        }

        /// <summary>
        /// How many mines this entry sweeps in a year, as in Stars!: a beam sweeps its power
        /// times the square of its range. A gatling sweeps as if its range were
        /// GatlingSweepRangeBonus more (range 2 as range 4), and a starbase's beams reach one
        /// square further, as in battle. Sappers, torpedoes and missiles sweep nothing, and
        /// capacitors don't count. Power is the whole entry's, so a slot of three lasers
        /// sweeps three times what one does.
        /// </summary>
        /// <remarks>
        /// Sources: "Changes to battle for Stars! 2.5" (1996): each beam sweeps damage x
        /// range x range, gatlings as if range 4. FreeStars' Component::GetSweeping and
        /// craig-stars agree; FreeStars also gives the starbase's extra square.
        /// </remarks>
        /// <param name="onStarbase">True if a starbase carries it.</param>
        public int MinesSweptPerYear(bool onStarbase)
        {
            int reach = Range + (onStarbase ? 1 : 0);
            switch (Group)
            {
                case WeaponType.standardBeam:
                    return Power * reach * reach;
                case WeaponType.gatlingGun:
                    reach += GatlingSweepRangeBonus;
                    return Power * reach * reach;
                default:
                    return 0;
            }
        }

        #endregion
    }
}

