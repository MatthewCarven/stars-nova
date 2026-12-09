#region Copyright Notice
// ============================================================================
// Copyright (C) 2008 Ken Reed
// Copyright (C) 2009-2012 The Stars-Nova Project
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
// MERCHANTABILITY or FITNESS FOR A PARTICULAR PURPOSE. See the
// GNU General Public License for more details.
//
// You should have received a copy of the GNU General Public License
// along with this program. If not, see <http://www.gnu.org/licenses/>
// ===========================================================================
#endregion

namespace Nova.Server
{
    using System;

    using Nova.Common;
    using Nova.Common.Components;

    /// <summary>
    /// Class to identify weapon capability and their targets which is sortable by
    /// weapon system initiative.
    /// </summary>
    public class WeaponDetails : IComparable
    {
        public Stack TargetStack;
        public Stack SourceStack;
        public Weapon Weapon;

        /// <summary>
        /// The initiative this weapon fires at: the firing design's (hull and computers)
        /// plus the weapon's own. See BattleEngine.FiringInitiative.
        /// </summary>
        public int Initiative;

        /// <summary>
        /// Sorts the highest initiative first, the order Stars! fires in. This used to
        /// sort by the weapon's own initiative, lowest first.
        /// </summary>
        public int CompareTo(object rightHandSide)
        {
            WeaponDetails rhs = (WeaponDetails)rightHandSide;
            return rhs.Initiative.CompareTo(this.Initiative);
        }

    }
}

