using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using NUnit.Framework;
using Sim;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UIElements;
using View;

namespace Tests.PlayMode
{
    public sealed class TowerReviewPlayTests : ViewTest
    {
        private const int ManyTowers = 24;

        [UnityTest]
        public IEnumerator TheScoreSheetListsEveryStandingTowerOnceStrongestFirst()
        {
            MatchRoot root = Playfield();
            (RunLoop loop, LobbySession other, Run theirs) = TwoSeats(root, "rows");

            PlayRound(root, loop, other, theirs);
            yield return null;

            Assert.That(loop.Mode, Is.EqualTo(RunMode.Scoring));

            TowerReviewSection towers = loop.Sheet.Towers;
            TowerLayout standing = loop.Run.Sent[loop.Run.Round - 1].Defense;

            Assert.That(standing.Count, Is.GreaterThan(0), "The bot built something, so there are rows to check.");
            Assert.That(towers.Root.panel, Is.Not.Null, "The section is on the sheet.");
            Assert.That(towers.Rows, Has.Count.EqualTo(standing.Count));
            Assert.That(towers.Review.Round, Is.EqualTo(loop.Run.Round - 1));

            IReadOnlyList<TowerTally> ranked = TowerReviewSection.Ranked(towers.Review);
            var names = new List<string>();

            for (int index = 0; index < ranked.Count; index++)
            {
                VisualElement row = towers.Rows[index];

                Assert.That(row.Q<Label>(TowerReviewSection.DamageName).text, Is.EqualTo(ScoreSheet.Value(ranked[index].Damage)));
                Assert.That(row.Q<Label>(TowerReviewSection.KillsName).text, Is.EqualTo(ScoreSheet.Value(ranked[index].Kills)));
                Assert.That(row.Q<Label>(TowerReviewSection.SpentName).text, Is.EqualTo(RosterNames.Gold(ranked[index].GoldSpent)));
                Assert.That(ranked[index].GoldSpent, Is.GreaterThan(0));

                if (index > 0)
                {
                    Assert.That(ranked[index].Damage, Is.LessThanOrEqualTo(ranked[index - 1].Damage), "Strongest first.");
                }

                names.Add(row.Q<Label>(TowerReviewSection.NameName).text);
            }

            Assert.That(
                names.OrderBy(name => name),
                Is.EqualTo(standing.Towers.Select(tower => RosterNames.Of(tower.Type)).OrderBy(name => name)),
                "Every standing tower has one row and no row is a tower that did not stand.");
            Assert.That(towers.Leaked.text, Is.EqualTo(ScoreSheet.Value(towers.Review.Leaked)));
            Assert.That(towers.Faced.text, Is.EqualTo(ScoreSheet.Value(1)));
        }

        [UnityTest]
        public IEnumerator LookingBackShowsAnEarlierWaveAndComingForwardReturns()
        {
            MatchRoot root = Playfield();
            (RunLoop loop, LobbySession other, Run theirs) = TwoSeats(root, "back");

            PlayRound(root, loop, other, theirs);
            loop.Press();
            PlayRound(root, loop, other, theirs);
            yield return null;

            Assert.That(loop.Mode, Is.EqualTo(RunMode.Scoring));

            TowerReviewSection towers = loop.Sheet.Towers;

            Assert.That(towers.Round, Is.EqualTo(1));
            Assert.That(towers.Shown.text, Is.EqualTo(TowerReviewSection.WaveShown(1, 1)));
            Assert.That(towers.Later.enabledSelf, Is.False);
            Assert.That(towers.Earlier.enabledSelf, Is.True);

            long later = towers.Review.Damage;

            towers.ShowEarlier();
            yield return null;

            Assert.That(towers.Round, Is.EqualTo(0));
            Assert.That(towers.Review.Round, Is.EqualTo(0));
            Assert.That(towers.Shown.text, Is.EqualTo(TowerReviewSection.WaveShown(0, 1)));
            Assert.That(towers.Rows, Has.Count.EqualTo(loop.Run.Sent[0].Defense.Count));
            Assert.That(towers.Earlier.enabledSelf, Is.False);
            Assert.That(towers.Later.enabledSelf, Is.True);
            Assert.That(towers.Review.Damage, Is.EqualTo(RoundReview.Of(loop.Run, 0).Damage));

            towers.ShowEarlier();

            Assert.That(towers.Round, Is.EqualTo(0), "There is nothing before the first wave.");

            towers.ShowLater();
            yield return null;

            Assert.That(towers.Round, Is.EqualTo(1));
            Assert.That(towers.Review.Damage, Is.EqualTo(later));
            Assert.That(towers.Rows, Has.Count.EqualTo(loop.Run.Sent[1].Defense.Count));
        }

