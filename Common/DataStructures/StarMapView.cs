#region Copyright Notice
// ============================================================================
// Copyright (C) 2008 Ken Reed
// Copyright (C) 2009-2012, 2026 The Stars-Nova Project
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

#region Module Description
// ===========================================================================
// What the star map shows an empire, kept out of the WinForms control so it can
// be tested: which objects a click finds, whose fleet a fleet is, and which
// planets get a ring for fleets in orbit. The click search came from StarMap
// (FindNearObjects and its sorter) unchanged.
// ===========================================================================
#endregion

namespace Nova.Common
{
    using System;
    using System.Collections.Generic;

    using Nova.Common.DataStructures;

    /// <summary>
    /// Whose fleets orbit a planet, for the ring the star map draws around it.
    /// </summary>
    [Flags]
    public enum OrbitRing
    {
        None = 0,
        Yours = 1,
        Others = 2,
    }

    /// <summary>
    /// What the star map shows an empire.
    /// </summary>
    public static class StarMapView
    {
        /// <summary>
        /// The planets and fleets near a position: every planet the empire has a report on,
        /// and every fleet it can see (its own and others', wherever they are) except
        /// starbases. Planets come first, then fleets, each by name. A shift-click waypoint
        /// snaps to the first of these.
        /// </summary>
        /// <param name="empire">The empire looking at the map.</param>
        /// <param name="position">The point clicked, in map coordinates.</param>
        public static List<Mappable> NearObjects(EmpireData empire, NovaPoint position)
        {
            List<Mappable> nearObjects = new List<Mappable>();

            foreach (FleetIntel report in empire.FleetReports.Values)
            {
                if (!report.IsStarbase)
                {
                    if (PointUtilities.IsNear(report.Position, position))
                    {
                        nearObjects.Add(report);
                    }
                }
            }

            foreach (StarIntel report in empire.StarReports.Values)
            {
                if (PointUtilities.IsNear(report.Position, position))
                {
                    nearObjects.Add(report);
                }
            }

            nearObjects.Sort(ItemSorter);
            return nearObjects;
        }

        /// <summary>
        /// The minefields whose centre is near a position, by name. They aren't in
        /// <see cref="NearObjects"/>, so a waypoint never targets one.
        /// </summary>
        /// <param name="minefields">The minefields on the map.</param>
        /// <param name="position">The point clicked, in map coordinates.</param>
        public static List<Mappable> NearMinefields(IEnumerable<Minefield> minefields, NovaPoint position)
        {
            List<Mappable> near = new List<Mappable>();
            foreach (Minefield minefield in minefields)
            {
                if (PointUtilities.IsNear(minefield.Position, position))
                {
                    near.Add(minefield);
                }
            }

            near.Sort((x, y) => string.Compare(x.Name, y.Name, StringComparison.Ordinal));
            return near;
        }

        /// <summary>
        /// What clicking again and again on one spot steps through, and what the
        /// right-click list offers: the planets and fleets there, then the minefields. A
        /// mine layer sitting at its field's centre is picked before the field.
        /// </summary>
        /// <param name="empire">The empire looking at the map.</param>
        /// <param name="minefields">The minefields on the map.</param>
        /// <param name="position">The point clicked, in map coordinates.</param>
        public static List<Mappable> SelectionCycle(EmpireData empire, IEnumerable<Minefield> minefields, NovaPoint position)
        {
            List<Mappable> cycle = NearObjects(empire, position);
            cycle.AddRange(NearMinefields(minefields, position));
            return cycle;
        }

        /// <summary>
        /// Who owns something, as the player should read it: "You" for the empire's own,
        /// otherwise the owner's race name. Two empires can share a race name (an AI
        /// playing the stock Humanoid against a player's own Humanoids), so the empire's
        /// own things never show its race name here.
        /// </summary>
        /// <param name="empire">The empire looking at the map.</param>
        /// <param name="owner">The owner's empire id.</param>
        public static string OwnerName(EmpireData empire, ushort owner)
        {
            if (owner == empire.Id)
            {
                return "You";
            }

            if (owner == Global.Nobody)
            {
                return "Nobody";
            }

            return RaceNameOf(empire, owner) ?? "Unknown empire";
        }

        /// <summary>
        /// A fleet's name with its owner: "Scout #1 (yours)" or "Large Freighter #10
        /// (Humanoid)". Every empire numbers its own fleets, so names repeat across empires.
        /// </summary>
        /// <param name="empire">The empire looking at the map.</param>
        /// <param name="report">The fleet.</param>
        public static string FleetLabel(EmpireData empire, FleetIntel report)
        {
            if (report.Owner == empire.Id)
            {
                return report.Name + " (yours)";
            }

            return report.Name + " (" + (RaceNameOf(empire, report.Owner) ?? "unknown empire") + ")";
        }

        /// <summary>
        /// Another empire's race name from the empire's reports, or null if it has none.
        /// </summary>
        private static string RaceNameOf(EmpireData empire, ushort owner)
        {
            EmpireIntel report;
            if (empire.EmpireReports.TryGetValue(owner, out report) && !string.IsNullOrEmpty(report.RaceName))
            {
                return report.RaceName;
            }

            return null;
        }

        /// <summary>
        /// The planets with fleets in orbit, and whose they are. The map doesn't draw a
        /// fleet in orbit (only fleets in space get a triangle), so this ring is the only
        /// sign of one. Starbases have their own mark and don't count.
        /// </summary>
        /// <param name="empire">The empire looking at the map.</param>
        /// <returns>Each planet (by name) with fleets in orbit, and whose.</returns>
        public static Dictionary<string, OrbitRing> OrbitRings(EmpireData empire)
        {
            Dictionary<NovaPoint, string> starAt = new Dictionary<NovaPoint, string>();
            foreach (StarIntel star in empire.StarReports.Values)
            {
                starAt[new NovaPoint(star.Position)] = star.Name;
            }

            Dictionary<string, OrbitRing> rings = new Dictionary<string, OrbitRing>();
            foreach (FleetIntel report in empire.FleetReports.Values)
            {
                if (!report.InOrbit || report.IsStarbase)
                {
                    continue;
                }

                string star;
                if (!starAt.TryGetValue(report.Position, out star))
                {
                    continue;
                }

                OrbitRing ring;
                rings.TryGetValue(star, out ring);
                rings[star] = ring | (report.Owner == empire.Id ? OrbitRing.Yours : OrbitRing.Others);
            }

            return rings;
        }

        /// <summary>
        /// Planets before fleets, and each kind by name.
        /// </summary>
        private static int ItemSorter(Item x, Item y)
        {
            if (x.Type == y.Type)
            {
                return x.Name.CompareTo(y.Name);
            }

            switch (x.Type)
            {
                case ItemType.StarIntel:
                    return y.Type == ItemType.FleetIntel ? -1 : 0;
                case ItemType.FleetIntel:
                    return y.Type == ItemType.StarIntel ? 1 : 0;
                default:
                    return x.Name.CompareTo(y.Name);
            }
        }
    }
}
