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
    using System.IO;

    using Nova.Common;
    using Nova.Server.NewGame;

    using NUnit.Framework;

    /// <summary>
    /// Where the New Game window puts a game, and whether one is there already.
    /// </summary>
    /// <remarks>
    /// The window used to offer the default game's folder whatever the new game was called, and
    /// wrote over the game in it without asking.
    /// <para>
    /// Everything on disk here is in a temp folder, nova.conf included, so a run never touches
    /// the player's own config or games.
    /// </para>
    /// </remarks>
    [TestFixture]
    public class NewGameFolderTest
    {
        private const string SavedGames = @"C:\Games\Stars! Nova";

        private string root;

        [SetUp]
        public void SetUp()
        {
            root = Path.Combine(Path.GetTempPath(), "NovaNewGameFolderTest-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(root);
            FileSearcher.ConfigFileOverride = Path.Combine(root, Global.ConfigFileName);
        }

        [TearDown]
        public void TearDown()
        {
            FileSearcher.ConfigFileOverride = null;
            Directory.Delete(root, true);
        }

        [Test]
        public void TheFolderStartsNamedAfterTheGame()
        {
            Assert.AreEqual(SavedGames + @"\Feel the Nova", NewFolder().FullPath);
        }

        [Test]
        public void TheFolderFollowsTheGamesName()
        {
            NewGameFolder folder = NewFolder();

            folder.FollowName("Test A");
            Assert.AreEqual(SavedGames + @"\Test A", folder.FullPath);

            folder.FollowName("Test B");
            Assert.AreEqual(SavedGames + @"\Test B", folder.FullPath);
        }

        /// <summary>
        /// The window puts each new folder in its box, and the box then reports a change. That
        /// isn't the player's doing, so the folder must go on following the name.
        /// </summary>
        [Test]
        public void ShowingTheFolderInItsBoxIsNotAChoice()
        {
            NewGameFolder folder = NewFolder();

            folder.FollowName("Test A");
            folder.TextChanged(folder.FullPath);
            folder.FollowName("Test B");

            Assert.AreEqual(SavedGames + @"\Test B", folder.FullPath);
        }

        [Test]
        public void AFolderThePlayerTypedStays()
        {
            NewGameFolder folder = NewFolder();

            folder.TextChanged(@"D:\Mine");
            folder.FollowName("Test A");

            Assert.AreEqual(@"D:\Mine", folder.FullPath);
        }

        /// <summary>
        /// Typing the offered folder back in, letter by letter, is still the player's folder.
        /// </summary>
        [Test]
        public void AFolderTypedBackAsItWasStays()
        {
            NewGameFolder folder = NewFolder();
            string offered = folder.FullPath;

            folder.TextChanged(offered + "x");
            folder.TextChanged(offered);
            folder.FollowName("Test A");

            Assert.AreEqual(offered, folder.FullPath);
        }

        /// <summary>
        /// Browse counts as a choice even when it comes back with the folder already offered,
        /// which leaves the box's text as it was.
        /// </summary>
        [TestCase(@"D:\Mine")]
        [TestCase(SavedGames + @"\Feel the Nova")]
        public void AFolderPickedWithBrowseStays(string picked)
        {
            NewGameFolder folder = NewFolder();

            folder.Choose(picked);
            folder.FollowName("Test A");

            Assert.AreEqual(picked, folder.FullPath);
        }

        [TestCase("Feel the Nova", "Feel the Nova")]
        [TestCase("Mk. II (v1.2) #3", "Mk. II (v1.2) #3")]
        [TestCase("What now?", "What now_")]
        [TestCase("Us: them", "Us_ them")]
        [TestCase(@"a/b\c", "a_b_c")]
        [TestCase("<\"*|>", "_____")]
        [TestCase("tab\there", "tab_here")]
        [TestCase("  Padded  ", "Padded")]
        [TestCase("Wait for it...", "Wait for it")]
        [TestCase("Odd end. . ", "Odd end")]
        [TestCase("", NewGameFolder.UnnamedGame)]
        [TestCase(null, NewGameFolder.UnnamedGame)]
        [TestCase("   ", NewGameFolder.UnnamedGame)]
        [TestCase(".", NewGameFolder.UnnamedGame)]
        [TestCase("..", NewGameFolder.UnnamedGame)]
        [TestCase(@"..\..", ".._")]
        [TestCase("con", "_con")]
        [TestCase("NUL.backup", "_NUL.backup")]
        [TestCase("Com1", "_Com1")]
        [TestCase("Contact", "Contact")]
        public void AGamesNameBecomesAnAllowedFolderName(string gameName, string expected)
        {
            Assert.AreEqual(expected, NewGameFolder.SafeName(gameName));
        }

        /// <summary>
        /// The names above really can be made, and land directly in the saved games folder.
        /// </summary>
        [TestCase("What now?")]
        [TestCase("Us: them")]
        [TestCase(@"..\..\Elsewhere")]
        [TestCase("..")]
        [TestCase("Wait for it...")]
        [TestCase("con")]
        [TestCase("")]
        public void TheFolderCanBeMadeAndIsInTheSavedGamesFolder(string gameName)
        {
            NewGameFolder folder = new NewGameFolder(root, gameName);

            DirectoryInfo made = Directory.CreateDirectory(folder.FullPath);

            Assert.IsTrue(Directory.Exists(folder.FullPath));
            Assert.AreEqual(root, made.Parent.FullName);
            Assert.AreEqual(1, Directory.GetDirectories(root).Length);
        }

        [Test]
        public void AFolderThatIsNotThereHoldsNoGame()
        {
            Assert.IsEmpty(NewGameFolder.GamesIn(Path.Combine(root, "Not there")));
        }

        /// <summary>
        /// The player can type anything in the box, or nothing.
        /// </summary>
        [TestCase(null)]
        [TestCase("")]
        [TestCase("not<a>path")]
        public void TextThatIsNoFolderHoldsNoGame(string folder)
        {
            Assert.IsEmpty(NewGameFolder.GamesIn(folder));
        }

        /// <summary>
        /// Races, orders and a bigger folder of games beside it aren't a game in this folder.
        /// </summary>
        [Test]
        public void AFolderWithoutAStateFileHoldsNoGame()
        {
            File.WriteAllText(Path.Combine(root, "Humanoid.race"), "");
            File.WriteAllText(Path.Combine(root, "Humanoid.orders"), "");
            File.WriteAllText(Path.Combine(root, "sstate"), "");
            File.WriteAllText(Path.Combine(root, "Old.sstate.bak"), "");
            string other = Path.Combine(root, "Other Game");
            Directory.CreateDirectory(other);
            File.WriteAllText(Path.Combine(other, "Other Game.sstate"), "");

            Assert.IsEmpty(NewGameFolder.GamesIn(root));
        }

        /// <summary>
        /// Any game counts, not only one with the new game's name.
        /// </summary>
        [TestCase("Feel the Nova.sstate")]
        [TestCase("Some Other Game.SSTATE")]
        [TestCase(".sstate")]
        public void AFolderWithAStateFileHoldsAGame(string stateFile)
        {
            File.WriteAllText(Path.Combine(root, stateFile), "");
            File.WriteAllText(Path.Combine(root, "Humanoid.intel"), "");

            Assert.AreEqual(new[] { stateFile }, NewGameFolder.GamesIn(root));
        }

        /// <summary>
        /// A game whose name can't be a file name is created all the same, and found again by
        /// the check for a game in the folder.
        /// </summary>
        [Test]
        public void AGameWithAnAwkwardNameIsCreatedAndFoundAgain()
        {
            string gameName = GameSettings.Data.GameName;
            string settingsPathName = GameSettings.Data.SettingsPathName;
            int numberOfStars = GameSettings.Data.NumberOfStars;
            try
            {
                GameSettings.Data.GameName = "What now: war?";
                NewGameFolder folder = new NewGameFolder(root, GameSettings.Data.GameName);
                Directory.CreateDirectory(folder.FullPath);

                Gameinitializer.Initialize(folder.FullPath, new List<PlayerSettings>(), new Dictionary<string, Race>());
                GameSettings.Save();

                Assert.AreEqual(new[] { "What now_ war_.sstate" }, NewGameFolder.GamesIn(folder.FullPath));
                Assert.IsTrue(File.Exists(Path.Combine(folder.FullPath, "What now_ war_.settings")));
                Assert.AreEqual("What now: war?", GameSettings.Data.GameName, "The game keeps its own name.");
            }
            finally
            {
                GameSettings.Data.GameName = gameName;
                GameSettings.Data.SettingsPathName = settingsPathName;
                GameSettings.Data.NumberOfStars = numberOfStars;
            }
        }

        private static NewGameFolder NewFolder()
        {
            return new NewGameFolder(SavedGames, "Feel the Nova");
        }
    }
}