        [UnityTest]
        public IEnumerator ALateGameListOfManyTowersScrollsInsideTheSheet()
        {
            MatchRoot root = Playfield();
            (RunLoop loop, LobbySession other, Run theirs) = TwoSeats(root, "many");

            PlayRound(root, loop, other, theirs);
            yield return null;

            Run wealthy = Wealthy(root);

            loop.Sheet.Reviewing = wealthy;
            loop.Sheet.Redraw();
            yield return null;
            yield return null;

            TowerReviewSection towers = loop.Sheet.Towers;

            Assert.That(towers.Rows, Has.Count.GreaterThanOrEqualTo(ManyTowers));

            Rect sheet = loop.Sheet.Sheet.worldBound;
            Rect panel = loop.Sheet.Document.rootVisualElement.worldBound;
            ScrollView sections = loop.Sheet.Sections;

            Assert.That(sheet.yMax, Is.LessThanOrEqualTo(panel.yMax + 1f), "The sheet stops at the panel.");
            Assert.That(sheet.xMax, Is.LessThanOrEqualTo(panel.xMax + 1f));
            Assert.That(
                sections.contentContainer.layout.height,
                Is.GreaterThan(sections.contentViewport.layout.height),
                "The list is taller than the sheet, so it scrolls rather than running off.");

            VisualElement last = towers.Rows[towers.Rows.Count - 1];

            Assert.That(last.worldBound.xMax, Is.LessThanOrEqualTo(sheet.xMax + 1f));
            Assert.That(last.Q<Label>(TowerReviewSection.PerGoldName).worldBound.xMax, Is.LessThanOrEqualTo(last.worldBound.xMax + 1f));

            sections.ScrollTo(last);
            yield return null;
            yield return null;

            Rect viewport = sections.contentViewport.worldBound;

            Assert.That(last.worldBound.yMax, Is.LessThanOrEqualTo(viewport.yMax + 1f), "The last row can be scrolled to.");
            Assert.That(last.worldBound.yMin, Is.GreaterThanOrEqualTo(viewport.yMin - 1f));
        }

        private (RunLoop Loop, LobbySession Other, Run Theirs) TwoSeats(MatchRoot root, string name)
        {
            string folder = FreshFolder(name);
            RunLoop loop = root.BeginLobbyRun(TheMatchOnScreen.Seed, new LobbySeat("Ana", folder, 2), TheMatchOnScreen.Art());
            Run theirs = root.RunOn(TheMatchOnScreen.Seed);
            var other = new LobbySession(new Lobby(theirs, "Bo", 2), new LobbyDirectory(folder));

            return (loop, other, theirs);
        }

        private static void PlayRound(MatchRoot root, RunLoop loop, LobbySession other, Run theirs)
        {
            other.Commit(Composed(theirs));
            Build(root.Composing, loop.Run);
            loop.Press();
            loop.PollNow();
            loop.Press();

            other.Take(other.Folder.Read(other.Stage));

            while (!other.Settle(int.MaxValue))
            {
                Assert.That(other.Step, Is.EqualTo(LobbyStep.Settling), other.Problem);
            }

            other.Advance();
        }

        private static Run Wealthy(MatchRoot root)
        {
            UnitTypeTable types = StreamingContent.ReadUnitTypes();
            UpgradeLadder ladder = StreamingContent.ReadUpgrades(types);
            string text = Encoding.UTF8.GetString(StreamingContent.Read(StreamingContent.RulesetFileName));
            Ruleset rules = Ruleset.Parse(Regex.Replace(text, @"^purse(\s+)\d+", "purse${1}1000000", RegexOptions.Multiline));
            FieldPool pool = FieldPool.Canned(
                root.Map, rules, types, ladder, StreamingContent.ReadDefense(types), StreamingContent.ReadField(types));
            var run = new Run(root.Map, rules, types, ladder, pool, TheMatchOnScreen.Seed, fieldSize: 1, deathEndsTheRun: false);

            List<UnitType> roots = StreamingContent.ReadDefense(types).Towers
                .Select(tower => tower.Type)
                .Where(type => !ladder.IsTargetOfAnEdge(type.Id))
                .GroupBy(type => type.Id)
                .Select(group => group.First())
                .ToList();
            BuildPhase phase = BuildPhase.Of();
            int placed = 0;

            for (int row = 0; row < root.Map.Height && placed < ManyTowers + 2; row++)
            {
                for (int column = 0; column < root.Map.Width && placed < ManyTowers + 2; column++)
                {
                    UnitType type = roots[placed % roots.Count];

                    if (!Footing.Of(root.Map, StreamingContent.ReadRuleset(), type, column, row).Possible)
                    {
                        continue;
                    }

                    phase = phase.With(BuildAction.Of(ActionKind.Place, type.Id, column, row));
                    placed++;
                }
            }

            run.Advance(phase);

            return run;
        }

        private string FreshFolder(string name)
        {
            string folder = Path.Combine(Scratch(), name);

            if (Directory.Exists(folder))
            {
                Directory.Delete(folder, recursive: true);
            }

            Directory.CreateDirectory(folder);

            return folder;
        }

        private static BuildPhase Composed(Run run)
        {
            ComposedRound round = ComposedRound.For(run);
            Build(round, run);

            return round.Phase;
        }

        private static void Build(ComposedRound round, Run run)
        {
            foreach (BuildAction action in CoverThenUpgradeBot.Decide(run))
            {
                round.Do(action);
            }

            IReadOnlyList<UnitType> sendable = round.Sendable(round.Slots.Count);

            if (sendable.Count > 0 && round.CanAfford(sendable[0]))
            {
                round.Send(round.Slots.Count, sendable[0]);
            }
        }
    }
}
