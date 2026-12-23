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
        /// The highest level a field can reach.
        /// </summary>
        public const int MaxLevel = 26;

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
        /// Return the resources still to be spent on a field to reach its next level.
        /// </summary>
        /// <param name="field">The field being researched.</param>
        /// <param name="empire">The researching empire.</param>
        /// <returns>The resources needed, or 0 if the field is at its highest level.</returns>
        public static int Remaining(TechLevel.ResearchField field, EmpireData empire)
        {
            int level = empire.ResearchLevels[field];
            if (level >= MaxLevel)
            {
                return 0;
            }

            int cost = Cost(field, empire.Race, empire.ResearchLevels, level + 1);
            return Math.Max(0, cost - empire.ResearchResources[field]);
        }

        /// <summary>
        /// Return the field an empire's research goes into: the one it chose (Energy if it
        /// chose none) or, once that is at its highest level, its lowest field.
        /// </summary>
        /// <param name="topics">The chosen field has a 1.</param>
        /// <param name="levels">Current tech levels in all fields.</param>
        /// <returns>The field, or null if every field is at its highest level.</returns>
        public static TechLevel.ResearchField? FieldToStudy(TechLevel topics, TechLevel levels)
        {
            // TODO: Implement a proper hierarchy of research ("next research field") system.
            TechLevel.ResearchField chosen = TechLevel.ResearchField.Energy;
            TechLevel.ResearchField lowest = TechLevel.FirstField;
            bool found = false;

            foreach (TechLevel.ResearchField field in Enum.GetValues(typeof(TechLevel.ResearchField)))
            {
                if (!found && topics[field] == 1)
                {
                    chosen = field;
                    found = true;
                }
                if (levels[field] < levels[lowest])
                {
                    lowest = field;
                }
            }

            if (levels[chosen] < MaxLevel)
            {
                return chosen;
            }
            if (levels[lowest] < MaxLevel)
            {
                return lowest;
            }
            return null;
        }

        /// <summary>
        /// Convert a field's research from a game saved when a level didn't use up what it
        /// cost. Such a game holds everything ever spent on the field, so keep only what was
        /// spent beyond its current level, at the prices of the time.
        /// </summary>
        /// <param name="field">The field to convert.</param>
        /// <param name="race">The researching race.</param>
        /// <param name="levels">Current tech levels in all fields.</param>
        /// <param name="everSpent">All the resources ever spent on the field.</param>
        /// <returns>The resources spent towards the field's next level.</returns>
        public static int SpentSinceLastLevel(TechLevel.ResearchField field, Race race, TechLevel levels, int everSpent)
        {
            int level = levels[field];
            if (level >= MaxLevel)
            {
                return 0;
            }
            if (level < 1)
            {
                return everSpent;
            }

            // Those prices were ten times the Fibonacci series, from its 6th number (level 1),
            // with the same surcharge as now and the race's cost as a percentage.
            int previous = 5;
            int price = 8;
            for (int i = 1; i < level; i++)
            {
                int next = previous + price;
                previous = price;
                price = next;
            }

            int attained = 0;
            foreach (int levelAttained in levels)
            {
                attained += levelAttained;
            }

            long paid = ((price + (long)attained) * 10 * race.ResearchCosts[field]) / 100;
            return (int)Math.Max(0, everSpent - paid);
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
