using System.Globalization;

namespace Sim.Tests;

/// <summary>
/// One golden record per historical format version, kept forever, and the
/// assertion that every one of them still reads.
/// </summary>
/// <remarks>
/// <para>
/// <b>These bundles cannot be produced again.</b> The writer emits the current
/// format version and only that, so the version-0 bundle in
/// <c>content/golden/</c> is the last version-0 bundle that will ever exist:
/// it came out of a real <c>record</c> run before the map handle was added, was
/// read back and replayed before it was written, and was then kept. Every
/// version after it arrives the same way -- recorded while it is current, and
/// kept once it is not.
/// </para>
/// <para>
/// <b>What they are evidence for is the branch, not the bytes.</b> The read
/// gate's negative suite proves a record at an unknown version is refused; that
/// is the gate. This is the other side: a record at a <i>known</i> version is
/// still read, by the branch that claims to know it, and produces what it
/// always produced. Delete a reader branch and the golden for that version goes
/// red naming the version -- which is the only way a branch nobody calls any
/// more can be noticed at all.
/// </para>
/// <para>
/// <b>Not every golden in that directory is a bundle, and the one that is not
/// is only read.</b> <c>content/golden/command-0.commands</c> is a command
/// stream, and the claim above -- evidence for a branch -- is the whole of what
/// it carries. Nothing below applies to it: it is not restaged, no table is
/// pinned beside it, and it is not held against the live
/// <c>content/run.commands</c>. Its own test says why.
/// </para>
/// <para>
/// <b>Each bundle is run against the table committed beside it, not against
/// <c>content/units.txt</c>.</b> See <see cref="RepoLayout.GoldenUnitsFile"/>
/// for what that buys.
/// </para>
/// <para>
/// <b>And it is restaged rather than replayed, which is what lets an
/// irreplaceable record survive a simulation version bump.</b> A bump retires
/// every record made under the previous value -- that is what it is for -- and
/// these are records nobody can make again, so replaying them would mean every
/// bump quietly took a version out of this pool and left its reader branch
/// unproven from then on. Nothing a golden claims is weakened by asking the
/// question this way: what these files are evidence for is a reader, and
/// restaging parses them exactly as replaying does before running the result to
/// a pinned outcome. What it sets aside -- "were these the same rules?" -- is a
/// question about a competitive record, it is set aside by name rather than by
/// a gate not running, and it is asserted below on the one bundle that can
/// always answer it.
/// </para>
/// <para>
/// <b>The bundle at replay format version 0 could not be replayed even at this
/// build's simulation version, and restaging is what keeps it running.</b> It
/// names no ruleset, and a replay refuses a record that does not say which
/// numbers its landings resolved through. That is the decision in
/// <c>docs/adr/0047-a-bundle-stamps-its-ruleset.md</c>, and this pool is where
/// it was already paid for: these files have been restaged since the day they
/// were kept, for the same reason.
/// </para>
/// <para>
/// The end-to-end half of this lives in <c>tools/run-headless-match.ps1
/// -Verify</c>, which restages every golden through the actual command line
/// against that golden's pinned table and compares what it printed against the
/// committed <c>.result</c> beside it. The gate runs both.
/// </para>
/// </remarks>
public class GoldenRecordTests
{
    /// <summary>
    /// Every format version of every kind, from zero up to the one the writer
    /// emits. These are the versions that must have reader branches, and the
    /// only place in the tests that spells out how the list is derived.
    /// </summary>
    public static TheoryData<RecordKind, int> EveryHistoricalVersion()
    {
        var data = new TheoryData<RecordKind, int>();

        foreach (RecordKind kind in new[]
        {
            RecordKind.Ghost, RecordKind.Wave, RecordKind.Replay, RecordKind.Command,
        })
        {
            for (int version = 0; version <= RecordFormat.CurrentVersionOf(kind); version++)
            {
                data.Add(kind, version);
            }
        }

        return data;
    }

    /// <summary>Every defense format version that has ever shipped.</summary>
    public static TheoryData<int> EveryDefenseVersion()
    {
        var data = new TheoryData<int>();

        for (int version = 0; version <= RecordFormat.GhostVersion; version++)
        {
            data.Add(version);
        }

        return data;
    }

