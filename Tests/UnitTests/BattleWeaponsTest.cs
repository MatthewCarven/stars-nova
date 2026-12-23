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
    using System;
    using System.Collections.Generic;
    using System.Linq;

    using Nova.Common;
    using Nova.Common.Components;
    using Nova.Common.DataStructures;
    using Nova.Server;

    using NUnit.Framework;

    /// <summary>
    /// How weapons fire in battle: firing order, beam falloff, gatlings, sappers, torpedoes,
    /// computers, jammers, capacitors and deflectors.
    /// </summary>
    /// <remarks>
    /// The rules follow the original game's battle code (read as a reference only) and
    /// FreeStars (vkholodkov/freestars, GPL v2: Server/Battle.cpp) where the two agree; the
    /// remarks in BattleEngine say where they differ. The parts are the real ones from
    /// components.xml, fitted to a plain test hull.
    /// </remarks>
    [TestFixture]
    public class BattleWeaponsTest
    {
        private const ushort Us = 1;
        private const ushort Them = 2;

        private AllComponents allComponents;
        private ServerData server;
        private BattleReport report;
        private BattleEngine engine;
        private ScriptedRandom dice;
        private long nextDesignId = 1000;
        private uint nextFleetId = 1;

        [OneTimeSetUp]
        public void LoadComponents()
        {
            allComponents = new AllComponents();
        }

        [SetUp]
        public void NewBattle()
        {
            server = new ServerData();
            foreach (ushort id in new[] { Us, Them })
            {
                EmpireData empire = new EmpireData();
                empire.Id = id;
                empire.BattlePlans["Default"] = new BattlePlan();
                server.AllEmpires[id] = empire;
            }

            server.AllEmpires[Us].EmpireReports.Add(Them, new EmpireIntel(server.AllEmpires[Them]));
            server.AllEmpires[Them].EmpireReports.Add(Us, new EmpireIntel(server.AllEmpires[Us]));
            server.AllEmpires[Us].EmpireReports[Them].Relation = PlayerRelation.Enemy;
            server.AllEmpires[Them].EmpireReports[Us].Relation = PlayerRelation.Enemy;

            report = new BattleReport();
            report.Losses[Us] = 0;
            report.Losses[Them] = 0;
            dice = new ScriptedRandom();
            engine = new BattleEngine(server, report, dice);
        }

        // ---------------------------------------------------------------------------------
        // The sums
        // ---------------------------------------------------------------------------------

        /// <summary>
        /// A beam loses up to 10% of its damage over its range, in whole percent:
        /// 100 - 10 x distance / range. Nova fired every beam at full power.
        /// </summary>
        [TestCase(0, 3, 100)]
        [TestCase(1, 3, 97)]
        [TestCase(2, 3, 94)]
        [TestCase(3, 3, 90)]
        [TestCase(1, 1, 90)]
        [TestCase(4, 3, 87)]     // a starbase reaches one square past the range
        public void BeamDamageFallsOffWithDistance(int distance, int range, int expected)
        {
            Assert.AreEqual(expected, BattleEngine.BeamDamage(100, 1, 100, 100, distance, range));
        }

        /// <summary>
        /// Every ship in the token fires; capacitors then deflectors scale the damage:
        /// 20 x 5 = 100, x 121% = 121, x 81% = 98.
        /// </summary>
        [Test]
        public void BeamDamageCountsShipsCapacitorsAndDeflectors()
        {
            Assert.AreEqual(98, BattleEngine.BeamDamage(20, 5, 121, 81, 0, 1));
        }

        /// <summary>
        /// A torpedo's chance to hit: computers and jammers cancel first, computers left over
        /// take their share of the misses away, jamming left over its share of the hits.
        /// </summary>
        [TestCase(45, 0, 0, 45)]
        [TestCase(45, 20, 0, 56)]     // 100 - 55 x 80 / 100
        [TestCase(45, 0, 20, 36)]     // 45 x 80 / 100
        [TestCase(45, 20, 10, 51)]    // 10 points of computer left: 100 - 55 x 90 / 100
        [TestCase(45, 10, 20, 40)]    // 10 points of jamming left: 45 x 90 / 100
        [TestCase(45, 20, 20, 45)]    // they cancel out
        [TestCase(75, 50, 0, 88)]     // 100 - 25 x 50 / 100
        [TestCase(20, 0, 95, 1)]      // never below 1%
        [TestCase(80, 100, 0, 100)]
        [TestCase(0, 50, 0, 0)]
        public void TorpedoHitChance(int accuracy, int computers, int jamming, int expected)
        {
            Assert.AreEqual(expected, BattleEngine.TorpedoHitChance(accuracy, computers, jamming));
        }

        /// <summary>
        /// A diagonal step is one square, as stacks move. Nova measured a straight line.
        /// </summary>
        [TestCase(0, 0, 1, 1, 1)]
        [TestCase(2, 3, 5, 1, 3)]
        [TestCase(4, 4, 4, 4, 0)]
        public void BattleDistanceCountsADiagonalStepAsOne(int x1, int y1, int x2, int y2, int expected)
        {
            Assert.AreEqual(expected, BattleEngine.BattleDistance(new NovaPoint(x1, y1), new NovaPoint(x2, y2)));
        }

        [Test]
        public void AStarbaseReachesOneSquareFurther()
        {
            Weapon laser = (Weapon)allComponents.Fetch("Laser").Properties["Weapon"];
            Assert.AreEqual(1, BattleEngine.WeaponReach(laser, false));
            Assert.AreEqual(2, BattleEngine.WeaponReach(laser, true));
        }

        /// <summary>
        /// A weapon fires at its own initiative plus the hull's and the computers', at most 63.
        /// </summary>
        [Test]
        public void FiringInitiativeAddsHullAndComputers()
        {
            ShipDesign design = Design(armor: 100, hullInitiative: 3, slots: new[] { Slot("Laser", 1), Slot("Battle Super Computer", 1) });
            Assert.AreEqual(3 + 2 + 9, BattleEngine.FiringInitiative(design, design.Weapons[0]));

            ShipDesign fast = Design(armor: 100, hullInitiative: 60, slots: new[] { Slot("Laser", 1) });
            Assert.AreEqual(BattleEngine.MaxInitiative, BattleEngine.FiringInitiative(fast, fast.Weapons[0]));
        }

        /// <summary>
        /// Two Battle Computers (20%) give 36% and +2 initiative, whether they share a slot or
        /// not. Computers in two slots used to count only the first slot.
        /// </summary>
        [Test]
        public void ComputersAddUpAcrossSlots()
        {
            ShipDesign oneSlot = Design(armor: 100, hullInitiative: 0, slots: new[] { Slot("Battle Computer", 2) });
            ShipDesign twoSlots = Design(armor: 100, hullInitiative: 0, slots: new[] { Slot("Battle Computer", 1), Slot("Battle Computer", 1) });

            Assert.Multiple(() =>
            {
                Assert.AreEqual(36, BattleEngine.ComputerAccuracy(oneSlot), "one slot of two");
                Assert.AreEqual(36, BattleEngine.ComputerAccuracy(twoSlots), "two slots of one");
                Assert.AreEqual(2, oneSlot.Initiative, "one slot of two: initiative");
                Assert.AreEqual(2, twoSlots.Initiative, "two slots of one: initiative");
            });
        }

        /// <summary>
        /// Two Jammer 20s give 36%; jamming stops at 95%; a starbase loses a quarter of it.
        /// </summary>
        [Test]
        public void JammingAddsUpToAtMost95()
        {
            ShipDesign two = Design(armor: 100, hullInitiative: 0, slots: new[] { Slot("Jammer 20", 2) });
            ShipDesign five = Design(armor: 100, hullInitiative: 0, slots: new[] { Slot("Jammer 50", 5) });

            Assert.Multiple(() =>
            {
                Assert.AreEqual(36, BattleEngine.JammingPercent(two, false));
                Assert.AreEqual(27, BattleEngine.JammingPercent(two, true), "36 less a quarter (9)");
                Assert.AreEqual(BattleEngine.MaxJamming, BattleEngine.JammingPercent(five, false), "97% is cut to 95%");
            });
        }

        /// <summary>
        /// Two Energy Capacitors (10%) give 121%, three Flux Capacitors (20%) 172%, and
        /// capacitors stop at 255%.
        /// </summary>
        [Test]
        public void CapacitorsAddUpToAtMost255()
        {
            Assert.Multiple(() =>
            {
                Assert.AreEqual(100, BattleEngine.CapacitorPercent(Design(armor: 100, hullInitiative: 0, slots: new HullModule[0])));
                Assert.AreEqual(121, BattleEngine.CapacitorPercent(Design(armor: 100, hullInitiative: 0, slots: new[] { Slot("Energy Capacitor", 2) })));
                Assert.AreEqual(172, BattleEngine.CapacitorPercent(Design(armor: 100, hullInitiative: 0, slots: new[] { Slot("Flux Capacitor", 3) })));
                Assert.AreEqual(BattleEngine.MaxCapacitorPercent, BattleEngine.CapacitorPercent(Design(armor: 100, hullInitiative: 0, slots: new[] { Slot("Flux Capacitor", 9) })));
            });
        }

        /// <summary>
        /// Two Beam Deflectors (10%) let 81% through. The design used to look for a
        /// "Deflector" property no part has, so deflectors did nothing.
        /// </summary>
        [Test]
        public void DeflectorsCount()
        {
            ShipDesign none = Design(armor: 100, hullInitiative: 0, slots: new HullModule[0]);
            ShipDesign two = Design(armor: 100, hullInitiative: 0, slots: new[] { Slot("Beam Deflector", 2) });

            Assert.Multiple(() =>
            {
                Assert.AreEqual(100, BattleEngine.DeflectorPercent(none));
                Assert.AreEqual(19, two.BeamDeflectors, 1e-9);
                Assert.AreEqual(81, BattleEngine.DeflectorPercent(two));
            });
        }

        /// <summary>
        /// A slot of three Lasers is one weapon of power 30 that knows it stands for three
        /// Lasers of 10, so torpedo slots can be fired one torpedo at a time.
        /// </summary>
        [Test]
        public void AWeaponSlotKnowsHowManyWeaponsItHolds()
        {
            ShipDesign design = Design(armor: 100, hullInitiative: 0, slots: new[] { Slot("Laser", 3) });
            Weapon slot = design.Weapons.Single();

            Assert.Multiple(() =>
            {
                Assert.AreEqual(3, slot.Count);
                Assert.AreEqual(30, slot.Power);
                Assert.AreEqual(10, slot.PowerEach);
                Assert.AreEqual(3, new Weapon(slot).Count, "a copy keeps the count");
            });
        }

        // ---------------------------------------------------------------------------------
        // The battle engine
        // ---------------------------------------------------------------------------------

        /// <summary>
        /// Each ship in a stack comes into battle with full shields; the token holds them all.
        /// </summary>
        [Test]
        public void AStackStartsWithEveryShipsShields()
        {
            ShipDesign design = Design(armor: 100, hullInitiative: 0, slots: new[] { Slot("Mole-skin Shield", 2) });
            Stack stack = StackOf(Us, design, 3, 0, 0);

            Assert.AreEqual(3 * 50, stack.Token.Shields);
        }

        /// <summary>
        /// Highest initiative fires first, counting the hull and computers. The Lasers on
        /// the hull with initiative 1 and a Battle Computer (11) fire before the bare
        /// Lasers (9), though that stack is listed first; the Pulsed Sapper (14) before both.
        /// </summary>
        [Test]
        public void HighestInitiativeFiresFirst()
        {
            Stack bareLaser = StackOf(Us, Design(armor: 100, hullInitiative: 0, slots: new[] { Slot("Laser", 1) }), 1, 0, 0);
            Stack fastLaser = StackOf(Us, Design(armor: 100, hullInitiative: 1, slots: new[] { Slot("Laser", 1), Slot("Battle Computer", 1) }), 1, 0, 0);
            Stack sapper = StackOf(Them, Design(armor: 100, hullInitiative: 0, slots: new[] { Slot("Pulsed Sapper", 1) }), 1, 1, 0);

            List<WeaponDetails> attacks = engine.GenerateAttacks(new List<Stack> { bareLaser, fastLaser, sapper });

            Assert.AreEqual(new[] { 14, 11, 9 }, attacks.Select(attack => attack.Initiative).ToArray());
            Assert.AreSame(sapper, attacks[0].SourceStack);
            Assert.AreSame(fastLaser, attacks[1].SourceStack);
            Assert.AreSame(bareLaser, attacks[2].SourceStack);
        }

        /// <summary>
        /// Three ships with two Lasers each fire 60, less 10% at the Lasers' full range of one
        /// square, here diagonal: 54 into the armor. Nova fired one ship's 20, and a straight
        /// line of 1.4 squares put the target out of reach.
        /// </summary>
        [Test]
        public void BeamsFireForEveryShipAndFallOffWithDistance()
        {
            Stack attacker = StackOf(Us, Design(armor: 100, hullInitiative: 0, slots: new[] { Slot("Laser", 2) }), 3, 0, 0);
            Stack target = StackOf(Them, Design(armor: 1000, hullInitiative: 0, slots: new HullModule[0]), 1, 1, 1);
            attacker.Target = target;

            Assert.IsTrue(FireAll(attacker, target));
            Assert.AreEqual(1000 - 54, target.Token.Armor);
        }

        [Test]
        public void ABeamHoldsFireOutOfReach()
        {
            Stack attacker = StackOf(Us, Design(armor: 100, hullInitiative: 0, slots: new[] { Slot("Laser", 1) }), 1, 0, 0);
            Stack target = StackOf(Them, Design(armor: 1000, hullInitiative: 0, slots: new HullModule[0]), 1, 2, 1);
            attacker.Target = target;

            Assert.IsFalse(FireAll(attacker, target));
            Assert.AreEqual(1000, target.Token.Armor);
        }

        /// <summary>
        /// A starbase's Laser reaches two squares, at 80% (100 - 10 x 2 / 1).
        /// </summary>
        [Test]
        public void AStarbaseFiresOneSquarePastItsRange()
        {
            Stack starbase = StackOf(Us, Design(armor: 100, hullInitiative: 0, slots: new[] { Slot("Laser", 1) }, starbase: true), 1, 0, 0);
            Stack target = StackOf(Them, Design(armor: 1000, hullInitiative: 0, slots: new HullModule[0]), 1, 2, 0);
            starbase.Target = target;

            Assert.IsTrue(starbase.IsStarbase);
            Assert.IsTrue(FireAll(starbase, target));
            Assert.AreEqual(1000 - 8, target.Token.Armor);
        }

        /// <summary>
        /// Capacitors raise beam damage and the target's deflectors cut it: a Laser (10) with
        /// two Energy Capacitors (121%) at two Beam Deflectors (81%) does 12 x 81 / 100 = 9.
        /// </summary>
        [Test]
        public void CapacitorsAndDeflectorsChangeBeamDamage()
        {
            Stack attacker = StackOf(Us, Design(armor: 100, hullInitiative: 0, slots: new[] { Slot("Laser", 1), Slot("Energy Capacitor", 2) }), 1, 0, 0);
            Stack target = StackOf(Them, Design(armor: 1000, hullInitiative: 0, slots: new[] { Slot("Beam Deflector", 2) }), 1, 0, 0);
            attacker.Target = target;

            Assert.IsTrue(FireAll(attacker, target));
            Assert.AreEqual(1000 - 9, target.Token.Armor);
        }

        /// <summary>
        /// A sapper's 82 takes the target's 25 of shields and nothing more. It used to go on
        /// into the armor.
        /// </summary>
        [Test]
        public void ASapperOnlyDrainsShields()
        {
            Stack attacker = StackOf(Us, Design(armor: 100, hullInitiative: 0, slots: new[] { Slot("Pulsed Sapper", 1) }), 1, 0, 0);
            Stack target = StackOf(Them, Design(armor: 100, hullInitiative: 0, slots: new[] { Slot("Mole-skin Shield", 1) }), 1, 0, 0);
            attacker.Target = target;

            Assert.IsTrue(FireAll(attacker, target));
            Assert.AreEqual(0, target.Token.Shields);
            Assert.AreEqual(100, target.Token.Armor);
        }

        /// <summary>
        /// A Gatling Gun (31, range 2) hits every enemy within two squares for its full 31,
        /// with no falloff, and leaves friends and enemies further off alone. It used to hit
        /// only the target.
        /// </summary>
        [Test]
        public void AGatlingHitsEveryEnemyInReachAtFullPower()
        {
            Stack gatling = StackOf(Us, Design(armor: 100, hullInitiative: 0, slots: new[] { Slot("Gatling Gun", 1) }), 1, 5, 5);
            ShipDesign hulk = Design(armor: 1000, hullInitiative: 0, slots: new HullModule[0]);
            Stack near = StackOf(Them, hulk, 1, 5, 6);
            Stack edge = StackOf(Them, hulk, 1, 7, 7);
            Stack far = StackOf(Them, hulk, 1, 8, 8);
            Stack friend = StackOf(Us, hulk, 1, 5, 5);
            gatling.Target = near;

            List<Stack> stacks = new List<Stack> { gatling, near, edge, far, friend };
            foreach (WeaponDetails attack in engine.GenerateAttacks(stacks).Where(a => a.SourceStack == gatling))
            {
                Assert.IsTrue(engine.ProcessAttack(attack, stacks));
            }

            Assert.Multiple(() =>
            {
                Assert.AreEqual(1000 - 31, near.Token.Armor, "one square off");
                Assert.AreEqual(1000 - 31, edge.Token.Armor, "two squares off, no falloff");
                Assert.AreEqual(1000, far.Token.Armor, "three squares off");
                Assert.AreEqual(1000, friend.Token.Armor, "a friend");
            });
        }

        /// <summary>
        /// Two ships with two Beta Torpedoes (12, 45%) fire four torpedoes, each rolled:
        /// 10 and 44 hit, 50 and 90 miss. The misses take 2 x 12 / 8 = 3 off the shields; the
        /// hits put 2 x 12 / 2 = 12 on the shields and 12 on the armor. Nova rolled once
        /// for the whole slot, for one ship.
        /// </summary>
        [Test]
        public void EachTorpedoRollsToHit()
        {
            Stack attacker = StackOf(Us, Design(armor: 100, hullInitiative: 0, slots: new[] { Slot("Beta Torpedo", 2) }), 2, 0, 0);
            Stack target = StackOf(Them, Design(armor: 500, hullInitiative: 0, slots: new[] { Slot("Mole-skin Shield", 4) }), 1, 1, 0);
            attacker.Target = target;
            dice.Script(10, 50, 44, 90);

            Assert.IsTrue(FireAll(attacker, target));
            Assert.Multiple(() =>
            {
                Assert.AreEqual(4, dice.Rolls, "one roll a torpedo");
                Assert.AreEqual(100 - 3 - 12, target.Token.Shields);
                Assert.AreEqual(500 - 12, target.Token.Armor);
            });
        }

        /// <summary>
        /// A Jihad Missile (85) does double damage, 170, to a target whose shields are down.
        /// At a target with shields it does 85 / 2 = 42 at the shields (25 taken, 17 through)
        /// and 42 at the armor: 59 armor in all. The odd point is lost, as in the original game.
        /// </summary>
        [Test]
        public void CapitalMissilesDoDoubleDamageOnceShieldsAreDown()
        {
            ShipDesign missileShip = Design(armor: 100, hullInitiative: 0, slots: new[] { Slot("Jihad Missile", 1) });

            Stack attacker = StackOf(Us, missileShip, 1, 0, 0);
            Stack bare = StackOf(Them, Design(armor: 1000, hullInitiative: 0, slots: new HullModule[0]), 1, 0, 0);
            attacker.Target = bare;
            dice.Script(0);
            Assert.IsTrue(FireAll(attacker, bare));
            Assert.AreEqual(1000 - 170, bare.Token.Armor, "shields down: double damage");

            NewBattle();
            attacker = StackOf(Us, missileShip, 1, 0, 0);
            Stack shielded = StackOf(Them, Design(armor: 1000, hullInitiative: 0, slots: new[] { Slot("Mole-skin Shield", 1) }), 1, 0, 0);
            attacker.Target = shielded;
            dice.Script(0);
            Assert.IsTrue(FireAll(attacker, shielded));
            Assert.AreEqual(0, shielded.Token.Shields);
            Assert.AreEqual(1000 - 59, shielded.Token.Armor, "shields up: normal damage");
        }

        /// <summary>
        /// A roll of 50 misses with a bare Beta Torpedo (45%), hits with a Battle Computer
        /// (56%), and misses again when the target's Jammer 20 cancels the computer (45%).
        /// Nova ignored computers and jammers.
        /// </summary>
        [TestCase(false, false, false)]
        [TestCase(true, false, true)]
        [TestCase(true, true, false)]
        public void ComputersAndJammersChangeTheChanceToHit(bool computer, bool jammer, bool hits)
        {
            List<HullModule> attackerSlots = new List<HullModule> { Slot("Beta Torpedo", 1) };
            if (computer)
            {
                attackerSlots.Add(Slot("Battle Computer", 1));
            }

            List<HullModule> targetSlots = new List<HullModule>();
            if (jammer)
            {
                targetSlots.Add(Slot("Jammer 20", 1));
            }

            Stack attacker = StackOf(Us, Design(armor: 100, hullInitiative: 0, slots: attackerSlots.ToArray()), 1, 0, 0);
            Stack target = StackOf(Them, Design(armor: 1000, hullInitiative: 0, slots: targetSlots.ToArray()), 1, 0, 0);
            attacker.Target = target;
            dice.Script(50);

            Assert.IsTrue(FireAll(attacker, target));
            Assert.AreEqual(hits ? 1000 - 12 : 1000, target.Token.Armor);
        }

        /// <summary>
        /// More than 200 torpedoes are not rolled one by one: 300 at 45% is 135 hits.
        /// </summary>
        [Test]
        public void ABigSalvoIsWorkedOutNotRolled()
        {
            Assert.Multiple(() =>
            {
                Assert.AreEqual(135, engine.CountTorpedoHits(300, 45));
                Assert.AreEqual(4, engine.CountTorpedoHits(4, 100));
                Assert.AreEqual(0, engine.CountTorpedoHits(4, 0));
                Assert.AreEqual(0, dice.Rolls, "no dice");
            });
        }

        // ---------------------------------------------------------------------------------
        // Battle speed
        // ---------------------------------------------------------------------------------

        /// <summary>
        /// Each ship takes into battle its share of its fleet's cargo, by cargo capacity, and
        /// the cargo slows it as its own mass would (FreeStars' Stack, craig-stars'
        /// getCargoPerShip and the original agree). Two 200 kT freighters carrying 280 kT hold
        /// 140 each: 265 kT a ship, three quarters off the 2 an Interspace 10 gives a light
        /// ship. A warship in the same fleet holds none of it: 125 kT, a quarter off.
        /// </summary>
        [Test]
        public void AStackCarriesItsShareOfTheFleetsCargo()
        {
            ShipDesign freighter = Design(100, 0, new[] { Slot("Interspace 10", 1) }, cargo: 200);
            ShipDesign warship = Design(100, 0, new[] { Slot("Interspace 10", 1) });

            Fleet fleet = new Fleet("Convoy", Us, nextFleetId++, new NovaPoint(0, 0));
            ShipToken freighters = new ShipToken(freighter, 2);
            ShipToken warships = new ShipToken(warship, 1);
            fleet.Composition.Add(freighters.Key, freighters);
            fleet.Composition.Add(warships.Key, warships);
            fleet.Cargo.Ironium = 280;

            List<Stack> stacks = engine.BuildFleetStacks(fleet);
            Stack freighterStack = stacks.Single(stack => stack.Token.Design == freighter);
            Stack warshipStack = stacks.Single(stack => stack.Token.Design == warship);

            Assert.AreEqual(140, freighterStack.CargoMassPerShip, "each freighter's share");
            Assert.AreEqual(1.25, freighterStack.BattleSpeed, "the freighters");
            Assert.AreEqual(0, warshipStack.CargoMassPerShip, "the warship's share");
            Assert.AreEqual(1.75, warshipStack.BattleSpeed, "the warship");
            Assert.AreEqual(1.25, new Stack(freighterStack).BattleSpeed, "the battle report's copy");
        }

        /// <summary>
        /// A War Monger's stacks move half a square a round faster.
        /// </summary>
        [Test]
        public void AWarMongersStacksMoveHalfASquareFaster()
        {
            ShipDesign design = Design(100, 0, new[] { Slot("Interspace 10", 1) });
            server.AllEmpires[Us].Race.Traits.SetPrimary("WM");

            Assert.AreEqual(1.75, StackOf(Them, design, 1, 0, 0).BattleSpeed, "not a War Monger");
            Assert.AreEqual(2.25, StackOf(Us, design, 1, 0, 0).BattleSpeed, "a War Monger");
        }

        /// <summary>
        /// An Energy Dampener slows every ship in the battle, on both sides, by a square a
        /// round, to no less than 1/2; a starbase doesn't move anyway (FreeStars' Battle,
        /// craig-stars' prepareBattle and the original's battle code agree). Nova ignored it.
        /// </summary>
        [Test]
        public void ADampenerSlowsEveryShipInTheBattle()
        {
            ShipDesign dampened = Design(100, 0, new[] { Slot("Interspace 10", 1), Slot("Energy Dampener", 1) });
            ShipDesign fast = Design(100, 0, new[] { Slot("Interspace 10", 1) });
            ShipDesign slow = Design(100, 0, new[] { Slot("Long Hump 6", 1) });
            ShipDesign starbase = Design(100, 0, new HullModule[0], starbase: true);
            Assert.AreEqual(1.75, dampened.BattleSpeed, "the dampener's own ship, undampened");
            Assert.AreEqual(1.75, fast.BattleSpeed, "the fast ship, undampened");
            Assert.AreEqual(0.75, slow.BattleSpeed, "the slow ship, undampened");

            List<Stack> stacks = engine.GenerateStacks(new List<Fleet>
            {
                FleetOf(Us, dampened, 1),
                FleetOf(Them, fast, 2),
                FleetOf(Them, slow, 1),
                FleetOf(Them, starbase, 1),
            });

            Assert.AreEqual(0.75, SpeedOf(stacks, dampened), "the dampener's own ship");
            Assert.AreEqual(0.75, SpeedOf(stacks, fast), "the enemy's fast ships");
            Assert.AreEqual(0.5, SpeedOf(stacks, slow), "the enemy's slow ship: never below 1/2");
            Assert.AreEqual(0.0, SpeedOf(stacks, starbase), "the enemy's starbase");
            Assert.AreEqual(0.75, new Stack(stacks.Single(stack => stack.Token.Design == fast)).BattleSpeed, "the battle report's copy");
        }

        /// <summary>
        /// Dampeners don't add up: two on one side and one on the other slow the battle by a
        /// square, not three.
        /// </summary>
        [Test]
        public void DampenersInOneBattleDoNotAddUp()
        {
            ShipDesign ours = Design(100, 0, new[] { Slot("Interspace 10", 1), Slot("Energy Dampener", 2) });
            ShipDesign theirs = Design(100, 0, new[] { Slot("Interspace 10", 1), Slot("Energy Dampener", 1) });

            List<Stack> stacks = engine.GenerateStacks(new List<Fleet> { FleetOf(Us, ours, 1), FleetOf(Them, theirs, 1) });

            Assert.AreEqual(0.75, SpeedOf(stacks, ours), "ours");
            Assert.AreEqual(0.75, SpeedOf(stacks, theirs), "theirs");
        }

        /// <summary>
        /// With no dampener in the battle, nobody is slowed.
        /// </summary>
        [Test]
        public void WithNoDampenerNobodyIsSlowed()
        {
            ShipDesign ours = Design(100, 0, new[] { Slot("Interspace 10", 1) });
            ShipDesign theirs = Design(100, 0, new[] { Slot("Interspace 10", 1) });

            List<Stack> stacks = engine.GenerateStacks(new List<Fleet> { FleetOf(Us, ours, 1), FleetOf(Them, theirs, 1) });

            Assert.AreEqual(1.75, SpeedOf(stacks, ours), "ours");
            Assert.AreEqual(1.75, SpeedOf(stacks, theirs), "theirs");
        }

        // ---------------------------------------------------------------------------------
        // Regenerating Shields
        // ---------------------------------------------------------------------------------

        /// <summary>
        /// A Regenerating Shields race's stacks get back a tenth of each ship's full shields a
        /// round, up to full: three ships of 100 shields each, at 150 in all, get 30 back.
        /// Shields that are down stay down (the original's RegenShield and craig-stars'
        /// regenerateShields agree). Nova regenerated nothing.
        /// </summary>
        [TestCase(150, 180)]
        [TestCase(280, 300)]
        [TestCase(300, 300)]
        [TestCase(0, 0)]
        public void RegeneratingShieldsComeBackATenthARound(double before, double after)
        {
            server.AllEmpires[Us].Race.Traits.Add("RS");
            Stack stack = StackOf(Us, Design(100, 0, new[] { Slot("Mole-skin Shield", 4) }), 3, 0, 0);
            stack.Token.Shields = before;

            engine.RegenerateShields(new List<Stack> { stack });

            Assert.AreEqual(after, stack.Token.Shields);
        }

        /// <summary>
        /// Each ship's tenth is rounded down, as in the original (full shield / 10, a ship at a
        /// time): 25 shields a ship give 2 back, so three ships get 6. (craig-stars rounds a
        /// tenth of the stack's 75 to the nearest, 8.)
        /// </summary>
        [Test]
        public void EachShipsTenthIsRoundedDown()
        {
            server.AllEmpires[Us].Race.Traits.Add("RS");
            Stack stack = StackOf(Us, Design(100, 0, new[] { Slot("Mole-skin Shield", 1) }), 3, 0, 0);
            stack.Token.Shields = 30;

            engine.RegenerateShields(new List<Stack> { stack });

            Assert.AreEqual(36, stack.Token.Shields);
        }

        /// <summary>
        /// Only a Regenerating Shields race's shields come back, and not a destroyed stack's.
        /// </summary>
        [Test]
        public void OnlyARegeneratingRacesLiveStacksRegenerate()
        {
            server.AllEmpires[Us].Race.Traits.Add("RS");
            ShipDesign design = Design(100, 0, new[] { Slot("Mole-skin Shield", 4) });
            Stack theirs = StackOf(Them, design, 1, 0, 0);
            Stack wreck = StackOf(Us, design, 1, 0, 0);
            theirs.Token.Shields = 50;
            wreck.Token.Shields = 50;
            wreck.Token.Armor = 0;

            engine.RegenerateShields(new List<Stack> { theirs, wreck });

            Assert.AreEqual(50, theirs.Token.Shields, "not a Regenerating Shields race");
            Assert.AreEqual(50, wreck.Token.Shields, "destroyed");
        }

        /// <summary>
        /// Shields come back at the start of every round but the first (the original and
        /// craig-stars agree). Here our ship destroys the target in the first round, the
        /// second round starts with our shields regenerating once, and then the battle is over.
        /// </summary>
        [Test]
        public void ShieldsComeBackFromTheSecondRound()
        {
            server.AllEmpires[Us].Race.Traits.Add("RS");
            Stack ours = StackOf(Us, Design(100, 0, new[] { Slot("Laser", 1), Slot("Mole-skin Shield", 4) }), 1, 0, 0);
            Stack target = StackOf(Them, Design(1, 0, new HullModule[0]), 1, 1, 0);
            ours.Token.Shields = 50;

            engine.DoBattle(new List<Stack> { ours, target });

            Assert.IsTrue(target.IsDestroyed, "the target goes in the first round");
            Assert.AreEqual(60, ours.Token.Shields, "one tenth back, at the start of round 2");
        }

        // ---------------------------------------------------------------------------------
        // Every battle in a turn
        // ---------------------------------------------------------------------------------

        /// <summary>
        /// A place where two races meet but nobody has a target (here, two unarmed ships) has
        /// no battle, and the battles after it in the turn still happen. Nova stopped at the
        /// first such place (Run returned instead of going on to the next), so every later
        /// battle that turn was skipped.
        /// </summary>
        [Test]
        public void ABattleAfterAPlaceWithNoTargetsStillHappens()
        {
            ShipDesign unarmed = Design(10, 0, new[] { Slot("Long Hump 6", 1) });
            ShipDesign armed = Design(100, 0, new[] { Slot("Interspace 10", 1), Slot("Laser", 1) });

            // The engine looks first where our first fleet is.
            PlaceFleet(Us, unarmed, 100, 100);
            PlaceFleet(Them, unarmed, 100, 100);
            PlaceFleet(Us, armed, 200, 200);
            PlaceFleet(Them, unarmed, 200, 200);

            engine.Run();

            List<BattleReport> ours = server.AllEmpires[Us].BattleReports;
            Assert.AreEqual(1, ours.Count, "one battle");
            Assert.AreEqual(Location(200, 200), ours[0].Location, "where the armed ship is");
        }

        /// <summary>
        /// Each battle in a turn has its own report. Nova wrote every battle of the turn into
        /// one report, so a player's list held that one report again and again, all at the
        /// last battle's place.
        /// </summary>
        [Test]
        public void EachBattleHasItsOwnReport()
        {
            ShipDesign unarmed = Design(10, 0, new[] { Slot("Long Hump 6", 1) });
            ShipDesign armed = Design(100, 0, new[] { Slot("Interspace 10", 1), Slot("Laser", 1) });

            PlaceFleet(Us, armed, 100, 100);
            PlaceFleet(Them, unarmed, 100, 100);
            PlaceFleet(Us, armed, 200, 200);
            PlaceFleet(Them, unarmed, 200, 200);

            engine.Run();

            List<BattleReport> ours = server.AllEmpires[Us].BattleReports;
            Assert.AreEqual(2, ours.Count, "two battles");
            Assert.AreNotSame(ours[0], ours[1], "two reports");
            Assert.AreEqual(Location(100, 100), ours[0].Location, "the first");
            Assert.AreEqual(Location(200, 200), ours[1].Location, "the second");
        }

        /// <summary>
        /// A player hears only of the battles they were in. With one report for the turn, a
        /// player in the first battle only was told of the second too, as a battle of theirs.
        /// </summary>
        [Test]
        public void APlayerHearsOnlyOfTheirOwnBattles()
        {
            const ushort Others = 3;
            EmpireData others = new EmpireData();
            others.Id = Others;
            others.BattlePlans["Default"] = new BattlePlan();
            server.AllEmpires[Others] = others;
            server.AllEmpires[Us].EmpireReports.Add(Others, new EmpireIntel(others));
            others.EmpireReports.Add(Us, new EmpireIntel(server.AllEmpires[Us]));
            server.AllEmpires[Us].EmpireReports[Others].Relation = PlayerRelation.Enemy;
            others.EmpireReports[Us].Relation = PlayerRelation.Enemy;

            ShipDesign unarmed = Design(10, 0, new[] { Slot("Long Hump 6", 1) });
            ShipDesign armed = Design(100, 0, new[] { Slot("Interspace 10", 1), Slot("Laser", 1) });

            PlaceFleet(Us, armed, 100, 100);
            PlaceFleet(Others, unarmed, 100, 100);
            PlaceFleet(Us, armed, 200, 200);
            PlaceFleet(Them, unarmed, 200, 200);

            engine.Run();

            Assert.AreEqual(1, BattleMessages(Others), "the others' messages");
            Assert.AreEqual(1, others.BattleReports.Count, "the others' reports");
            Assert.AreEqual(Location(100, 100), others.BattleReports[0].Location, "the others' battle");
            Assert.AreEqual(1, BattleMessages(Them), "their messages");
            Assert.AreEqual(2, BattleMessages(Us), "our messages");
        }

        // ---------------------------------------------------------------------------------
        // Helpers
        // ---------------------------------------------------------------------------------

        /// <summary>
        /// Fire every weapon slot of the attacker.
        /// </summary>
        /// <returns>True if they all fired.</returns>
        private bool FireAll(Stack attacker, Stack target)
        {
            List<Stack> stacks = new List<Stack> { attacker, target };
            bool fired = true;
            foreach (WeaponDetails attack in engine.GenerateAttacks(stacks).Where(a => a.SourceStack == attacker))
            {
                fired &= engine.ProcessAttack(attack, stacks);
            }

            return fired;
        }

        private HullModule Slot(string partName, int count)
        {
            Component part = allComponents.Fetch(partName);
            Assert.IsNotNull(part, "components.xml has the " + partName);

            HullModule module = new HullModule();
            module.AllocatedComponent = part;
            module.ComponentCount = count;
            return module;
        }

        /// <summary>
        /// A design on a plain 100 kT hull (no shields or weapons of its own) with the given parts.
        /// </summary>
        private ShipDesign Design(int armor, int hullInitiative, HullModule[] slots, bool starbase = false, int cargo = 0)
        {
            Hull hull = new Hull();
            hull.FuelCapacity = starbase ? 0 : 100;   // Nova's sign of a starbase hull
            hull.BaseCargo = cargo;
            hull.ArmorStrength = armor;
            hull.BattleInitiative = hullInitiative;
            hull.Modules = new List<HullModule>(slots);

            Component hullComponent = new Component();
            hullComponent.Name = "Test Hull";
            hullComponent.Mass = 100;
            hullComponent.Cost = new Resources(1, 1, 1, 1);
            hullComponent.Properties.Add("Hull", hull);

            ShipDesign design = new ShipDesign(nextDesignId++);
            design.Name = "Test Design " + design.Key;
            design.Blueprint = hullComponent;
            design.Update();
            return design;
        }

        /// <summary>
        /// A battle stack of the given ships, at a square of the battle board.
        /// </summary>
        private Stack StackOf(ushort owner, ShipDesign design, int ships, int x, int y)
        {
            Stack stack = engine.BuildFleetStacks(FleetOf(owner, design, ships)).Single();
            stack.Position = new NovaPoint(x, y);
            return stack;
        }

        /// <summary>
        /// A fleet of the given ships.
        /// </summary>
        private Fleet FleetOf(ushort owner, ShipDesign design, int ships)
        {
            Fleet fleet = new Fleet("Test Fleet " + nextFleetId, owner, nextFleetId++, new NovaPoint(0, 0));
            ShipToken token = new ShipToken(design, ships);
            fleet.Composition.Add(token.Key, token);
            return fleet;
        }

        /// <summary>
        /// A fleet of one ship at the given place, in its owner's fleets, for the engine to find.
        /// </summary>
        private Fleet PlaceFleet(ushort owner, ShipDesign design, int x, int y)
        {
            Fleet fleet = FleetOf(owner, design, 1);
            fleet.Position = new NovaPoint(x, y);
            server.AllEmpires[owner].OwnedFleets.Add(fleet);
            return fleet;
        }

        /// <summary>
        /// How a battle report names a place in deep space.
        /// </summary>
        private static string Location(int x, int y)
        {
            return "coordinates " + new NovaPoint(x, y).ToString();
        }

        /// <summary>
        /// How many "There was a battle" messages the given player got.
        /// </summary>
        private int BattleMessages(ushort empire)
        {
            return server.AllMessages.Count(message => message.Audience == empire && message.Type == "BattleReport");
        }

        /// <summary>
        /// The battle speed of the one stack of the given design.
        /// </summary>
        private static double SpeedOf(List<Stack> stacks, ShipDesign design)
        {
            return stacks.Single(stack => stack.Token.Design == design).BattleSpeed;
        }

        /// <summary>
        /// Dice the test sets: Next(n) gives the scripted rolls in order, and fails the test
        /// if it runs out. Every other draw fails the test.
        /// </summary>
        private class ScriptedRandom : Random
        {
            private readonly Queue<int> rolls = new Queue<int>();

            public int Rolls { get; private set; }

            public void Script(params int[] values)
            {
                foreach (int value in values)
                {
                    rolls.Enqueue(value);
                }
            }

            public override int Next(int maxValue)
            {
                Assert.Greater(rolls.Count, 0, "the test scripted enough dice");
                Assert.AreEqual(100, maxValue, "dice are rolled out of 100");
                Rolls++;
                return rolls.Dequeue();
            }

            public override int Next(int minValue, int maxValue)
            {
                Assert.Fail("unexpected roll Next({0}, {1})", minValue, maxValue);
                return 0;
            }

            public override int Next()
            {
                Assert.Fail("unexpected roll Next()");
                return 0;
            }

            public override double NextDouble()
            {
                Assert.Fail("unexpected roll NextDouble()");
                return 0;
            }
        }
    }
}
