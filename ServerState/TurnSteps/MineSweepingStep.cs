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

namespace Nova.Server.TurnSteps
{
    using System.Collections.Generic;
    using System.Globalization;
    using System.Linq;

    using Nova.Common;
    using Nova.Common.DataStructures;

    /// <summary>
    /// Armed fleets and starbases sweep the minefields they are in, once a year.
    /// </summary>
    /// <remarks>
    /// As in Stars!:
    /// - Beam weapons sweep: each one its power times the square of its range, a gatling as
    ///   if its range were 2 more, a starbase's beams one square further. Sappers, torpedoes
    ///   and missiles sweep nothing. A fleet's rate is every ship's added up
    ///   (Fleet.MinesSweptPerYear).
    /// - A fleet sweeps every field it ends the year inside, each at its full rate, but a
    ///   speed trap loses only a third of it. A field shrinks only until its edge passes the
    ///   sweeper (Minefield.Sweep). A fleet needn't have stayed still.
    /// - Never your own fields, nor a friend's. Other empires' fields are swept only by a
    ///   fleet whose battle plan would attack that empire: enemies always, neutrals with
    ///   "Enemies and Neutrals" or "Everyone", or the empire a plan names.
    /// - A field swept to nothing is gone. The sweeper's owner and the field's owner each get
    ///   a message for every fleet that swept mines from a field.
    /// It runs once battles are over and the year's mines are laid and have decayed, which is
    /// the Stars! order of events. Sources, read for the rules only: FreeStars (Fleet::SweepMines,
    /// Game::SweepMines, MineField::Sweep, Planet::SweepMines, its rules file's SweepDivisor
    /// and order of events), craig-stars (fleetSweepMines, Minefield.sweep), "Changes to battle
    /// for Stars! 2.5" (1996), and the Stars! help's "Sweeping Minefields" (only neutrals' and
    /// enemies' fields).
    /// </remarks>
    public class MineSweepingStep : ITurnStep
    {
        /// <summary>
        /// The Message type of the reports sent to the players.
        /// </summary>
        public const string MessageType = "Minefield";

        public void Process(ServerData serverState)
        {
            foreach (Fleet fleet in serverState.IterateAllFleets())
            {
                int rate = fleet.MinesSweptPerYear;
                if (rate <= 0)
                {
                    continue;
                }

                EmpireData sweeper = serverState.AllEmpires[fleet.Owner];
                foreach (Minefield field in serverState.AllMinefields.Values)
                {
                    if (!WillSweep(sweeper, fleet, field.Owner))
                    {
                        continue;
                    }

                    int swept = field.Sweep(fleet.Position, rate);
                    if (swept > 0)
                    {
                        Report(serverState, fleet, field, swept);
                    }
                }
            }

            List<long> cleared = serverState.AllMinefields.Values
                .Where(field => field.NumberOfMines <= 0)
                .Select(field => field.Key)
                .ToList();
            foreach (long key in cleared)
            {
                serverState.AllMinefields.Remove(key);
            }
        }

        /// <summary>
        /// Whether a fleet sweeps an empire's minefields: never its own empire's or a friend's;
        /// otherwise only an empire its battle plan would attack.
        /// </summary>
        /// <param name="sweeper">The fleet's owner.</param>
        /// <param name="fleet">The fleet.</param>
        /// <param name="fieldOwner">The Id of the empire that owns the field.</param>
        public static bool WillSweep(EmpireData sweeper, Fleet fleet, ushort fieldOwner)
        {
            if (fieldOwner == sweeper.Id)
            {
                return false;
            }

            // An empire with no report of the other treats it as new games start: an enemy.
            PlayerRelation relation = PlayerRelation.Enemy;
            EmpireIntel report;
            if (sweeper.EmpireReports.TryGetValue(fieldOwner, out report))
            {
                relation = report.Relation;
            }
            if (relation == PlayerRelation.Friend)
            {
                return false;
            }

            BattlePlan plan;
            if (fleet.BattlePlan == null || !sweeper.BattlePlans.TryGetValue(fleet.BattlePlan, out plan))
            {
                plan = new BattlePlan();
            }

            if (plan.TargetId == fieldOwner)
            {
                return true;
            }
            switch (plan.Attack)
            {
                case "Everyone":
                    return true;
                case "Enemies and Neutrals":
                    return relation == PlayerRelation.Enemy || relation == PlayerRelation.Neutral;
                default:
                    return relation == PlayerRelation.Enemy;
            }
        }

        /// <summary>
        /// Tell the sweeper's owner and the field's owner. No Event, as with the hit messages.
        /// </summary>
        private static void Report(ServerData serverState, Fleet fleet, Minefield field, int swept)
        {
            string kind = Minefield.KindName(field.MineType);
            string centre = Number(field.Position.X) + ", " + Number(field.Position.Y);
            string sweptMines = "Fleet " + fleet.Name + " has swept " + Number(swept) + " mines from ";
            bool clearedIt = field.NumberOfMines <= 0;

            string sweeperText = sweptMines + "a " + kind + " minefield centred at " + centre
                + (clearedIt ? ", clearing it." : ".");
            serverState.AllMessages.Add(new Message(fleet.Owner, sweeperText, MessageType, null));

            string ownerText = sweptMines + "your " + kind + " minefield centred at " + centre
                + (clearedIt ? ", clearing it." : ", leaving " + Number(field.NumberOfMines) + ".");
            serverState.AllMessages.Add(new Message(field.Owner, ownerText, MessageType, null));
        }

        private static string Number(int value)
        {
            return value.ToString(CultureInfo.InvariantCulture);
        }
    }
}