    [Theory]
    [MemberData(nameof(EveryHistoricalVersion))]
    public void Every_version_up_to_the_current_one_has_a_reader_branch(RecordKind kind, int version)
    {
        // The version list and the branch list are two things, and this is what
        // holds them together. Deleting a branch -- either the row in IsKnown or
        // the case in the record's own switch -- fails here, and the message
        // names the version that lost it rather than saying a test broke.
        Assert.True(
            RecordFormat.IsKnown(kind, version),
            RecordFormat.NameOf(kind)
            + " format version "
            + version.ToString(CultureInfo.InvariantCulture)
            + " has no reader branch, and versions 0 to "
            + RecordFormat.CurrentVersionOf(kind).ToString(CultureInfo.InvariantCulture)
            + " all shipped. An older version reads fine forever through its own branch, so a missing "
            + "one is a branch that was skipped or deleted. Stored records at that version are now "
            + "unreadable by this build.");
    }

    [Theory]
    [MemberData(nameof(EveryDefenseVersion))]
    public void A_golden_bundle_is_committed_for_every_defense_format_version(int version)
    {
        string path = RepoLayout.GoldenBundleFile(version);

        Assert.True(
            File.Exists(path),
            "There is no golden bundle for defense format version "
            + version.ToString(CultureInfo.InvariantCulture)
            + " at "
            + path
            + ". One is committed per historical version, forever: the writer emits only the current "
            + "version, so an older bundle cannot be made again and a deleted one leaves that reader "
            + "branch with nothing testing it.");

        ReplayBundle bundle = ReplayBundle.FromBytes(File.ReadAllBytes(path));

        Assert.Equal(version, bundle.Ghost.Header.FormatVersion);
    }

    [Theory]
    [MemberData(nameof(EveryDefenseVersion))]
    public void The_table_a_golden_was_recorded_against_is_committed_beside_it(int version)
    {
        // OBSERVED, both assertions, on this build.
        //
        // The file: rename content/golden/defense-0.units and the version-0 row
        // goes red naming the path it looked for. Nothing else in this class
        // notices, which is why the existence of the copy is asserted here
        // rather than left to whatever happens to open it first.
        //
        // The hash: move grunt max hp from 200 to 201 in
        // content/golden/defense-0.units and the second assertion goes red,
        // 6546B150CB4FEC4A against the 39B848CEFDDCC9CF in the bundle's header.
        // That is the whole content of "the table it was recorded against": a
        // copy of some other table would sit here looking exactly as
        // convincing.
        string path = RepoLayout.GoldenUnitsFile(version);

        Assert.True(
            File.Exists(path),
            "The golden bundle for defense format version "
            + version.ToString(CultureInfo.InvariantCulture)
            + " has no unit table beside it at "
            + path
            + ". A bundle is replayed against the table it was recorded against, and a bundle "
            + "without one cannot be replayed at all -- nor re-recorded, because the writer emits "
            + "only the current version.");

        Assert.Equal(PinnedTypes(version).ContentHash, Golden(version).Header.ContentHash);
    }

    [Theory]
    [MemberData(nameof(EveryDefenseVersion))]
    public void The_golden_at_every_version_restages_to_the_committed_result(int version)
    {
        // Restaged, and the class remarks say why: these bundles cannot be made
        // again, so the operation that runs them has to be one that survives a
        // simulation version bump. The map handle is not a simulation input, so
        // a version-0 record whose handle was defaulted is still a record this
        // build can run.
        //
        // The oracle is the committed file rather than a second run made here:
        // a result the checker computes is a result that agrees with itself
        // whatever it does. The rolling hash it carries is a fold over the state
        // hash of every tick, so comparing that one number compares the whole
        // run -- what a per-tick walk buys over it is the tick number a
        // divergence started on, and content/golden-trace.txt is where that is
        // bought, for the live match it is the trace of.
        //
        // Both substrings are anchored at both ends, and that is not
        // fussiness: "1 of 40 leaked, tick 185" sits inside "11 of 40 leaked,
        // tick 1852", so a leak count or a tick that lost a digit would be found
        // in the committed line and pass.
        //
        // OBSERVED: doctor content/golden/defense-0.result. "12 of 40 leaked,
        // tick 1852" to "11 of 40 leaked, tick 1852" reddens the first Contains,
        // and "state CA3F66473C4B975D" to "state 0123456789ABCDEF" reddens the
        // second. Without watching those, a Contains against a file nobody
        // checks is a test that passes because the substring is short.
        MatchResult result = Golden(version)
            .RestageUnderCurrentRules(PinnedTypes(version), TheRuleset.Committed())
            .Match
            .Resolve();
        string committed = File.ReadAllText(RepoLayout.GoldenResultFile(version));

        Assert.Contains(
            "result     "
            + result.Leaked.ToString(CultureInfo.InvariantCulture)
            + " of "
            + result.Total.ToString(CultureInfo.InvariantCulture)
            + " leaked, tick "
            + result.FinalTick.ToString(CultureInfo.InvariantCulture)
            + " (",
            committed,
            StringComparison.Ordinal);

        Assert.Contains("state " + result.RollingStateHash.ToString(), committed, StringComparison.Ordinal);
    }

