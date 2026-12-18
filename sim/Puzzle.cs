using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace Sim
{
    public enum PuzzleKind
    {
        Hold = 0,
        Break = 1,
    }

    public sealed class PuzzleContent
    {
        private const string StampLabel = "puzzle-content/1";

        private PuzzleContent(UnitTypeTable types, UpgradeLadder ladder, Ruleset rules, TerrainRules terrain)
        {
            Types = types;
            Ladder = ladder;
            Rules = rules;
            Terrain = terrain;
            Costs = CostTable.From(rules, types);
        }

        public UnitTypeTable Types { get; }

        public UpgradeLadder Ladder { get; }

        public Ruleset Rules { get; }

        public TerrainRules Terrain { get; }

        public CostTable Costs { get; }

        public static PuzzleContent Of(UnitTypeTable types, UpgradeLadder ladder, Ruleset rules, TerrainRules terrain) =>
            new PuzzleContent(
                types ?? throw new ArgumentNullException(nameof(types)),
                ladder ?? throw new ArgumentNullException(nameof(ladder)),
                rules ?? throw new ArgumentNullException(nameof(rules)),
                terrain ?? throw new ArgumentNullException(nameof(terrain)));

        public static PuzzleContent FromTexts(
            string unitsText,
            string upgradesText,
            string modifiersText,
            string ordersText,
            string rulesText,
            string terrainText)
        {
            UnitTypeTable roster = UnitTypeTable.Parse(unitsText);
            UpgradeLadder ladder = UpgradeLadder.Parse(upgradesText, roster);
            UnitTypeTable types = roster
                .WithLadder(ladder)
                .WithModifiers(ModifierTable.Parse(modifiersText))
                .WithOrders(OrderTable.Parse(ordersText));

            return Of(types, ladder, Ruleset.Parse(rulesText), TerrainRules.Parse(terrainText));
        }

        public HexMap MapFor(ulong seed) => MapGenerator.ForRun(Terrain, Rules, seed);

        public ulong StampUnder(HexMap map) =>
            Hash64.Start(StampLabel)
                .Add(unchecked((long)Types.ContentHash.Value))
                .Add(unchecked((long)Rules.ContentHash.Value))
                .Add(unchecked((long)Ladder.ContentHash.Value))
                .Add(unchecked((long)map.MapHash.Value))
                .Value;
    }

    public sealed class Puzzle
    {
        public const string FileExtension = ".txt";

        public const string SolutionExtension = ".par.txt";

        public const int Layout = 1;

        public const int SetupWave = 1;

        private const string LayoutWord = "layout";

        private const string PuzzleWord = "puzzle";

        private const string MapWord = "map";

        private const string PurseWord = "purse";

        private const string CapstonesWord = "capstones";

        private const string ParWord = "par";

        private const string BronzeWord = "bronze";

        private const string ContentWord = "content";

        private const string SendsWord = "sends";

        private const string IdentityLabel = "puzzle/1";

        private const int MostGold = 1000000;

        private const int MostCapstones = 9;

        private static readonly string[] KindWords = { "hold", "break" };

        private static readonly string[] HeaderWords =
            { LayoutWord, PuzzleWord, MapWord, PurseWord, CapstonesWord, ParWord, BronzeWord, ContentWord, SendsWord, CommandScript.PickWord };

        private readonly int[] _picks;

        private readonly int[] _sends;

        private Puzzle(
            int id,
            string label,
            PuzzleKind kind,
            ulong seed,
            int purse,
            int capstones,
            int[] picks,
            int[] sends,
            int par,
            int bronze,
            ulong stamp,
            RecordCommand setup)
        {
            Id = id;
            Label = label;
            Kind = kind;
            Seed = seed;
            Purse = purse;
            Capstones = capstones;
            _picks = picks;
            _sends = sends;
            Par = par;
            Bronze = bronze;
            Stamp = stamp;
            Setup = setup;
        }

        public int Id { get; }

        public string Label { get; }

        public PuzzleKind Kind { get; }

        public ulong Seed { get; }

        public int Purse { get; }

        public int Capstones { get; }

        public IReadOnlyList<int> Picks => _picks;

        public IReadOnlyList<int> Sends => _sends;

        public int Par { get; }

        public int Bronze { get; }

        public ulong Stamp { get; }

        public RecordCommand Setup { get; }

        public ulong Identity
        {
            get
            {
                byte[] bytes = Encoding.UTF8.GetBytes(ToText());

                return Hash64.Start(IdentityLabel).Add(bytes, 0, bytes.Length).Value;
            }
        }

        public bool LowerIsBetter => Kind == PuzzleKind.Hold;

        public static string FileNameOf(int id) => id.ToString("00", CultureInfo.InvariantCulture) + FileExtension;

        public static string SolutionFileNameOf(int id) =>
            id.ToString("00", CultureInfo.InvariantCulture) + SolutionExtension;

        public static string KindWord(PuzzleKind kind) => KindWords[(int)kind];

        public static Puzzle Of(
            int id,
            string label,
            PuzzleKind kind,
            ulong seed,
            int purse,
            int capstones,
            IReadOnlyList<int> picks,
            IReadOnlyList<int> sends,
            int par,
            int bronze,
            ulong stamp,
            BuildPhase setup)
        {
            if (setup is null)
            {
                throw new ArgumentNullException(nameof(setup));
            }

            if (picks is null)
            {
                throw new ArgumentNullException(nameof(picks));
            }

            Puzzle made = new Puzzle(
                id,
                label,
                kind,
                seed,
                purse,
                capstones,
                ModifierTable.Ascending(picks),
                ModifierTable.Ascending(sends ?? throw new ArgumentNullException(nameof(sends))),
                par,
                bronze,
                stamp,
                RecordCommand.Of(SetupWave, setup));

            return Parse("puzzle " + id.ToString(CultureInfo.InvariantCulture), made.ToText());
        }

        public Puzzle WithScores(int par, int bronze) =>
            Of(Id, Label, Kind, Seed, Purse, Capstones, _picks, _sends, par, bronze, Stamp, Setup.ToPhase());

        public static Puzzle Parse(string text) => Parse("puzzle", text);

        public static Puzzle Parse(string source, string text)
        {
            if (source is null)
            {
                throw new ArgumentNullException(nameof(source));
            }

            if (text is null)
            {
                throw new ArgumentNullException(nameof(text));
            }

            string[] lines = DataText.SplitLines(text);
            var setup = new StringBuilder();
            int? layout = null;
            int? id = null;
            string label = string.Empty;
            PuzzleKind kind = PuzzleKind.Hold;
            ulong? seed = null;
            int? purse = null;
            int? capstones = null;
            int? par = null;
            int? bronze = null;
            ulong? stamp = null;
            var picks = new List<int>();
            int[]? sends = null;

            foreach (DataText.Row row in DataText.Rows(source, text))
            {
                string[] fields = row.Fields;
                int line = row.Line;

                if (!IsHeader(row.Keyword))
                {
                    continue;
                }

                lines[line - 1] = string.Empty;

                switch (row.Keyword)
                {
                    case LayoutWord:
                        DataText.RequireFieldCount(source, line, LayoutWord, 2, fields);
                        layout = Once(source, line, LayoutWord, layout, DataText.IntegerInRange(source, line, "the layout", fields[1], Layout, Layout));
                        break;

                    case PuzzleWord:
                        DataText.RequireFieldCount(source, line, PuzzleWord, 4, fields);
                        id = Once(source, line, PuzzleWord, id, DataText.IntegerInRange(source, line, "the puzzle id", fields[1], 1, 99));
                        label = DataText.Label(source, line, "the puzzle's label", fields[2]);
                        kind = (PuzzleKind)DataText.Keyword(source, line, "the puzzle's kind", fields[3], KindWords);
                        break;

                    case MapWord:
                        DataText.RequireFieldCount(source, line, MapWord, 2, fields);
                        seed = Once(source, line, MapWord, seed, SeedOf(source, line, fields[1]));
                        break;

                    case PurseWord:
                        DataText.RequireFieldCount(source, line, PurseWord, 2, fields);
                        purse = Once(source, line, PurseWord, purse, DataText.IntegerInRange(source, line, "the purse", fields[1], 1, MostGold));
                        break;

                    case CapstonesWord:
                        DataText.RequireFieldCount(source, line, CapstonesWord, 2, fields);
                        capstones = Once(source, line, CapstonesWord, capstones, DataText.IntegerInRange(source, line, "the capstone tokens", fields[1], 0, MostCapstones));
                        break;

                    case ParWord:
                        DataText.RequireFieldCount(source, line, ParWord, 2, fields);
                        par = Once(source, line, ParWord, par, DataText.IntegerInRange(source, line, "par", fields[1], -MostGold, MostGold));
                        break;

                    case BronzeWord:
                        DataText.RequireFieldCount(source, line, BronzeWord, 2, fields);
                        bronze = Once(source, line, BronzeWord, bronze, DataText.IntegerInRange(source, line, "the bronze line", fields[1], -MostGold, MostGold));
                        break;

                    case ContentWord:
                        DataText.RequireFieldCount(source, line, ContentWord, 2, fields);
                        stamp = Once(source, line, ContentWord, stamp, DataText.Hex64(source, line, "the content stamp", fields[1]));
                        break;

                    case SendsWord:
                        if (sends is not null || fields.Length < 2)
                        {
                            throw new ContentException(source, line, "is a 'sends' row that is a second one or names no creep. A break puzzle says once which creeps its player may send.");
                        }

                        var listed = new List<int>();

                        for (int index = 1; index < fields.Length; index++)
                        {
                            int creep = DataText.IntegerInRange(source, line, "the creep id", fields[index], 1, 65535);

                            if (listed.Contains(creep))
                            {
                                throw new ContentException(source, line, "names creep " + fields[index] + " twice.");
                            }

                            listed.Add(creep);
                        }

                        sends = ModifierTable.Ascending(listed);
                        break;

                    default:
                        DataText.RequireFieldCount(source, line, CommandScript.PickWord, 2, fields);
                        int pick = DataText.IntegerInRange(source, line, "the modifier id", fields[1], 1, 65535);

                        if (picks.Contains(pick))
                        {
                            throw new ContentException(source, line, "picks modifier " + fields[1] + " twice. A modifier is held once.");
                        }

                        picks.Add(pick);
                        break;
                }
            }

            Require(source, layout, LayoutWord);
            Require(source, id, PuzzleWord);
            Require(source, seed, MapWord);
            Require(source, purse, PurseWord);
            Require(source, capstones, CapstonesWord);
            Require(source, par, ParWord);
            Require(source, bronze, BronzeWord);
            Require(source, stamp, ContentWord);

            IReadOnlyList<RecordCommand> commands = CommandScript.Parse(source, string.Join("\n", lines));

            if (commands.Count != 1 || commands[0].Wave != SetupWave)
            {
                throw new ContentException(
                    source,
                    0,
                    "sets up "
                    + commands.Count.ToString(CultureInfo.InvariantCulture)
                    + " build phases. A puzzle is one round, so its setup is one build row of wave 1 and the rows under it.");
            }

            RecordCommand command = commands[0];

            RequireSetupFits(source, kind, command);

            if (kind == PuzzleKind.Hold && sends is not null)
            {
                throw new ContentException(source, 0, "is a hold puzzle with a 'sends' row. What a hold puzzle sends is its setup's wave.");
            }
            RequireScoresOrdered(source, kind, par!.Value, bronze!.Value);

            return new Puzzle(
                id!.Value,
                label,
                kind,
                seed!.Value,
                purse!.Value,
                capstones!.Value,
                ModifierTable.Ascending(picks),
                sends ?? new int[0],
                par.Value,
                bronze.Value,
                stamp!.Value,
                command);
        }

        public string ToText()
        {
            var text = new StringBuilder();

            text.Append("layout     ").Append(Number(Layout)).Append('\n');
            text.Append("puzzle     ").Append(Number(Id)).Append(' ').Append(Label).Append(' ').Append(KindWord(Kind)).Append('\n');
            text.Append("map        ").Append(Seed.ToString(CultureInfo.InvariantCulture)).Append('\n');
            text.Append("purse      ").Append(Number(Purse)).Append('\n');
            text.Append("capstones  ").Append(Number(Capstones)).Append('\n');
            text.Append("par        ").Append(Number(Par)).Append('\n');
            text.Append("bronze     ").Append(Number(Bronze)).Append('\n');
            text.Append("content    ").Append(Stamp.ToString("X16", CultureInfo.InvariantCulture)).Append('\n');

            if (_sends.Length > 0)
            {
                text.Append("sends     ");

                for (int index = 0; index < _sends.Length; index++)
                {
                    text.Append(' ').Append(Number(_sends[index]));
                }

                text.Append('\n');
            }

            for (int index = 0; index < _picks.Length; index++)
            {
                text.Append("pick       ").Append(Number(_picks[index])).Append('\n');
            }

            text.Append(PlayedScript.Of(new[] { Setup.ToPhase() }));

            return text.ToString();
        }

        public PuzzleRound Open(PuzzleContent content)
        {
            if (content is null)
            {
                throw new ArgumentNullException(nameof(content));
            }

            HexMap map = content.MapFor(Seed);
            ulong stamp = content.StampUnder(map);

            if (stamp != Stamp)
            {
                throw new PuzzleContentMovedException(this, stamp);
            }

            return new PuzzleRound(this, content, map);
        }

        internal PuzzleRound OpenOn(PuzzleContent content, HexMap map) => new PuzzleRound(this, content, map);

        public PuzzleStanding StandingOf(int score)
        {
            if (LowerIsBetter)
            {
                return score < Par ? PuzzleStanding.BeyondPar
                    : score == Par ? PuzzleStanding.Par
                    : score <= Bronze ? PuzzleStanding.Bronze
                    : PuzzleStanding.Solved;
            }

            return score > Par ? PuzzleStanding.BeyondPar
                : score == Par ? PuzzleStanding.Par
                : score >= Bronze ? PuzzleStanding.Bronze
                : PuzzleStanding.Solved;
        }

        public bool Beats(int score, int other) => LowerIsBetter ? score < other : score > other;

        public override string ToString() =>
            "puzzle " + Number(Id) + " " + Label + " (" + KindWord(Kind) + ", par " + Number(Par) + ")";

        private static bool IsHeader(string keyword)
        {
            for (int index = 0; index < HeaderWords.Length; index++)
            {
                if (string.Equals(keyword, HeaderWords[index], StringComparison.Ordinal))
                {
                    return true;
                }
            }

            return false;
        }

        private static void RequireSetupFits(string source, PuzzleKind kind, RecordCommand setup)
        {
            if (setup.Picks.Count > 0)
            {
                throw new ContentException(source, 0, "picks a modifier in its setup. A puzzle's picks in force are 'pick' rows of its own.");
            }

            bool sends = false;

            for (int index = 0; index < setup.Slots.Count; index++)
            {
                sends |= !setup.Slots[index].IsEmpty;
            }

            if (kind == PuzzleKind.Hold)
            {
                if (!sends)
                {
                    throw new ContentException(source, 0, "is a hold puzzle that sends nothing. The setup's build row is the wave the player has to hold.");
                }

                if (setup.Orders.Count > 0)
                {
                    throw new ContentException(source, 0, "is a hold puzzle whose setup gives orders. The orders of a hold puzzle are the player's to give.");
                }

                return;
            }

            if (sends)
            {
                throw new ContentException(source, 0, "is a break puzzle whose setup sends a wave. The wave of a break puzzle is the player's to compose.");
            }

            if (setup.Actions.Count == 0)
            {
                throw new ContentException(source, 0, "is a break puzzle with no defense. The setup's actions build the defense the player has to break.");
            }
        }

        private static void RequireScoresOrdered(string source, PuzzleKind kind, int par, int bronze)
        {
            bool ordered = kind == PuzzleKind.Hold ? bronze >= par : bronze <= par;

            if (!ordered)
            {
                throw new ContentException(
                    source,
                    0,
                    "has par "
                    + Number(par)
                    + " and a bronze line of "
                    + Number(bronze)
                    + ". The bronze line is the looser of the two, so it is "
                    + (kind == PuzzleKind.Hold ? "at least par for a hold puzzle, where less gold is better." : "at most par for a break puzzle, where more leak cost is better."));
            }
        }

        private static ulong SeedOf(string source, int line, string field)
        {
            for (int index = 0; index < field.Length; index++)
            {
                if (field[index] < '0' || field[index] > '9')
                {
                    throw new ContentException(source, line, "the map seed is '" + field + "', which is not a whole number written in digits.");
                }
            }

            if (!ulong.TryParse(field, NumberStyles.None, CultureInfo.InvariantCulture, out ulong seed))
            {
                throw new ContentException(source, line, "the map seed is '" + field + "', which does not fit in 64 bits.");
            }

            return seed;
        }

        private static T Once<T>(string source, int line, string word, T? held, T value)
            where T : struct
        {
            if (held.HasValue)
            {
                throw new ContentException(source, line, "has a second '" + word + "' row. A puzzle says it once.");
            }

            return value;
        }

        private static void Require<T>(string source, T? value, string word)
            where T : struct
        {
            if (!value.HasValue)
            {
                throw new ContentException(source, 0, "has no '" + word + "' row, and a puzzle cannot be played without one.");
            }
        }

        private static string Number(int value) => value.ToString(CultureInfo.InvariantCulture);
    }

    public sealed class PuzzleContentMovedException : SimulationException
    {
        public PuzzleContentMovedException(Puzzle puzzle, ulong stamp)
            : base(
                (puzzle ?? throw new ArgumentNullException(nameof(puzzle))).ToString()
                + " was made under content stamped "
                + puzzle.Stamp.ToString("X16", CultureInfo.InvariantCulture)
                + ", and the content here is stamped "
                + stamp.ToString("X16", CultureInfo.InvariantCulture)
                + ". The units, the ladder, the ruleset or the generated map have moved under it, so its par and every "
                + "stored solution no longer say what they said. Make the puzzle again.")
        {
            Puzzle = puzzle;
            Found = stamp;
        }

        public Puzzle Puzzle { get; }

        public ulong Found { get; }
    }
}
