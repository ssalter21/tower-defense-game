using System.IO;
using NUnit.Framework;
using UnityEngine;
using View;

namespace Tests.EditMode
{
    public sealed class LaunchSettingsTests
    {
        private string _folder;

        [SetUp]
        public void MakeAFolder()
        {
            _folder = Path.Combine(Application.temporaryCachePath, nameof(LaunchSettingsTests));

            if (Directory.Exists(_folder))
            {
                Directory.Delete(_folder, recursive: true);
            }

            Directory.CreateDirectory(_folder);
        }

        [Test]
        public void EachInstallWithNoNameFilesUnderItsOwnLastingNameAndANamedPlayerUnderTheLobbySpelling()
        {
            string one = Path.Combine(_folder, "one.txt");
            string other = Path.Combine(_folder, "other.txt");

            string first = LaunchSettings.Load(one).FilingName;

            Assert.That(first, Does.StartWith(LaunchSettings.InstallStem));
            Assert.That(LaunchSettings.Load(one).FilingName, Is.EqualTo(first), "Read back from the file, not made again.");
            Assert.That(LaunchSettings.Load(other).FilingName, Is.Not.EqualTo(first));

            LaunchSettings named = LaunchSettings.Load(one);
            named.PlayerName = "Sam O'Neil: \\com1?";

            Assert.That(named.FilingName, Is.EqualTo("sam-o-neil-com1"));
            Assert.That(PuzzleShelf.PlayerOf(named), Is.EqualTo("sam-o-neil-com1"));
        }

        [Test]
        public void TheSettingsArgumentNamesTheFileAndItsAbsenceFallsBackToTheDataFolder()
        {
            string named = Path.Combine(_folder, "second.txt");

            Assert.That(
                LaunchSettings.PathFrom(new[] { "game.exe", "-settings", named }, "fallback"),
                Is.EqualTo(Path.GetFullPath(named)));
            Assert.That(
                LaunchSettings.PathFrom(new[] { "game.exe" }, _folder),
                Is.EqualTo(Path.Combine(_folder, LaunchSettings.FileName)));
            Assert.That(
                LaunchSettings.PathFrom(new[] { "game.exe", "-settings" }, _folder),
                Is.EqualTo(Path.Combine(_folder, LaunchSettings.FileName)));
        }

        [Test]
        public void WhatIsSavedIsReadBackAndALineThisBuildDoesNotKnowIsKept()
        {
            string path = Path.Combine(_folder, LaunchSettings.FileName);
            File.WriteAllText(path, "# mine\nname Old\nfolder\nmaster-volume 7\n");

            LaunchSettings settings = LaunchSettings.Load(path);
            settings.PlayerName = "Sam";
            settings.LobbyFolder = _folder;
            settings.Players = 6;

            Assert.That(settings.Save(), Is.True);

            LaunchSettings again = LaunchSettings.Load(path);

            Assert.That(again.PlayerName, Is.EqualTo("Sam"));
            Assert.That(again.LobbyFolderAsWritten, Is.EqualTo(_folder));
            Assert.That(again.Players, Is.EqualTo(6));
            Assert.That(File.ReadAllText(path), Does.Contain("master-volume 7").And.Contain("# mine"));
        }

        [Test]
        public void ANameIsRefusedInPlainWordsAndTheLobbyWaitsForANameAndAFolderThatExists()
        {
            var settings = new LaunchSettings();

            Assert.That(settings.LobbyProblem, Is.EqualTo(LaunchSettings.NoName));
            Assert.That(settings.Seat(), Is.Null);

            settings.PlayerName = "!!!";

            Assert.That(settings.NameProblem, Is.EqualTo(LaunchSettings.NameWithoutLetters));

            settings.PlayerName = "Sam Salter";

            Assert.That(settings.NameProblem, Is.Null);
            Assert.That(settings.NameReading, Is.EqualTo(LaunchSettings.FiledAs + "sam-salter."));
            Assert.That(settings.LobbyProblem, Is.EqualTo(LaunchSettings.NoFolder));

            settings.LobbyFolder = Path.Combine(_folder, "not-there");

            Assert.That(settings.LobbyProblem, Is.EqualTo(LaunchSettings.FolderMissing));

            settings.LobbyFolder = _folder;

            Assert.That(settings.LobbyProblem, Is.Null);
            Assert.That(settings.Seat().Folder, Is.EqualTo(_folder));
        }

        [Test]
        public void TheLobbySizeIsKeptBetweenTwoAndEight()
        {
            var settings = new LaunchSettings();

            Assert.That(settings.Players, Is.EqualTo(LaunchSettings.FewestPlayers));

            settings.Players = 40;

            Assert.That(settings.Players, Is.EqualTo(LaunchSettings.MostPlayers));

            settings.Players = 0;

            Assert.That(settings.Players, Is.EqualTo(LaunchSettings.FewestPlayers));
        }

        [Test]
        public void AFileThatIsNotThereIsAnEmptySettingsAndSavingWithNoFileDoesNothing()
        {
            LaunchSettings missing = LaunchSettings.Load(Path.Combine(_folder, "absent.txt"));

            Assert.That(missing.PlayerName, Is.Empty);
            Assert.That(new LaunchSettings().Save(), Is.True);
        }
    }
}