    [Theory]
    [MemberData(nameof(EveryDefenseVersion))]
    public void A_golden_whose_pinned_table_was_tampered_with_is_refused(int version)
    {
        // Pinning redirects a check; it softens none. A copy with a row taken
        // out of it is not the table the bundle was recorded against, and it is
        // refused by the same gate, by name. That the refusal also carries both
        // hashes is ReplayGateTests' claim rather than this one's.
        //
        // A row rather than a digit because the fold covers the row count and
        // every integer of every row, so dropping the last one moves the hash
        // whatever columns the table has.
        //
        // OBSERVED: drop the last comment line instead of the last unit row.
        // The hash is folded over the parsed integers, so it does not move, the
        // bundle replays, and Assert.Throws goes red having caught nothing at
        // all. That is what this assertion would look like if the pinned copy
        // were compared against nothing. Watched on the current version, which
        // is the row where the content hash is the gate that fires.
        string pinned = File.ReadAllText(RepoLayout.GoldenUnitsFile(version));
        UnitTypeTable tampered = UnitTypeTable.Parse("tampered pinned table", WithoutItsLastType(pinned));

        RetiredRecordException thrown =
            Assert.Throws<RetiredRecordException>(() => Golden(version).Replay(tampered, TheRuleset.Committed()));

        // WHICH gate depends on the version, and naming it rather than accepting
        // any refusal is the point. The four gates are ordered, so a record
        // made under retired rules is refused before its table is looked at all
        // -- a stronger refusal than the content hash, not a weaker one, and one
        // that would be indistinguishable from it if this only asserted that
        // something threw. The content hash is the gate for whichever version is
        // current, which is the row that can always be re-recorded and is
        // therefore where that claim belongs.
        Assert.Equal(
            Golden(version).Header.SimVersion == SimulationVersion.Current
                ? "content hash"
                : "simulation version",
            thrown.Gate);
    }

