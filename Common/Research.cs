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
// A class with static methods for handling research.
// ===========================================================================
#endregion

namespace Nova.Common
{
    using System;
    using System.Collections;

    public class Research
    {
        /// <summary>
        /// Base research costs (in resources) to advance a field to the given level,
        /// before the per-tech-level surcharge and the race cost factor are applied.
        /// Faithful copy of the original binary's <c>rglTechCost[]</c> table
        /// (research.c in sirgwain/stars-decompile). The index is the 1-based target
        /// level, so index 0 is unused. It follows a Fibonacci series up to level 12,
        /// then levels out so the highest levels stay affordable.
        /// </summary>
        private static readonly int[] TechLevelBaseCost =
        {
            0,     50,    80,    130,   210,   340,   550,   890,   1440,  2330,
            3770,  6100,  9870,  13850, 18040, 22440, 27050, 31870, 36900, 42140,
            47590, 53250, 59120, 65200, 71490, 77990, 84700
        };

        /// <summary>
        /// Return the total energy cost for researching a level, faithfully matching
        /// the original Stars! GetTechLevelCost:
        /// <para>
        /// baseCost = rglTechCost[level] + (sum of all six fields' tech levels) * 10
        /// </para>
        /// then the race cost factor is applied (cheap /2, normal x1, expensive x1.75).
        /// </summary>
        /// <param name="field">The field being researched.</param>
        /// <param name="race">The researching race.</param>
        /// <param name="totalLevels">Current tech levels in all fields.</param>
        /// <param name="level">The 1-based level to be researched.</param>
        /// <returns>The energy cost to reach that level.</returns>
        public static int Cost(TechLevel.ResearchField field, Race race, TechLevel totalLevels, int level)
        {
            // 10 resources per tech level already achieved across all six fields.
            int techAdjustment = 0;

            foreach (int levelAttained in totalLevels)
            {
                techAdjustment += levelAttained * 10;
            }

            int baseCost = GetBaseCost(level) + techAdjustment;
            int costFactor = race.ResearchCosts[field];

            // Faithful to the original: cheap (50) = /2, normal (100) = x1,
            // expensive (175, or the deprecated 150) = 2*L - (L>>2), i.e. x1.75.
            if (costFactor == 50)
            {
                return baseCost / 2;
            }
            if (costFactor == 175 || costFactor == 150)
            {
                return baseCost + baseCost - (baseCost >> 2);
            }
            return baseCost;
        }

        /// <summary>
        /// Look up the base cost (no surcharge, normal cost) to research a level,
        /// clamping out-of-range levels to the nearest valid entry.
        /// </summary>
        private static int GetBaseCost(int level)
        {
            if (level < 1)
            {
                return 0;
            }
            if (level >= TechLevelBaseCost.Length)
            {
                return TechLevelBaseCost[TechLevelBaseCost.Length - 1];
            }
            return TechLevelBaseCost[level];
        }
    }
}
