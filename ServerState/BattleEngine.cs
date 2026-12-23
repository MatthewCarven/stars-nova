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
    using System.Collections.Generic;
    using System.Drawing;
    using System.Linq;

    using Nova.Common;
    using Nova.Common.Components;
    using Nova.Common.DataStructures;
    using Nova.Server;

    /// <summary>
    /// Deal with combat between races.
    /// </summary>
    public class BattleEngine
    {
        /// <summary>
        /// The highest initiative a weapon can fire at (the original game's limit).
        /// </summary>
        public const int MaxInitiative = 63;

        /// <summary>
        /// The most jammers can cut a torpedo's chance to hit, in percent (the original game's limit).
        /// </summary>
        public const int MaxJamming = 95;

        /// <summary>
        /// The most capacitors can raise beam damage to, in percent of the beams' power
        /// (the original game's limit).
        /// </summary>
        public const int MaxCapacitorPercent = 255;

        /// <summary>
        /// Above this many torpedoes in one salvo, the hits are worked out from the hit
        /// chance rather than rolled one by one (as in the original game).
        /// </summary>
        public const int MaxTorpedoesRolled = 200;

        /// <summary>
        /// Allowance for rounding when a percentage held as a double is cut to whole percent.
        /// </summary>
        private const double Epsilon = 1e-9;

        private readonly Random random;
        private readonly int movementPhasesPerRound = 3;
        private readonly int maxBattleRounds = 16;
        // The above table as a 2d lookup. Note round 8 moved to the first postion as we use battleRound % 8.
        private readonly int[,] movementTable = new int[,] 
        {
            {
                0, 1, 0, 1, 0, 1, 0, 1
            },
            {
                1, 1, 1, 0, 1, 1, 1, 0
            },
            {
                1, 1, 1, 1, 1, 1, 1, 1
            },
            {
                1, 2, 1, 1, 1, 2, 1, 1
            },
            {
                1, 2, 1, 2, 1, 2, 1, 2
            },
            {
                2, 2, 2, 1, 2, 2, 2, 1
            },
            {
                2, 2, 2, 2, 2, 2, 2, 2
            },
            {
                2, 3, 2, 2, 2, 3, 2, 2
            },
            {
                2, 3, 2, 3, 2, 3, 2, 3
            }
        };


        private ServerData serverState;
        private BattleReport battle;

        /// <summary>
        /// Used to generate fleet id numbers for battle stacks.
        /// </summary>
        private uint stackId;

        private int battleRound = 0;

        /// <summary>
        /// Creates a new battle engine.
        /// </summary>
        /// <param name="serverState">
        /// A <see cref="ServerState"/> which holds the state of the game.
        /// </param>
        /// <param name="battleReport">
        /// A <see cref="BattleReport"/> onto which to write the battle results when the
        /// steps are driven one by one; <see cref="Run"/> starts a new report for each battle.
        /// </param>
        public BattleEngine(ServerData serverState, BattleReport battleReport)
            : this(serverState, battleReport, new Random())
        {
        }

        /// <summary>
        /// Creates a new battle engine with the given dice (torpedo hits), so a test can
        /// script them.
        /// </summary>
        public BattleEngine(ServerData serverState, BattleReport battleReport, Random random)
        {
            this.serverState = serverState;
            this.battle = battleReport;
            this.random = random ?? new Random();
        }

        /// <summary>
        /// Deal with any fleet battles. How the battle engine in Stars! works is
        /// documented in the Stars! FAQ (a copy is included in the documentation).
        /// </summary>
        public void Run()
        {
            // Determine the positions of any potential battles. For a battle to
            // take place 2 or more fleets must be at the same location.

            List<List<Fleet>> potentialBattles = DetermineCoLocatedFleets();

            // If there are no co-located fleets then there are no fleets at all
            // so there is nothing more to do so we can give up here.

            if (potentialBattles.Count == 0)
            {
                return;
            }

            // Eliminate potential battle locations where there is only one race
            // present.

            List<List<Fleet>> engagements = EliminateSingleRaces(potentialBattles);

            // Again this could result in an empty array. If so, give up here.

            if (engagements.Count == 0)
            {
                return;
            }

            // We now have a list of every collection of fleets of more than one
            // race at the same location. Run through each possible combat zone,
            // build the fleet stacks and invoke the battle at each location
            // between any enemies.

            foreach (List<Fleet> battlingFleets in engagements)
            {
                List<Stack> battlingStacks = GenerateStacks(battlingFleets);

                // If no targets get selected (for whatever reason) then there is
                // no battle here, so go on to the next place. (This returned,
                // which skipped every battle after it that turn.)

                if (SelectTargets(battlingStacks) == 0)
                {
                    continue;
                }

                // Each battle has a report of its own: the players' messages and
                // report lists hold it. (One report for every battle of the turn
                // put them all at the last battle's place, and told a player of
                // battles they weren't in.)
                battle = new BattleReport();

                stackId = 0;
                Fleet sample = battlingFleets.First() as Fleet;

                if (sample.InOrbit != null)
                {
                    battle.Location = sample.InOrbit.Name;
                }
                else
                {
                    battle.Location = "coordinates " + sample.Position.ToString();
                }

                PositionStacks(battlingStacks);

                // Copy the full list of stacks into the battle report. We need a
                // full list to start with as the list in the battle engine will
                // get depleted during the battle and may not (and most likely will
                // not) be fully populated by the time we Serialize the
                // report. Ensure we take a copy at this point as the "real" stack
                // will mutate as processing proceeds and even ships may vanish.
                                
                foreach (Stack stack in battlingStacks)
                {
                    battle.Stacks[stack.Key] = new Stack(stack);
                }

                DoBattle(battlingStacks);
                
                ReportBattle();
            }
        }

        /// <summary>
        /// Determine the positions of any potential battles where the number of fleets
        /// is more than one (this scan could be more efficient but this is easier to
        /// read). 
        /// </summary>
        /// <returns>A list of all lists of co-located fleets.</returns>
        public List<List<Fleet>> DetermineCoLocatedFleets()
        {
            List<List<Fleet>> allColocatedFleets = new List<List<Fleet>>();
            Dictionary<long, bool> fleetDone = new Dictionary<long, bool>();
            
            foreach (Fleet fleetA in serverState.IterateAllFleets())
            {
                if (fleetDone.ContainsKey(fleetA.Key))
                {
                    continue;
                }

                List<Fleet> coLocatedFleets = new List<Fleet>();

                foreach (Fleet fleetB in serverState.IterateAllFleets())
                {
                    if (fleetB.Position != fleetA.Position)
                    {
                        continue;
                    }

                    coLocatedFleets.Add(fleetB);
                    fleetDone[fleetB.Key] = true;
                }

                if (coLocatedFleets.Count > 1)
                {
                    allColocatedFleets.Add(coLocatedFleets);
                }
            }
            
            return allColocatedFleets;
        }

        /// <summary>
        /// Eliminate single race groupings. Note that we know there must be at least
        /// two fleets when we determined co-located fleets earlier.
        /// </summary>
        /// <param name="fleetPositions">A list of all lists of co-located fleets.</param>
        /// <returns>The positions of all potential battles.</returns>
        public List<List<Fleet>> EliminateSingleRaces(List<List<Fleet>> allColocatedFleets)
        {
            List<List<Fleet>> allEngagements = new List<List<Fleet>>();

            foreach (List<Fleet> coLocatedFleets in allColocatedFleets)
            {
                Dictionary<int, bool> empires = new Dictionary<int, bool>();

                foreach (Fleet fleet in coLocatedFleets)
                {
                    empires[fleet.Owner] = true;
                }

                if (empires.Count > 1)
                {
                    allEngagements.Add(coLocatedFleets);
                }
            }
            return allEngagements;
        }

        /// <summary>
        /// Extract a list of stacks from a fleet; each ship design present on
        /// the fleet will form a distinct stack. If multiple fleets are present there may be multiple
        /// stacks of the same design present at the battle. (Or if stack ship limits are exceeded
        /// by a single fleet).
        /// </summary>
        /// <param name="fleet">The <see cref="Fleet"/> to be converted to stacks.</param>
        /// <returns>A list of stacks extracted from the fleet.</returns>
        public List<Stack> BuildFleetStacks(Fleet fleet)
        {
            List<Stack> stackList = new List<Stack>();
            
            Stack newStack = null;
            
            // Each ship carries its share of the fleet's cargo into battle, by cargo capacity,
            // and the cargo slows it as its own mass would. A War Monger's ships move faster.
            int fleetCargo = fleet.Cargo.Mass;
            int fleetCargoCapacity = fleet.TotalCargoCapacity;
            EmpireData owner;
            bool warMonger = serverState.AllEmpires.TryGetValue(fleet.Owner, out owner) && owner.Race.HasTrait("WM");

            foreach (ShipToken token in fleet.Composition.Values)
            {             
                newStack = new Stack(fleet, stackId, token);
                newStack.CargoMassPerShip = CargoPerShip(fleetCargo, fleetCargoCapacity, token.Design.CargoCapacity);
                newStack.WarMonger = warMonger;
                
                // Every ship of the stack starts the battle with full shields, as in Stars!.
                // The token holds the whole stack's shields (it used to hold one ship's).
                token.Shields = token.Design.Shield * token.Quantity;

                stackList.Add(newStack);
                
                stackId++;                
            }

            // Note that each of this Stacks has it's Key UNIQUE within this battle (separate from the
            // Fleet's key),
            // consisting of Owner + stackId. The token inside is still Keyed by design.Key.
            return stackList;
        }

        /// <summary>
        /// The cargo one ship carries in battle: its share of its fleet's cargo, by cargo
        /// capacity, rounded down (FreeStars' Stack, craig-stars' getCargoPerShip and the
        /// original agree). A ship with no cargo space carries none.
        /// </summary>
        /// <param name="fleetCargo">The mass of the fleet's cargo, in kT.</param>
        /// <param name="fleetCargoCapacity">The fleet's cargo capacity, every ship's.</param>
        /// <param name="shipCargoCapacity">One ship's cargo capacity.</param>
        /// <returns>The ship's cargo, in kT.</returns>
        private static int CargoPerShip(int fleetCargo, int fleetCargoCapacity, int shipCargoCapacity)
        {
            if (fleetCargo <= 0 || fleetCargoCapacity <= 0 || shipCargoCapacity <= 0)
            {
                return 0;
            }

            return (int)((long)fleetCargo * shipCargoCapacity / fleetCargoCapacity);
        }

        /// <summary>
        /// Run through all of the fleets in an engagement and convert them to stacks of the
        /// same ship design and battle plan. We will return a complete list of all stacks at
        /// this engagement location.
        /// </summary>
        /// <param name="coLocatedFleets">A list of fleets at the given location.</param>
        /// <returns>A list of Fleets representing all stack in the engagement (1 fleet per unique stack).</returns>
        public List<Stack> GenerateStacks(List<Fleet> coLocatedFleets)
        {
            List<Stack> battlingStacks = new List<Stack>();

            foreach (Fleet fleet in coLocatedFleets)
            {
                List<Stack> fleetStacks = BuildFleetStacks(fleet);

                foreach (Stack stack in fleetStacks)
                {
                    battlingStacks.Add(stack);
                }
            }

            // An Energy Dampener slows every ship in the battle, both sides', by the strongest
            // one there (they don't add up): FreeStars' Battle, craig-stars' prepareBattle and
            // the original's battle code agree.
            double dampening = battlingStacks.Select(stack => stack.Token.Design.Dampener).DefaultIfEmpty(0.0).Max();
            foreach (Stack stack in battlingStacks)
            {
                stack.Dampening = dampening;
            }

            return battlingStacks;
        }

        /// <summary>
        /// Set the initial position of all of the stacks.
        /// </summary>
        /// <param name="battlingStacks">All stacks in this battle.</param>
        public void PositionStacks(List<Stack> battlingStacks)
        {
            Dictionary<int, int> empires = new Dictionary<int, int>();
            Dictionary<int, Point> racePositions = new Dictionary<int, Point>();

            foreach (Stack stack in battlingStacks)
            {
                empires[stack.Owner] = stack.Owner;
            }

            SpaceAllocator spaceAllocator = new SpaceAllocator(empires.Count);

            // Ensure that we allocate enough space so that all race stacks are
            // out of weapons range (scaled).

            int spaceSize = spaceAllocator.GridAxisCount * Global.MaxWeaponRange;

            // spaceAllocator.AllocateSpace(spaceSize);
            spaceAllocator.AllocateSpace(10); // Set to the standard Stars! battle board size - Dan 26 Jun 11
            battle.SpaceSize = spaceSize;

            // Now allocate a position for each race in the centre of one of the
            // allocated spacial chunks.

            foreach (int empireId in empires.Values)
            {
                Rectangle newPosition = spaceAllocator.GetBox();
                Point position = new Point();

                position.X = newPosition.X + (newPosition.Width / 2);
                position.Y = newPosition.Y + (newPosition.Height / 2);

                racePositions[empireId] = position;
                battle.Losses[empireId] = 0;
            }

            // Place all stacks belonging to the same race at the same position.

            foreach (Stack stack in battlingStacks)
            {
                stack.Position = racePositions[stack.Owner];
            }
            
            // Update the known designs of enemy ships.
            foreach (int empireId in empires.Values)
            {
                foreach (Stack stack in battlingStacks)
                {
                    if (stack.Owner != empireId)
                    {
                        foreach (ShipToken token in stack.Composition.Values)
                        {
                            if (serverState.AllEmpires[empireId].EmpireReports[stack.Owner].Designs.ContainsKey(token.Design.Key))
                            {
                                serverState.AllEmpires[empireId].EmpireReports[stack.Owner].Designs[token.Design.Key] = token.Design;
                            }
                            else
                            {
                                serverState.AllEmpires[empireId].EmpireReports[stack.Owner].Designs.Add(token.Design.Key, token.Design);
                            }
                            break;
                        }
                    }
                }
            }
        }

        /// <summary>
        /// Deal with a battle. This function will execute until all target fleets are
        /// destroyed or a pre-set maximum time has elapsed.   
        /// </summary>
        /// <param name="battlingStacks">All stacks in this battle.</param>
        public void DoBattle(List<Stack> battlingStacks)
        {
            battleRound = 1;
            for (battleRound = 1; battleRound <= maxBattleRounds; ++battleRound)
            {
                // Every round but the first starts with Regenerating Shields coming back.
                if (battleRound > 1)
                {
                    RegenerateShields(battlingStacks);
                }

                if (SelectTargets(battlingStacks) == 0)
                {
                    // no more targets
                    break;
                }

                MoveStacks(battlingStacks);
                
                List<WeaponDetails> allAttacks = GenerateAttacks(battlingStacks);
                
                foreach (WeaponDetails attack in allAttacks)
                {
                    ProcessAttack(attack, battlingStacks);
                }
            }
        }

        /// <summary>
        /// A Regenerating Shields race's stacks get back a tenth of each ship's full shields,
        /// up to full. Shields that are down stay down, and a destroyed stack gets nothing.
        /// </summary>
        /// <remarks>
        /// The original (RegenShield, at the start of every round but the first) adds each
        /// ship's full shield / 10, rounded down, to a stack whose shields aren't down.
        /// craig-stars (regenerateShields) agrees, but rounds a tenth of the stack's full
        /// shields to the nearest. The token holds the whole stack's shields, so this adds a
        /// ship's tenth for every ship.
        /// </remarks>
        /// <param name="battlingStacks">All stacks in this battle.</param>
        public void RegenerateShields(List<Stack> battlingStacks)
        {
            foreach (Stack stack in battlingStacks)
            {
                if (stack.IsDestroyed || stack.Token.Shields <= 0)
                {
                    continue;
                }

                EmpireData owner;
                if (!serverState.AllEmpires.TryGetValue(stack.Owner, out owner) || !owner.Race.HasTrait("RS"))
                {
                    continue;
                }

                int shipShields = stack.Token.Design.Shield;
                double full = shipShields * stack.Token.Quantity;
                stack.Token.Shields = Math.Min(full, stack.Token.Shields + ((shipShields / 10) * stack.Token.Quantity));
            }
        }

        /// <summary>
        /// Select targets (if any). Targets are set on a stack-by-stack basis.
        /// </summary>
        /// <param name="battlingStacks">All stacks in this battle.</param>
        /// <returns>The number of targeted stacks.</returns>
        public int SelectTargets(List<Stack> battlingStacks)
        {
            int numberOfTargets = 0;
            
            foreach (Stack wolf in battlingStacks)
            {
                wolf.Target = null;

                if (wolf.IsArmed == false)
                {
                    continue;
                }

                double maxAttractiveness = 0;

                foreach (Stack lamb in battlingStacks)
                {
                    if (AreEnemies(wolf, lamb))
                    {
                        double attractiveness = GetAttractiveness(lamb);
                        if (attractiveness > maxAttractiveness)
                        {
                            wolf.Target = lamb;
                            maxAttractiveness = attractiveness;
                        }
                    }
                }
                
                if (wolf.Target != null)
                {
                    numberOfTargets++;
                }
            }

            return numberOfTargets;
        }

        /// <summary>
        /// Determine how attractive a fleet is to attack.
        /// </summary>
        /// <param name="target">A stack.</param>
        /// <returns>A measure of attractiveness.</returns>
        /// FIXME (priority 3) - Implement the Stars! attractiveness model (and possibly others as options). Provide a reference to the source of the algorithm.
        public double GetAttractiveness(Stack target)
        {
            if (target == null || target.IsDestroyed) 
            { 
                return 0; 
            }

            double cost = target.Mass + target.TotalCost.Energy;
            double dp = target.Defenses;

            return cost / dp;
        }

        /// <summary>
        /// Determine if one stack is a potential target of the other. This depends not
        /// just on the relation (friend, enemy, etc.) but also on the battle plan of
        /// the "wolf" stack (e.g. attack everyone, attack enemies, etc.).
        /// </summary>
        /// <param name="wolf">Potential attacker.</param>
        /// <param name="lamb">Potential target.</param>
        /// <returns>True if lamb is a valid target for wolf.</returns>
        public bool AreEnemies(Fleet wolf, Fleet lamb)
        {
            if (wolf.Owner == lamb.Owner)
            {
                return false;
            }

            EmpireData wolfData = serverState.AllEmpires[wolf.Owner];
            PlayerRelation lambRelation = wolfData.EmpireReports[lamb.Owner].Relation;

            BattlePlan battlePlan = wolfData.BattlePlans[wolf.BattlePlan];

            if (battlePlan.Attack == "Everyone")
            {
                return true;
            }
            else if (battlePlan.TargetId == lamb.Owner)
            {
                return true;
            }
            else if (battlePlan.Attack == "Enemies" && lambRelation == PlayerRelation.Enemy)
            {
                return true;
            }

            return false;
        }

         /// <summary>
        /// Move stacks towards their targets (if any). Record each movement in the
        /// battle report.
        /// </summary>
        /// <param name="battlingStacks">All stacks in the battle.</param>
        public void MoveStacks(List<Stack> battlingStacks)
        {
            // Movement in Squares per Round
            //                  Round
            // Movement  1  2  3  4  5  6  7  8
            // 1/2       1  0  1  0  1  0  1  0
            // 3/4       1  1  0  1  1  1  0  1
            // 1         1  1  1  1  1  1  1  1
            // 1 1/4     2  1  1  1  2  1  1  1
            // 1 1/2     2  1  2  1  2  1  2  1
            // 1 3/4     2  2  1  2  2  2  1  2
            // 2         2  2  2  2  2  2  2  2
            // 2 1/4     3  2  2  2  3  2  2  2
            // 2 1/2     3  2  3  2  3  2  3  2
            // repeats for rounds 9 - 16

            // In Stars! each round breaks movement into 3 phases.
            // Phase 1: All stacks that can move 3 squares this round get to move 1 square.
            // Phase 2: All stacks that can move 2 or more squares this round get to move 1 square.
            // Phase 3: All stacks that can move this round get to move 1 square.
            // TODO (priority 3) - verify that a ship should be able to move 1 square per phase if it has 3 move points, or is it limited to 1 per turn?
            for (var phase = 1; phase <= movementPhasesPerRound; phase++)
            {
                // TODO (priority 5) - Move in order of ship mass, juggle by 15%
                foreach (Stack stack in battlingStacks)
                {
                    if (stack.Target != null & !stack.IsStarbase)
                    {
                        NovaPoint from = stack.Position;
                        NovaPoint to = stack.Target.Position;

                        int movesThisRound = 1; // FIXME (priority 6) - kludge until I implement the above table 
                        if (stack.BattleSpeed <= 0.5)
                        {
                            movesThisRound = movementTable[0, battleRound % 8];
                        }
                        else if (stack.BattleSpeed <= 0.75)
                        {
                            movesThisRound = movementTable[1, battleRound % 8];
                        }
                        else if (stack.BattleSpeed <= 1.0)
                        {
                            movesThisRound = movementTable[2, battleRound % 8];
                        }
                        else if (stack.BattleSpeed <= 1.25)
                        {
                            movesThisRound = movementTable[3, battleRound % 8];
                        }
                        else if (stack.BattleSpeed <= 1.5)
                        {
                            movesThisRound = movementTable[4, battleRound % 8];
                        }
                        else if (stack.BattleSpeed <= 1.75)
                        {
                            movesThisRound = movementTable[5, battleRound % 8];
                        }
                        else if (stack.BattleSpeed <= 2.0)
                        {
                            movesThisRound = movementTable[6, battleRound % 8];
                        }
                        else if (stack.BattleSpeed <= 2.25)
                        {
                            movesThisRound = movementTable[7, battleRound % 8];
                        }
                        else 
                        {
                            // stack.BattleSpeed > 2.25
                            movesThisRound = movementTable[8, battleRound % 8];
                        }

                        bool moveThisPhase = true;
                        switch (phase)
                        {
                            case 1:
                                {
                                    moveThisPhase = movesThisRound == 3;
                                    break;
                                }
                            case 2:
                                {
                                    moveThisPhase = movesThisRound >= 2;
                                    break;
                                }
                            case 3:
                                {
                                    moveThisPhase = movesThisRound >= 1;
                                    break;
                                }
                        }

                        // stack can move only after accumulating at least 1 move point, and after doing so expends that 1 move point
                        if (moveThisPhase)
                        {
                            stack.Position = PointUtilities.BattleMoveTo(from, to);

                            // Update the battle report with these movements.
                            BattleStepMovement report = new BattleStepMovement();
                            report.StackKey = stack.Key;
                            report.Position = stack.Position;
                            battle.Steps.Add(report);
                        }
                    }
                    // TODO (priority 7) - shouldn't stacks without targets flee the battle if their strategy says to do so? they're sitting ducks now!
                }
            }
        }

        /// <summary>
        /// List every weapon slot of every stack still in the battle, in firing order.
        /// </summary>
        /// <remarks>
        /// Weapons fire highest initiative first. A weapon's initiative is its own plus the
        /// firing design's hull and battle computers (FiringInitiative). The original game
        /// counts down from the highest initiative; this used to fire the lowest first and
        /// left out the hull and computers. Equal initiatives keep the order the stacks are
        /// listed in.
        /// </remarks>
        /// <param name="battlingStacks">All stacks in the battle.</param>
        /// <returns>The attacks, highest initiative first.</returns>
        public List<WeaponDetails> GenerateAttacks(List<Stack> battlingStacks)
        {
            List<WeaponDetails> allAttacks = new List<WeaponDetails>();

            foreach (Stack stack in battlingStacks)
            {
                if (!stack.IsDestroyed)
                {
                    // One attack for each weapon slot in the design: all ships in the token
                    // fire the weapons in that slot together.
                    foreach (Weapon weaponSystem in stack.Token.Design.Weapons)
                    {
                        WeaponDetails weapon = new WeaponDetails();

                        weapon.SourceStack = stack;
                        weapon.TargetStack = stack.Target;
                        weapon.Weapon = weaponSystem;
                        weapon.Initiative = FiringInitiative(stack.Token.Design, weaponSystem);

                        allAttacks.Add(weapon);
                    }
                }
            }

            // OrderByDescending keeps equal initiatives in order; List.Sort would not.
            return allAttacks.OrderByDescending(attack => attack.Initiative).ToList();
        }

        /// <summary>
        /// Fire one weapon slot, if it has something in reach to fire at.
        /// </summary>
        /// <param name="attack">The weapon slot, its stack and that stack's target.</param>
        /// <param name="battlingStacks">All stacks in the battle (a gatling fires at every enemy in reach).</param>
        /// <returns>True if the weapon fired.</returns>
        public bool ProcessAttack(WeaponDetails attack, List<Stack> battlingStacks)
        {
            if (attack.SourceStack == null || attack.SourceStack.IsDestroyed)
            {
                return false;
            }

            int reach = WeaponReach(attack.Weapon, attack.SourceStack.IsStarbase);

            // A gatling hits every enemy stack in reach, not just the target.
            if (attack.Weapon.Group == WeaponType.gatlingGun)
            {
                return FireGatling(attack, battlingStacks, reach);
            }

            // Check that the target stack we picked has not been destroyed since (the stack
            // still exists but may have no ship tokens left). If it has, hold fire until the
            // next round, when targets are picked again.
            if (attack.TargetStack == null || attack.TargetStack.IsDestroyed)
            {
                return false;
            }

            int distance = BattleDistance(attack.SourceStack.Position, attack.TargetStack.Position);
            if (distance > reach)
            {
                return false;
            }

            ExecuteAttack(attack, distance);

            return true;
        }

        /// <summary>
        /// Fire a weapon slot at its target, which is in reach.
        /// </summary>
        /// <param name="attack">The weapon slot, its stack and the target.</param>
        /// <param name="distance">Squares between the two stacks.</param>
        private void ExecuteAttack(WeaponDetails attack, int distance)
        {
            Stack attacker = attack.SourceStack;
            Stack target = attack.TargetStack;

            ReportTarget(attacker, target);

            if (attack.Weapon.IsMissile)
            {
                FireTorpedoes(attacker, target, attack.Weapon);
            }
            else
            {
                int damage = BeamDamage(
                    attack.Weapon.Power,
                    attacker.Token.Quantity,
                    CapacitorPercent(attacker.Token.Design),
                    DeflectorPercent(target.Token.Design),
                    distance,
                    attack.Weapon.Range);
                FireBeam(attacker, target, damage, attack.Weapon.Group == WeaponType.shieldSapper);
            }

            // If we still have some Armor then the stack hasn't been destroyed
            // yet so this is the end of this shot.

            // FIXME (Priority 7) What about losses of a single ship within the token???
            if (target.Token.Armor <= 0)
            {
                DestroyStack(attacker, target);
            }
        }

        /// <summary>
        /// Fire a slot of gatling guns at every enemy stack in reach.
        /// </summary>
        /// <remarks>
        /// A gatling hits every enemy token in reach, each for its full damage, and its damage
        /// does not fall off with distance (the original game's battle code; FreeStars lets it
        /// fall off like any beam). The firing design's capacitors and each target's
        /// deflectors count. Nova used to fire it at the one target like any beam.
        /// </remarks>
        /// <param name="attack">The gatling slot and its stack.</param>
        /// <param name="battlingStacks">All stacks in the battle.</param>
        /// <param name="reach">How far the gatling reaches (WeaponReach).</param>
        /// <returns>True if it hit anything.</returns>
        private bool FireGatling(WeaponDetails attack, List<Stack> battlingStacks, int reach)
        {
            Stack attacker = attack.SourceStack;
            bool fired = false;

            foreach (Stack target in battlingStacks)
            {
                if (target.IsDestroyed
                    || !AreEnemies(attacker, target)
                    || BattleDistance(attacker.Position, target.Position) > reach)
                {
                    continue;
                }

                ReportTarget(attacker, target);

                int damage = BeamDamage(
                    attack.Weapon.Power,
                    attacker.Token.Quantity,
                    CapacitorPercent(attacker.Token.Design),
                    DeflectorPercent(target.Token.Design),
                    0,
                    attack.Weapon.Range);
                FireBeam(attacker, target, damage, false);

                if (target.Token.Armor <= 0)
                {
                    DestroyStack(attacker, target);
                }

                fired = true;
            }

            return fired;
        }

        /// <summary>
        /// Add a targeting step to the battle report.
        /// </summary>
        /// <param name="attacker">The firing stack.</param>
        /// <param name="target">The stack it fires at.</param>
        private void ReportTarget(Stack attacker, Stack target)
        {
            BattleStepTarget report = new BattleStepTarget();
            report.StackKey = attacker.Key;
            report.TargetKey = target.Key;
            battle.Steps.Add(report);
        }

        /// <summary>
        /// All Defenses are gone. Remove the stack from the battle (which
        /// exists only during the battle) and, more importantly, remove the
        /// token from its "real" fleet. Also, generate a "destroy" event to
        /// update the battle visualization display.
        /// </summary>
        /// <param name="target"></param>
        private void DestroyStack(Stack attacker, Stack target)
        {
            // report the losses
            battle.Losses[target.Owner] = battle.Losses[target.Owner] + target.Token.Quantity; 

            // for the battle viewer / report
            BattleStepDestroy destroy = new BattleStepDestroy();
            destroy.StackKey = target.Key;
            battle.Steps.Add(destroy);

            // remove the Token from the Fleet, if it exists
            if (serverState.AllEmpires[target.Owner].OwnedFleets.ContainsKey(target.ParentKey))
            {
                serverState.AllEmpires[target.Owner].OwnedFleets[target.ParentKey].Composition.Remove(target.Token.Key); // remove the token from the fleet

                // remove the fleet if no more tokens
                if (serverState.AllEmpires[target.Owner].OwnedFleets[target.ParentKey].Composition.Count == 0) 
                {
                    serverState.AllEmpires[target.Owner].OwnedFleets.Remove(target.ParentKey);
                    serverState.AllEmpires[target.Owner].FleetReports.Remove(target.ParentKey);
                    serverState.AllEmpires[attacker.Owner].FleetReports.Remove(target.ParentKey);  // added in Rev# 872
                }
            }

            // remove the token from the Stack (do this last so target.Token remains valid above)
            target.Composition.Remove(target.Key);
        }

        /// <summary>
        /// Do beam weapon damage.
        /// </summary>
        /// <param name="attacker">Stack firing the beam.</param>
        /// <param name="target">Weapon target.</param>
        /// <param name="hitPower">Damage done by the weapon (BeamDamage).</param>
        /// <param name="shieldsOnly">True for shield sappers, which only damage shields.</param>
        private void FireBeam(Stack attacker, Stack target, double hitPower, bool shieldsOnly)
        {
            // First we have to take down the shields of the target ship. If
            // there is any power left over from firing this weapon system at the
            // shields then it will carry forward to attack Armor. If all we have
            // done is weaken the shields then that is the end of this shot.

            hitPower = DamageShields(attacker, target, hitPower);

            // A sapper never touches armor (the original game's battle code; FreeStars too).
            // It used to go on into the armor like any beam once the shields were down.
            if (shieldsOnly || target.Token.Shields > 0 || hitPower <= 0)
            {
                return;
            }

            DamageArmor(attacker, target, hitPower);

            // TODO (Priority 6) - beam weapon overkill can hit other staks (up to one stack per ship in the attacking stack)
        }

        /// <summary>
        /// Fire a slot of torpedoes or capital missiles at the target.
        /// </summary>
        /// <remarks>
        /// As in the original game (and FreeStars): every torpedo in the salvo rolls to hit on
        /// its own (TorpedoHitChance: its accuracy, the firing design's battle computers and
        /// the target's jammers). A miss still knocks an eighth of its damage off the shields.
        /// A hit puts half its damage on the shields, and the other half, plus whatever the
        /// shields could not take, on the armor. Capital missiles do double damage when the
        /// target's shields are already down. Nova used to roll once for the whole slot,
        /// ignore computers, jammers and the number of ships, and never double capital
        /// missiles.
        /// </remarks>
        /// <param name="attacker">Stack firing the torpedoes.</param>
        /// <param name="target">Their target.</param>
        /// <param name="weapon">The slot's weapon (its Power covers every torpedo in the slot).</param>
        private void FireTorpedoes(Stack attacker, Stack target, Weapon weapon)
        {
            int torpedoes = weapon.Count * attacker.Token.Quantity;
            int hitChance = TorpedoHitChance(
                weapon.Accuracy,
                ComputerAccuracy(attacker.Token.Design),
                JammingPercent(target.Token.Design, target.IsStarbase));
            int hits = CountTorpedoHits(torpedoes, hitChance);
            int misses = torpedoes - hits;

            long damage = weapon.PowerEach;
            if (weapon.Group == WeaponType.missile && target.Token.Shields <= 0)
            {
                damage *= 2;
            }

            long missDamage = misses * damage / 8;
            if (missDamage > 0)
            {
                DamageShields(attacker, target, missDamage);
            }

            long halfDamage = hits * damage / 2;
            if (halfDamage > 0)
            {
                double armorHit = halfDamage + DamageShields(attacker, target, halfDamage);
                DamageArmor(attacker, target, armorHit);
            }

            // TODO (Priority 6) - torpedoes left over once the target is destroyed should go on to another target, as in the original game.
        }

        /// <summary>
        /// Roll each torpedo in a salvo to see how many hit.
        /// </summary>
        /// <param name="torpedoes">Torpedoes fired.</param>
        /// <param name="hitChance">The chance each has to hit, in percent (TorpedoHitChance).</param>
        /// <returns>How many hit.</returns>
        /// <remarks>
        /// A torpedo hits when random.Next(100) comes out below the hit chance. A salvo of
        /// more than 200 is not rolled: torpedoes x hit chance / 100 of them hit, as in the
        /// original game.
        /// </remarks>
        public int CountTorpedoHits(int torpedoes, int hitChance)
        {
            if (torpedoes <= 0 || hitChance <= 0)
            {
                return 0;
            }

            if (hitChance >= 100)
            {
                return torpedoes;
            }

            if (torpedoes > MaxTorpedoesRolled)
            {
                return (int)((long)torpedoes * hitChance / 100);
            }

            int hits = 0;
            for (int i = 0; i < torpedoes; i++)
            {
                if (random.Next(100) < hitChance)
                {
                    hits++;
                }
            }

            return hits;
        }

        /// <summary>
        /// Attack the shields.
        /// </summary>
        /// <param name="attacker">Token firing a weapon.</param>
        /// <param name="target">Ship being fired on.</param>
        /// <param name="hitPower">Damage output of the weapon.</param>
        /// <returns>Residual damage after shields or zero.</returns>
        private double DamageShields(Stack attacker, Stack target, double hitPower)
        {
            if (target.Token.Shields <= 0)
            {
                return hitPower;
            }

            double initialShields = target.Token.Shields;
            target.Token.Shields -= hitPower;

            if (target.Token.Shields < 0)
            {
                target.Token.Shields = 0;
            }

            // Calculate remianing weapon power, after damaging shields (if any)
            double damageDone = initialShields - target.Token.Shields;
            double remainingPower = hitPower - damageDone;
            
            BattleStepWeapons battleStepReport = new BattleStepWeapons();
            battleStepReport.Damage = damageDone;
            battleStepReport.Targeting = BattleStepWeapons.TokenDefence.Shields;
            battleStepReport.WeaponTarget.StackKey = attacker.Key; 
            battleStepReport.WeaponTarget.TargetKey = target.Key;

            battle.Steps.Add(battleStepReport);

            return remainingPower;
        }

        /// <summary>
        /// Attack the Armor.
        /// </summary>
        /// <param name="attacker">Token making the attack.</param>
        /// <param name="target">Target being fired on.</param>
        /// <param name="hitPower">Weapon damage.</param>
        private void DamageArmor(Stack attacker, Stack target, double hitPower)
        {
            // FIXME (Priority 6) - damage is being spread over all ships in the stack. Should destroy whole ships first, then spread remaining damage.
            target.Token.Armor -= (int)hitPower;

            BattleStepWeapons battleStepReport = new BattleStepWeapons();
            battleStepReport.Damage = hitPower;
            battleStepReport.Targeting = BattleStepWeapons.TokenDefence.Armor;
            battleStepReport.WeaponTarget.StackKey = attacker.Key;
            battleStepReport.WeaponTarget.TargetKey = target.Key;
            battle.Steps.Add(battleStepReport);
        }

        /// <summary>
        /// The initiative a weapon fires at: its own plus the design's hull and battle
        /// computers, at most MaxInitiative.
        /// </summary>
        /// <param name="design">The firing design.</param>
        /// <param name="weapon">One of its weapon slots.</param>
        /// <returns>The firing initiative.</returns>
        public static int FiringInitiative(ShipDesign design, Weapon weapon)
        {
            return Math.Min(design.Initiative + weapon.Initiative, MaxInitiative);
        }

        /// <summary>
        /// How many squares apart two places on the battle board are. A diagonal step counts
        /// as one square, as it does when stacks move (PointUtilities.BattleMoveTo) and in
        /// the original game. This used to measure a straight line, so a target one square
        /// away diagonally (1.4) was out of reach of a range 1 beam.
        /// </summary>
        /// <param name="from">One square.</param>
        /// <param name="to">The other.</param>
        /// <returns>The number of squares between them.</returns>
        public static int BattleDistance(NovaPoint from, NovaPoint to)
        {
            return Math.Max(Math.Abs(from.X - to.X), Math.Abs(from.Y - to.Y));
        }

        /// <summary>
        /// How far a weapon reaches: its range, and one square more when a starbase fires it
        /// (the original game's battle code; FreeStars too).
        /// </summary>
        /// <param name="weapon">The weapon.</param>
        /// <param name="firedByStarbase">True if a starbase fires it.</param>
        /// <returns>The reach in squares.</returns>
        public static int WeaponReach(Weapon weapon, bool firedByStarbase)
        {
            return weapon.Range + (firedByStarbase ? 1 : 0);
        }

        /// <summary>
        /// The damage a slot of beam weapons does to one target.
        /// </summary>
        /// <param name="power">The slot's power for one ship (Weapon.Power: each beam's power times the beams in the slot).</param>
        /// <param name="ships">Ships in the firing token.</param>
        /// <param name="capacitorPercent">The firing design's capacitors, in percent (CapacitorPercent; 100 for none).</param>
        /// <param name="deflectorPercent">The share the target's deflectors let through, in percent (DeflectorPercent; 100 for none).</param>
        /// <param name="distance">Squares to the target. Pass 0 for a gatling, whose damage does not fall off.</param>
        /// <param name="range">The weapon's range (not its reach).</param>
        /// <returns>The damage.</returns>
        /// <remarks>
        /// A beam loses up to 10% of its damage over its range. The original game works it in
        /// whole numbers in this order: power x ships, x capacitors / 100, x deflectors / 100,
        /// x (100 - 10 x distance / range) / 100. FreeStars has the same 10% at full range.
        /// Nova used to fire every beam at its bare power, for one ship whatever the token's
        /// size, with no capacitors, deflectors or falloff.
        /// </remarks>
        public static int BeamDamage(int power, int ships, int capacitorPercent, int deflectorPercent, int distance, int range)
        {
            long damage = (long)power * ships;

            if (capacitorPercent != 100)
            {
                damage = damage * capacitorPercent / 100;
            }

            if (deflectorPercent < 100)
            {
                damage = damage * deflectorPercent / 100;
            }

            if (distance > 0 && range > 0)
            {
                damage = damage * (100 - (10 * distance / range)) / 100;
            }

            return (int)Math.Min(damage, int.MaxValue);
        }

        /// <summary>
        /// A torpedo's chance to hit, in percent.
        /// </summary>
        /// <param name="accuracy">The torpedo's own accuracy, in percent.</param>
        /// <param name="computerAccuracy">The firing design's battle computers (ComputerAccuracy).</param>
        /// <param name="jamming">The target's jammers (JammingPercent).</param>
        /// <returns>The chance, 1 to 100 (0 for a torpedo with no accuracy at all).</returns>
        /// <remarks>
        /// Computers and jammers cancel each other first. Computers left over take that
        /// share of the misses away: 100 - (100 - accuracy) x (100 - computers) / 100.
        /// Jamming left over takes that share of the hits away: accuracy x (100 - jamming) /
        /// 100. Whole percent, never below 1, as in the original game. For example a Beta
        /// Torpedo (45%) fired with a Battle Computer (20%) at a ship with a Jammer 10 hits
        /// 100 - 55 x 90 / 100 = 51% of the time.
        /// </remarks>
        public static int TorpedoHitChance(int accuracy, int computerAccuracy, int jamming)
        {
            if (accuracy <= 0)
            {
                return 0;
            }

            int net = computerAccuracy - jamming;
            int hitChance = net >= 0
                ? 100 - ((100 - accuracy) * (100 - net) / 100)
                : accuracy * (100 + net) / 100;

            return Math.Max(1, Math.Min(100, hitChance));
        }

        /// <summary>
        /// How much the design's battle computers sharpen its torpedoes, in whole percent.
        /// </summary>
        /// <param name="design">The firing design.</param>
        /// <returns>0 to 100.</returns>
        /// <remarks>
        /// Each computer takes its share of the misses left (Computer's + and * operators), so
        /// two Battle Computers (20%) give 36%, as in the original game.
        /// </remarks>
        public static int ComputerAccuracy(ShipDesign design)
        {
            if (!design.Summary.Properties.ContainsKey("Computer"))
            {
                return 0;
            }

            double accuracy = ((Computer)design.Summary.Properties["Computer"]).Accuracy;
            return Math.Max(0, Math.Min(100, (int)(accuracy + Epsilon)));
        }

        /// <summary>
        /// How much the design's jammers cut the chance of a torpedo hitting it, in whole percent.
        /// </summary>
        /// <param name="design">The target's design.</param>
        /// <param name="isStarbase">True if the target is a starbase.</param>
        /// <returns>0 to MaxJamming.</returns>
        /// <remarks>
        /// Each jammer takes its share of the hits left (ProbabilityProperty's + and *
        /// operators), so two Jammer 20s give 36%. At most 95%, and a starbase loses a
        /// quarter of its jamming (the original game's battle code).
        /// </remarks>
        public static int JammingPercent(ShipDesign design, bool isStarbase)
        {
            int jamming = 0;

            if (design.Summary.Properties.ContainsKey("Jammer"))
            {
                double value = ((ProbabilityProperty)design.Summary.Properties["Jammer"]).Value;
                jamming = 100 - (int)Math.Round(100 - value, MidpointRounding.AwayFromZero);
                jamming = Math.Max(0, Math.Min(MaxJamming, jamming));
            }

            if (isStarbase)
            {
                jamming -= jamming / 4;
            }

            return jamming;
        }

        /// <summary>
        /// How much the design's capacitors raise its beam damage, as a percentage of the
        /// beams' power (100 for none).
        /// </summary>
        /// <param name="design">The firing design.</param>
        /// <returns>100 to MaxCapacitorPercent.</returns>
        /// <remarks>
        /// Each capacitor adds its share to what is there already (CapacitorProperty's + and *
        /// operators), so two Energy Capacitors (10%) give 121%. At most 255%, as in the
        /// original game's battle code.
        /// </remarks>
        public static int CapacitorPercent(ShipDesign design)
        {
            if (!design.Summary.Properties.ContainsKey("Capacitor"))
            {
                return 100;
            }

            double value = ((CapacitorProperty)design.Summary.Properties["Capacitor"]).Value;
            return Math.Max(100, Math.Min(MaxCapacitorPercent, (int)(100 + value + Epsilon)));
        }

        /// <summary>
        /// The share of beam damage that gets past the design's beam deflectors, in whole
        /// percent (100 for none).
        /// </summary>
        /// <param name="design">The target's design.</param>
        /// <returns>0 to 100.</returns>
        /// <remarks>
        /// Each deflector stops its share of what is left, so two Beam Deflectors (10%) let
        /// 81% through, as in the original game.
        /// </remarks>
        public static int DeflectorPercent(ShipDesign design)
        {
            return Math.Max(0, Math.Min(100, (int)(100 - design.BeamDeflectors + Epsilon)));
        }

        /// <summary>
        /// Report the battle and losses to each player.
        /// </summary>
        private void ReportBattle()
        {
            foreach (int empire in battle.Losses.Keys)
            {
                Message message = new Message(
                    empire,
                    "There was a battle at " + battle.Location + "\r\n",
                    "BattleReport",
                    battle);

                if (battle.Losses[empire] == 0)
                {
                    message.Text += "None of your ships were destroyed";
                }
                else
                {
                    message.Text += battle.Losses[empire].ToString(System.Globalization.CultureInfo.InvariantCulture) +
                       " of your ships were destroyed";
                }

                serverState.AllMessages.Add(message);
                
                serverState.AllEmpires[empire].BattleReports.Add(battle);
            }
        }
    }
}