    [Fact]
    public void The_defaulted_map_handle_changes_nothing_about_the_match()
    {
        // The claim the whole choice of field rests on, stated as an assertion
        // rather than as a paragraph. Two bundles, two format versions, one of
        // them missing a field the other carries -- and the same result, tick
        // for tick, because nothing in the tick loop can see a map handle.
        //
        // A field the tick loop COULD see would fail this, and that is the test
        // for whether defaulting is legitimate: not "is the field small", not
        // "is a sensible value obvious", but "can a replay's result depend on
        // it". See RecordFormat.GhostVersion.
        //
        // The pair being compared is BUILT here rather than read from the two
        // goldens, and that is a correction rather than a convenience. The
        // goldens were used for this once, and it worked only for as long as
        // content/wave.txt had not moved since the version-0 record was made:
        // a bundle carries its own wave, so the moment that file is retuned the
        // two goldens stop being the same match and this assertion starts
        // reporting a wave change as a map handle that changed the match. The
        // clock dilation of 8 August 2026 moved exactly that file. Two bundles
        // recorded here from one live match, differing in the handle and in
        // nothing else, isolate the field for good.
        //
        // The goldens still carry the format claim -- that a version-0 record
        // has no handle and a current one does -- and that half stays below.
        UnitTypeTable types = PinnedTypes(RecordFormat.GhostVersion);

        ReplayBundle old = Golden(0);
        ReplayBundle current = Golden(RecordFormat.GhostVersion);

        Assert.Equal(GhostRecord.NoMapHandle, old.Ghost.MapHandle);
        Assert.Equal(TheMatch.MapHandle, current.Ghost.MapHandle);
        Assert.NotEqual(old.GhostId, current.GhostId);

        // OBSERVED: fold the map handle into Match's state hash -- add
        // ghost.MapHandle to the opening fold. The tick-for-tick assertion goes
        // red on tick zero, which is what a field the tick loop can see looks
        // like and is exactly the thing that would make defaulting it a lie.
        ReplayBundle handled = ReplayBundle.Of(
            TheMatch.Map(),
            TheMatch.Layout(types),
            TheMatch.Wave(types),
            types,
            TheRuleset.Committed(),
            TheMatch.Seed,
            TheMatch.MapHandle);

        ReplayBundle unhandled = ReplayBundle.Of(
            TheMatch.Map(),
            TheMatch.Layout(types),
            TheMatch.Wave(types),
            types,
            TheRuleset.Committed(),
            TheMatch.Seed,
            GhostRecord.NoMapHandle);

        Assert.NotEqual(handled.GhostId, unhandled.GhostId);

        Match one = unhandled.RestageUnderCurrentRules(types, TheRuleset.Committed()).Match;
        Match other = handled.RestageUnderCurrentRules(types, TheRuleset.Committed()).Match;

        while (!one.IsFinished || !other.IsFinished)
        {
            Assert.Equal(one.StateHash, other.StateHash);
            one.Advance(1);
            other.Advance(1);
        }

        Assert.Equal(one.Result().RollingStateHash, other.Result().RollingStateHash);
        Assert.Equal(one.Result().Leaked, other.Result().Leaked);
        Assert.Equal(one.Result().FinalTick, other.Result().FinalTick);
    }

    [Fact]
    public void The_writer_emits_the_current_version_and_no_other()
    {
        // History lives in the reader. A writer that could be asked for an older
        // format would double the pairs anybody has to reason about, and the
        // golden files above would stop being irreplaceable -- which is the
        // property that makes keeping them mean something.
        UnitTypeTable types = TheMatch.Types();

        Assert.Equal(RecordFormat.GhostVersion, TheMatch.Ghost(types).Header.FormatVersion);
        Assert.Equal(RecordFormat.WaveVersion, TheMatch.WaveOf(types).Header.FormatVersion);
        Assert.Equal(RecordFormat.ReplayVersion, TheMatch.Bundle().Header.FormatVersion);
        Assert.Equal(RecordFormat.CommandVersion, TheCommands.Stream().Header.FormatVersion);

        // And the golden for the current version is exactly those bytes, so a
        // format change that forgot to re-record it is caught here rather than
        // discovered years later when the branch it documents is needed.
        Assert.Equal(
            TheMatch.Bundle().ToBytes(),
            File.ReadAllBytes(RepoLayout.GoldenBundleFile(RecordFormat.GhostVersion)));
    }

    [Fact]
    public void The_current_versions_pinned_table_is_content_units_txt_byte_for_byte()
    {
        // tools/run-headless-match.ps1 -Regenerate pins the current version's
        // table by copying content/units.txt beside the bundle, so the two are
        // the same bytes or the pin is a copy of some earlier table. The hash
        // assertion above cannot see this: it folds the parsed integers, so
        // comment text is free to drift between the two forever.
        //
        // OBSERVED: add a comment line to content/golden/defense-1.units. This
        // goes red on the byte arrays while every other assertion in this class
        // stays green -- which is exactly the state the pin was found in.
        //
        // Only the current version. The older ones are copies of tables this
        // repository can no longer produce, and a retune is meant to leave them
        // where they are.
        Assert.Equal(
            File.ReadAllBytes(RepoLayout.UnitsFile),
            File.ReadAllBytes(RepoLayout.GoldenUnitsFile(RecordFormat.GhostVersion)));
    }

    [Fact]
    public void The_current_versions_pinned_ladder_is_content_upgrades_txt_byte_for_byte()
    {
        // The sibling of the assertion above, and it exists because that one was
        // once FOUND out of sync: a second pinned file is a second thing that can
        // drift, and the hash assertion cannot see it -- the fold covers the
        // parsed edges, so comment text is free to drift between the two forever.
        //
        // Only the current version. Older versions were recorded before this file
        // existed and have no ladder pinned beside them at all, which is what
        // keeps the hashes frozen in their headers standing.
        Assert.Equal(
            File.ReadAllBytes(RepoLayout.UpgradesFile),
            File.ReadAllBytes(RepoLayout.GoldenUpgradesFile(RecordFormat.GhostVersion)));
    }

