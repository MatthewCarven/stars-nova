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

namespace Nova.Common
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using System.Linq;

    /// <summary>
    /// The folder a new game will be created in. It is named after the game until the player
    /// chooses a folder, and from then on it stays where they put it.
    /// </summary>
    public class NewGameFolder
    {
        /// <summary>
        /// Stands in for a game name with nothing in it that a file name can use.
        /// </summary>
        public const string UnnamedGame = "New Game";

        /// <summary>
        /// Names Windows keeps for devices, with or without an extension.
        /// </summary>
        private static readonly string[] DeviceNames =
        {
            "CON", "PRN", "AUX", "NUL",
            "COM1", "COM2", "COM3", "COM4", "COM5", "COM6", "COM7", "COM8", "COM9",
            "LPT1", "LPT2", "LPT3", "LPT4", "LPT5", "LPT6", "LPT7", "LPT8", "LPT9"
        };

        private readonly string savedGames;
        private bool chosenByPlayer;

        /// <summary>
        /// Initializes a new instance of the NewGameFolder class.
        /// </summary>
        /// <param name="savedGames">The folder that games' own folders go in.</param>
        /// <param name="gameName">The game's name to start with.</param>
        public NewGameFolder(string savedGames, string gameName)
        {
            this.savedGames = savedGames;
            FollowName(gameName);
        }

        /// <summary>
        /// Gets the folder the game will be created in.
        /// </summary>
        public string FullPath { get; private set; }

        /// <summary>
        /// The game's name changed: move the folder to match, unless the player has chosen one.
        /// </summary>
        public void FollowName(string gameName)
        {
            if (!chosenByPlayer)
            {
                FullPath = Path.Combine(savedGames, SafeName(gameName));
            }
        }

        /// <summary>
        /// The player picked this folder, even if it is the one already offered.
        /// </summary>
        public void Choose(string folder)
        {
            chosenByPlayer = true;
            FullPath = folder;
        }

        /// <summary>
        /// The text of the folder box changed. That is the player's choice only if it isn't
        /// what <see cref="FollowName"/> has just had put there.
        /// </summary>
        public void TextChanged(string text)
        {
            if (text != FullPath)
            {
                Choose(text);
            }
        }

        /// <summary>
        /// A game's name as a file or folder can carry it. Most names come back unchanged.
        /// </summary>
        /// <remarks>
        /// Windows drops dots and spaces from the end of a folder's name, so a game called
        /// ".." would otherwise land in the folder above.
        /// </remarks>
        public static string SafeName(string gameName)
        {
            char[] notAllowed = Path.GetInvalidFileNameChars();
            string name = new string((gameName ?? "").Trim().Select(c => notAllowed.Contains(c) ? '_' : c).ToArray());
            name = name.TrimEnd('.', ' ');

            if (name.Length == 0)
            {
                return UnnamedGame;
            }

            string beforeDot = name.Split('.')[0].TrimEnd();
            return DeviceNames.Contains(beforeDot, StringComparer.OrdinalIgnoreCase) ? "_" + name : name;
        }

        /// <summary>
        /// The game files (.sstate) already in a folder, by file name. None if the folder
        /// doesn't exist.
        /// </summary>
        public static List<string> GamesIn(string folder)
        {
            if (!Directory.Exists(folder))
            {
                return new List<string>();
            }

            return Directory.GetFiles(folder)
                .Where(file => Global.ServerStateExtension.Equals(Path.GetExtension(file), StringComparison.OrdinalIgnoreCase))
                .Select(Path.GetFileName)
                .ToList();
        }
    }
}