    [Fact]
    public void The_oldest_golden_names_no_ruleset_and_the_current_one_names_the_committed_one()
    {
        // The two sides of the format bump, as bytes on disk rather than as a
        // paragraph. The version-0 file is the only evidence that branch will
        // ever have, and what it is evidence of is now two things: that the
        // bytes still parse, and that a record which named no ruleset still
        // reads back as one that names none.
        //
        // The current version's stamp is content/ruleset.txt's own hash, on the
        // same terms as its pinned unit table: -Regenerate re-records this
        // bundle against the live ruleset, so a retune that forgot to run it
        // goes red here rather than being found by a gate refusing the shipped
        // record months later.
        Assert.Equal(0, Golden(0).Header.FormatVersion);
        Assert.Null(Golden(0).RulesetHash);

        Assert.Equal(RecordFormat.ReplayVersion, Golden(RecordFormat.GhostVersion).Header.FormatVersion);
        Assert.Equal(
            TheRuleset.Committed().ContentHash,
            Golden(RecordFormat.GhostVersion).RulesetHash);
    }

    [Fact]
    public void The_oldest_golden_has_no_ladder_pinned_beside_it_and_never_will()
    {
        // Stated as an assertion rather than left to the absence of a file.
        // content/golden/defense-0.replay cannot be recorded again, and its header
        // carries the hash of a table with no ladder folded into it; a ladder
        // appearing beside it -- empty or not -- would fold something and retire
        // the only version-0 defense record that will ever exist.
        Assert.False(File.Exists(RepoLayout.GoldenUpgradesFile(0)));
    }

    [Fact]
    public void The_frozen_command_stream_at_version_0_still_reads_back_its_commands()
    {
        // THIS IS EVIDENCE ABOUT A READ BRANCH AND ABOUT NOTHING ELSE. Reading
        // and replaying are separate gates -- reading needs a known format
        // version and canonical bytes, replaying needs the simulation version
        // and all three content hashes to match the run in front of it -- and
        // these bytes are taken through the first and never the second. No claim
        // is made that they play. A version-0 stream stores no placements, so a
        // run of it stands the opening board it is handed, and once that board
        // is empty the run reaches different numbers than the one that recorded
        // these decisions. That is expected, and it is why nothing here holds
        // this file against an outcome.
        //
        // The file is a copy of content/run.commands, taken while 0 is the
        // version the writer emits. It is a copy and not a second source: the
        // live file is regenerated by tools/run-headless-match.ps1 -Regenerate
        // and this one is not, so the two are equal today and are not kept
        // equal. What survives that is the only claim above -- a stream at
        // version 0 that this build can still read -- and it survives the format
        // bump that will stop version 0 being producible at all.
        string path = RepoLayout.GoldenCommandFile(0);

        Assert.True(
            File.Exists(path),
            "There is no command stream frozen at format version 0 at "
            + path
            + ". It is committed forever: there is one writer and it emits the current version, so a "
            + "stream at an older one cannot be made again and a deleted one leaves that reader branch "
            + "with nothing exercising it.");

        CommandStream stream = CommandStream.FromBytes(Path.GetFileName(path), File.ReadAllBytes(path));

        Assert.Equal(0, stream.Header.FormatVersion);

        // And every build phase in it built nothing, which is what a stream
        // with no field for an action says rather than a value invented for it.
        // A run of these decisions therefore stands whatever board it is handed,
        // which is the other half of why nothing here holds this file against an
        // outcome.
        //
        // OBSERVED: have ReadVersion0 read an action run too -- pass
        // storesActions: true. The file is refused outright rather than read
        // with actions in it, because the two bytes a version-1 reader takes
        // for an action count are this record's slot count: "action 1 of build
        // phase 1 of 10 names type id 0". Every offset behind them has moved,
        // which is what a version branch reading another version's bytes is.
        Assert.All(stream.Commands, command => Assert.Empty(command.Actions));

        // The count and the last decision together, rather than the count alone.
        // That command sits at the far end of the byte run, so reading it back
        // whole -- its wave, its take, and five slots in the order they were
        // filled -- is what says the body decoded and not just the header.
        //
        // OBSERVED: doctor the last byte of content/golden/command-0.commands
        // from 0 to 2. It is the high half of the final slot's count, so the
        // slot reads back as 513 of type 13 rather than 1 and the comparison
        // goes red naming both decisions in full.
        Assert.Equal(10, stream.Count);

        Assert.Equal(
            RecordCommand.Of(
                10,
                WaveSlot.Of(1, 5),
                WaveSlot.Of(2, 9),
                WaveSlot.Of(7, 1),
                WaveSlot.Of(12, 1),
                WaveSlot.Of(13, 1)),
            stream.Commands[stream.Count - 1]);
    }

    [Fact]
    public void The_frozen_command_stream_at_version_1_still_reads_back_its_commands()
    {
        // The same claim one version up, and on the same terms: evidence about a
        // read branch and about nothing else. These bytes are taken through the
        // reading gate and never through the replaying one.
        //
        // The file is a copy of content/run.commands taken while 1 was the
        // version the writer emitted -- the last such stream, recorded by a real
        // run before #179 deleted the gates. Nothing can produce another.
        //
        // A version-1 stream carries a take off a menu that no longer exists,
        // and the third stamp in its header is an anchor schedule hash where a
        // reader now expects the ladder's. Neither stops it being read: the take
        // is consumed so the cursor stays aligned and dropped, and the stamp is
        // a replay-gate matter rather than a decoding one. That is precisely the
        // distinction this test exists to hold.
        string path = RepoLayout.GoldenCommandFile(1);

        Assert.True(
            File.Exists(path),
            "There is no command stream frozen at format version 1 at "
            + path
            + ". It is committed forever: there is one writer and it emits the current version, so a "
            + "stream at an older one cannot be made again and a deleted one leaves that reader branch "
            + "with nothing exercising it.");

        CommandStream stream = CommandStream.FromBytes(Path.GetFileName(path), File.ReadAllBytes(path));

        Assert.Equal(1, stream.Header.FormatVersion);
        Assert.Equal(10, stream.Count);

        // Unlike version 0, this format carries what a phase built -- which is
        // the whole of what version 1 was the bump for -- so the actions come
        // back rather than being absent.
        //
        // OBSERVED: pass storesActions: false where ReadVersion1 calls the
        // shared reader. Every action disappears, the slot counts read as the
        // action counts that preceded them, and the file is refused on a slot
        // naming type id 0 -- which is what a version branch reading another
        // version's bytes looks like.
        Assert.Contains(stream.Commands, command => command.Actions.Count > 0);

        // The take the bytes carry is read past rather than kept, so nothing
        // that comes back out of this stream mentions a menu.
        //
        // OBSERVED: drop the two take reads from the shared reader where
        // storesTake is true. Every offset behind them moves by three bytes and
        // the file is refused outright, which is the alignment this branch
        // exists to preserve.
        Assert.All(stream.Commands, command => Assert.True(command.Wave >= 1 && command.Wave <= 10));
    }

    [Fact]
    public void The_frozen_command_stream_at_version_2_reads_back_and_is_not_replayed()
    {
        // The third of these, and the one whose bytes are indistinguishable from
        // the current version's. A version-3 command has the same layout as a
        // version-2 command; what #191 changed is that a slot's position became
        // its release order, so these bytes describe a fight this build would
        // now resolve differently.
        //
        // THAT IS THE WHOLE REASON THE VERSION MOVED, and the whole reason this
        // file is frozen. A reader cannot tell a version-2 wave from a version-3
        // wave by looking; only the stamp in the header can. Reading it is safe
        // and replaying it is not, which is exactly the split between the two
        // gates -- and without a committed copy, the branch that draws the split
        // has nothing exercising it.
        //
        // The file is a copy of content/run.commands taken while 2 was the
        // version the writer emitted -- the last such stream, recorded by a real
        // run between #179 and #191. Nothing can produce another.
        string path = RepoLayout.GoldenCommandFile(2);

        Assert.True(
            File.Exists(path),
            "There is no command stream frozen at format version 2 at "
            + path
            + ". It is committed forever: there is one writer and it emits the current version, so a "
            + "stream at an older one cannot be made again and a deleted one leaves that reader branch "
            + "with nothing exercising it.");

        CommandStream stream = CommandStream.FromBytes(Path.GetFileName(path), File.ReadAllBytes(path));

        Assert.Equal(2, stream.Header.FormatVersion);
        Assert.Equal(10, stream.Count);

        // It carries no take -- version 2 is the bump that deleted it -- and it
        // does carry what each phase built, which is what tells this branch's
        // bytes from version 1's.
        Assert.Contains(stream.Commands, command => command.Actions.Count > 0);

        // And the reason it is only ever read here: the simulation version it
        // was recorded under is behind this build's, so the replay gate retires
        // it. A test that replayed it would be asserting an outcome this build
        // no longer produces.
        //
        // OBSERVED: leave SimulationVersion.Current at 2 while making the
        // format-3 change. This goes red -- the stamps are equal -- and the
        // stream replays through every gate into a different fight than the one
        // it recorded, which is the confidently-wrong-but-validating result the
        // whole record format exists to prevent.
        Assert.True(
            stream.Header.SimVersion < SimulationVersion.Current,
            "content/golden/command-2.commands is stamped with simulation version "
            + stream.Header.SimVersion.ToString(CultureInfo.InvariantCulture)
            + ", which this build still claims. #191 changed what a wave's slots resolve to, so a stream "
            + "recorded before it replays into a different fight -- and the simulation version is the "
            + "only gate that can say so.");
    }

    private static readonly Hash64 ContentBeforeTheFusions = Hash64.FromValue(0x451C670EB561FD43UL);

    private static readonly Hash64 LadderBeforeTheFusions = Hash64.FromValue(0xA52476D83A039248UL);

    [Fact]
    public void The_frozen_command_stream_at_version_3_reads_back_as_the_committed_run_without_a_sell()
    {
        string path = RepoLayout.GoldenCommandFile(3);

        Assert.True(
            File.Exists(path),
            "There is no command stream frozen at format version 3 at "
            + path
            + ". It is committed forever: there is one writer and it emits the current version, so a "
            + "stream at an older one cannot be made again and a deleted one leaves that reader branch "
            + "with nothing exercising it.");

        CommandStream stream = CommandStream.FromBytes(Path.GetFileName(path), File.ReadAllBytes(path));
        CommandStream committed = CommandStream.FromBytes(
            Path.GetFileName(RepoLayout.CommandFile), File.ReadAllBytes(RepoLayout.CommandFile));

        Assert.Equal(3, stream.Header.FormatVersion);
        Assert.Equal(RecordFormat.CommandVersion, committed.Header.FormatVersion);
        Assert.Contains(stream.Commands, command => command.Actions.Count > 0);
        Assert.DoesNotContain(
            stream.Commands,
            command => command.Actions.Any(action => action.Kind == ActionKind.Sell));

        Assert.Equal(15u, stream.Header.SimVersion);
        Assert.Equal(ContentBeforeTheFusions, stream.Header.ContentHash);
        Assert.NotEqual(committed.Header.ContentHash, stream.Header.ContentHash);
        Assert.Equal(committed.RulesetHash, stream.RulesetHash);
        Assert.Equal(LadderBeforeTheFusions, stream.LadderHash);
        Assert.Equal(committed.Seed, stream.Seed);
        Assert.Equal(committed.Commands, stream.Commands);

        Assert.True(
            stream.Header.SimVersion < SimulationVersion.Current,
            "content/golden/command-3.commands is stamped with simulation version "
            + stream.Header.SimVersion.ToString(CultureInfo.InvariantCulture)
            + ", which this build still claims. ADR-0080 charged a wounded leak only its remaining share "
            + "of its price, so a stream recorded before it replays into different health and income -- "
            + "and the simulation version is the only gate that can say so.");
    }

    [Fact]
    public void The_frozen_command_stream_at_version_4_reads_back_as_the_committed_run_under_the_current_simulation()
    {
        string path = RepoLayout.GoldenCommandFile(4);

        Assert.True(
            File.Exists(path),
            "There is no command stream frozen at format version 4 at "
            + path
            + ". It is committed forever: there is one writer and it emits the current version, so a "
            + "stream at an older one cannot be made again and a deleted one leaves that reader branch "
            + "with nothing exercising it.");

        CommandStream stream = CommandStream.FromBytes(Path.GetFileName(path), File.ReadAllBytes(path));
        CommandStream committed = CommandStream.FromBytes(
            Path.GetFileName(RepoLayout.CommandFile), File.ReadAllBytes(RepoLayout.CommandFile));

        Assert.Equal(4, stream.Header.FormatVersion);
        Assert.Equal(committed.Header.SimVersion, stream.Header.SimVersion);
        Assert.Equal(ContentBeforeTheFusions, stream.Header.ContentHash);
        Assert.NotEqual(committed.Header.ContentHash, stream.Header.ContentHash);
        Assert.Equal(committed.RulesetHash, stream.RulesetHash);
        Assert.Equal(LadderBeforeTheFusions, stream.LadderHash);
        Assert.Equal(committed.Seed, stream.Seed);
        Assert.Equal(committed.Commands, stream.Commands);
        Assert.Equal(File.ReadAllBytes(path), stream.ToBytes());
        Assert.All(stream.Commands, command => Assert.Empty(command.Picks));
        Assert.All(stream.Commands, command => Assert.Empty(command.Orders));
        Assert.True(stream.Header.SimVersion == SimulationVersion.Current);
    }

    [Theory]
    [MemberData(nameof(EveryDefenseVersion))]
    public void The_committed_result_says_which_branch_read_it(int version)
    {
        // The .result files are compared byte for byte by the runner, which
        // proves they are current. This proves they are about the right thing:
        // a result regenerated against the wrong bundle would still match a run
        // of that wrong bundle forever.
        string text = File.ReadAllText(RepoLayout.GoldenResultFile(version));

        Assert.Contains(
            "read at defense record format " + version.ToString(CultureInfo.InvariantCulture),
            text,
            StringComparison.Ordinal);
    }

    /// <summary>The committed bundle whose defense is at this format version.</summary>
    private static ReplayBundle Golden(int version) =>
        ReplayBundle.FromBytes(File.ReadAllBytes(RepoLayout.GoldenBundleFile(version)));

    /// <summary>
    /// The roster that bundle was recorded against, read from the copies
    /// committed beside it: the table, and the upgrade ladder folded into its
    /// content hash. Named after the files so that a row that will not parse says
    /// which of the pinned copies it was.
    /// </summary>
    /// <remarks>
    /// <b>The ladder is folded when the file is there and nothing is folded when
    /// it is not, and that second half is what keeps version 0 legal forever.</b>
    /// <c>content/golden/defense-0.replay</c> was recorded before
    /// <c>content/upgrades.txt</c> existed, so no ladder is pinned beside it, so
    /// the hash frozen in its header is the hash of the table alone -- and that
    /// bundle is the only evidence the version-0 reader branch will ever have.
    /// Folding an empty ladder here in place of folding none would be the same
    /// mistake as folding a live one.
    /// </remarks>
    private static UnitTypeTable PinnedTypes(int version)
    {
        string number = version.ToString(CultureInfo.InvariantCulture);

        UnitTypeTable types = UnitTypeTable.Parse(
            "golden/defense-" + number + ".units",
            File.ReadAllText(RepoLayout.GoldenUnitsFile(version)));

        string ladder = RepoLayout.GoldenUpgradesFile(version);

        if (!File.Exists(ladder))
        {
            return types;
        }

        return types.WithLadder(
            UpgradeLadder.Parse("golden/defense-" + number + ".upgrades", File.ReadAllText(ladder), types));
    }

    /// <summary>
    /// The same table with its last unit row removed, whatever columns the rows
    /// have and however they are spaced. Ids ascend down the file, so the row
    /// that goes is the highest id -- one the committed defense builds towers
    /// from. That is harmless, and it is worth knowing why: the replay gate
    /// compares hashes before a single type is looked up, so what refuses the
    /// record is the gate rather than the missing row behind it.
    /// </summary>
    private static string WithoutItsLastType(string text)
    {
        string[] lines = text.Split('\n');

        for (int index = lines.Length - 1; index >= 0; index--)
        {
            string line = lines[index].Trim();

            if (line.Length > 0 && !line.StartsWith('#'))
            {
                return string.Join("\n", lines.Where((_, at) => at != index));
            }
        }

        throw new Xunit.Sdk.XunitException("The pinned table has no unit rows in it at all.");
    }
}
