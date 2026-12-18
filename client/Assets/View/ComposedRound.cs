using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Sim;

namespace View
{
    /// <summary>
    /// The round the player is composing: a <see cref="BuildPhase"/> in a local,
    /// and the pure calls that say what may be added to it.
    /// </summary>
    /// <remarks>
    /// <para>
    /// <b>This is ADR-0051's shape, and it is the whole of the client's side of
    /// the rules.</b> The client holds a <see cref="Run"/>, composes a phase as
    /// the player clicks, prices every change by calling
    /// <see cref="BuildPhase.Resolve"/> and throwing the <see cref="Build"/>
    /// away, and hands the run nothing until the player says they are done.
    /// Committing is <see cref="Run.Advance"/> and belongs to the run loop
    /// (#198); nothing in here moves a run.
    /// </para>
    /// <para>
    /// <b>Legality is asked, never restated.</b> Every question this class
    /// answers — may this tower stand here, may this one be upgraded into that
    /// one, what is left in the purse — is answered by resolving a candidate
    /// phase and reading or discarding what comes back. There is no copy of the
    /// placement rules over here to disagree with <c>sim</c>: a refusal is a
    /// <see cref="SimulationException"/> from the same call that would refuse a
    /// stored command stream. That is what makes prevention safe to rely on —
    /// see <see cref="Allows"/>.
    /// </para>
    /// <para>
    /// <b>Nothing is cached that could go stale.</b> The class holds the phase
    /// and the opening state of the round, and re-resolves whenever the phase
    /// changes; the board and the gold it reports are read off that resolution
    /// rather than kept alongside it. ADR-0051 rejected a client-side purse and
    /// board synchronised with the run for exactly the reason a second copy is
    /// always rejected here.
    /// </para>
    /// <para>
    /// <b>Prevention covers legality and stops there.</b> A placement that is
    /// legal and unwise is offered. Nothing in this class computes an outcome,
    /// in any mode.
    /// </para>
    /// </remarks>
    public sealed class ComposedRound
    {
        /// <summary>
        /// One of something: what an action buys, and what a box is filled
        /// with. An action names one cell, and a box that is handed a creep
        /// starts at one of it.
        /// </summary>
        private const int One = 1;

        private readonly UpgradeLadder _ladder;

        private readonly Purse _opening;

        private readonly int _capstoneTokens;

        private readonly CostTable _costs;

        private readonly UnitTypeTable _types;

        private readonly HexMap _map;

        private readonly Board _standing;

        private readonly Ruleset _rules;

        private readonly WaveScript _carried;

        private readonly UnitType[] _basePalette;

        private readonly UnitType[] _baseRoster;

        private UnitType[] _palette;

        private UnitType[] _roster;

        private IReadOnlyList<int> _held = Array.Empty<int>();

        private IReadOnlyList<Modifier> _offer = Array.Empty<Modifier>();

        private UnitTypeTable _inForce;

        private BuildPhase _phase;

        private Build _resolved;

        private Run _played;

        private RoundReview _lastRound;

        /// <summary>
        /// A round composed against everything a <see cref="BuildPhase"/> is
        /// resolved against.
        /// </summary>
        /// <param name="wave">Which round this is, as <see cref="Run.Advance"/> counts them.</param>
        /// <param name="carried">What the round already fields and cannot give up.</param>
        /// <param name="ladder">The upgrade edges. What may be placed and what may be climbed into.</param>
        /// <param name="purse">What the round opens with.</param>
        /// <param name="capstoneTokens">How many capstone tokens the round opens with.</param>
        /// <param name="costs">What everything is priced at.</param>
        /// <param name="types">The roster.</param>
        /// <param name="map">The playfield a cell is on, or is not.</param>
        /// <param name="board">What stands before this round acts.</param>
        public ComposedRound(
            int wave,
            WaveScript carried,
            UpgradeLadder ladder,
            Purse purse,
            int capstoneTokens,
            CostTable costs,
            UnitTypeTable types,
            HexMap map,
            Board board,
            Ruleset rules = null)
        {
            Wave = wave;
            _rules = rules ?? StreamingContent.ReadRuleset();
            _capstoneTokens = capstoneTokens;
            _carried = carried ?? throw new ArgumentNullException(nameof(carried));
            _ladder = ladder ?? throw new ArgumentNullException(nameof(ladder));
            _opening = purse ?? throw new ArgumentNullException(nameof(purse));
            _costs = costs ?? throw new ArgumentNullException(nameof(costs));
            _types = types ?? throw new ArgumentNullException(nameof(types));
            _map = map ?? throw new ArgumentNullException(nameof(map));
            _standing = board ?? throw new ArgumentNullException(nameof(board));
            _basePalette = Buildable(types, ladder, costs);
            _baseRoster = Walkers(types, costs);
            _palette = _basePalette;
            _roster = _baseRoster;
            _inForce = types;

            // The row opens holding what the run carries, in the order it was
            // last sent in. A round that changes nothing about its wave sends
            // those same slots again, so the empty phase is only ever round
            // one's opening position.
            _phase = BuildPhase.Of(carried.AsSlots());
            _resolved = Resolve(_phase);
        }

        /// <summary>
        /// The round <paramref name="run"/> is about to play, composed against
        /// the state it has now.
        /// </summary>
        /// <remarks>
        /// The run is asked rather than copied. <see cref="Run.Advance"/>
        /// resolves the phase it is handed at <c>Round + 1</c> against the same
        /// board and purse read here, so the phase this composes is the phase
        /// that run will accept.
        /// </remarks>
        public static ComposedRound For(Run run)
        {
            if (run is null)
            {
                throw new ArgumentNullException(nameof(run));
            }

            var round = new ComposedRound(
                run.Round + 1,
                run.Carrying,
                run.Ladder,
                run.Purse,
                run.CapstoneTokens,
                run.Costs,
                run.Types,
                run.Map,
                run.Board,
                run.Rules);

            round._played = run;
            round._held = run.Picks;
            round._offer = Offered(run);
            round.TakeInForce();

            return round;
        }

        private static IReadOnlyList<Modifier> Offered(Run run)
        {
            var offered = new List<Modifier>();

            foreach (int id in run.Offer)
            {
                if (!run.Picks.Contains(id))
                {
                    offered.Add(run.Modifiers.ById(id));
                }
            }

            return offered;
        }

        public IReadOnlyList<Modifier> Offer => _offer;

        public bool HasOffer => _offer.Count > 0;

        public ModifierTable Modifiers => _types.Modifiers;

        public int Picked { get; private set; }

        public bool Declined { get; private set; }

        public IReadOnlyList<int> Held => _held;

        public IReadOnlyList<int> PicksInForce
        {
            get
            {
                if (Picked == 0)
                {
                    return _held;
                }

                var picks = new List<int>(_held) { Picked };

                return picks;
            }
        }

        public Ruleset RulesInForce => Modifiers.Under(_rules, PicksInForce);

        public int Version { get; private set; }

        public bool PickLocked { get; private set; }

        public void LockPick() => PickLocked = true;

        public void Pick(int modifierId)
        {
            RequireUnlocked();

            bool offered = false;

            foreach (Modifier row in _offer)
            {
                offered |= row.Id == modifierId;
            }

            if (!offered)
            {
                throw new ArgumentException(
                    "Modifier " + modifierId.ToString(CultureInfo.InvariantCulture)
                    + " is not in this round's offer, so it cannot be picked.",
                    nameof(modifierId));
            }

            Picked = modifierId;
            Declined = false;
            TakeInForce();
        }

        public void TakeNone()
        {
            RequireUnlocked();
            Picked = 0;
            Declined = HasOffer;
            TakeInForce();
        }

        private void RequireUnlocked()
        {
            if (PickLocked)
            {
                throw new InvalidOperationException(
                    "This round's choice was fixed when its forecast was spent. A forecast is played against "
                    + "the choice it was taken under, so changing it afterwards would buy a second look.");
            }
        }

        public UnitType InForce(UnitType type) => type is null ? null : _inForce.ById(type.Id);

        private void TakeInForce()
        {
            _inForce = PickedRows.Under(_types, PicksInForce);
            _palette = BuildsNothing ? Array.Empty<UnitType>() : InForce(_basePalette);
            _roster = Listed(InForce(_baseRoster));
            Version++;
        }

        private UnitType[] Listed(UnitType[] rows) =>
            _sends == null ? rows : rows.Where(row => _sends.Contains(row.Id)).ToArray();

        private int[] _sends;

        private BuildPhase _incoming;

        private Board _defense;

        private IReadOnlyList<TimedOrder> _defenseOrders;

        public bool SendsNothing { get; private set; }

        public bool BuildsNothing { get; private set; }

        public bool IsFixed { get; private set; }

        public BuildPhase Incoming => _incoming;

        public IReadOnlyList<TimedOrder> PinnedOrders => _defenseOrders ?? _phase.Orders;

        public void HoldAgainst(BuildPhase incoming)
        {
            _incoming = incoming ?? throw new ArgumentNullException(nameof(incoming));
            SendsNothing = true;
            _offer = Array.Empty<Modifier>();
            _sends = incoming.Slots.Where(slot => !slot.IsEmpty).Select(slot => slot.TypeId).Distinct().ToArray();
            TakeInForce();
        }

        public void BreakAgainst(Board defense, IReadOnlyList<TimedOrder> orders, IReadOnlyList<int> sends)
        {
            _defense = defense ?? throw new ArgumentNullException(nameof(defense));
            _defenseOrders = orders ?? throw new ArgumentNullException(nameof(orders));
            BuildsNothing = true;
            _offer = Array.Empty<Modifier>();
            _sends = sends == null || sends.Count == 0 ? null : sends.ToArray();
            TakeInForce();
        }

        public static ComposedRound Showing(Run run, BuildPhase incoming)
        {
            if (run is null) throw new ArgumentNullException(nameof(run));
            if (incoming is null) throw new ArgumentNullException(nameof(incoming));

            var round = new ComposedRound(
                run.Round + 1,
                WaveScript.Nothing,
                run.Ladder,
                Purse.Holding(ShowingGold),
                run.CapstoneTokens,
                run.Costs,
                run.Types,
                run.Map,
                Board.Empty,
                run.Rules);

            round._held = run.Picks;
            round.IsFixed = true;
            round.TakeInForce();
            round._phase = BuildPhase.Of(incoming.Slots.Where(slot => !slot.IsEmpty).ToArray());
            round._resolved = round.Resolve(round._phase);

            return round;
        }

        private const int ShowingGold = 1000000;

        public void Adopt(BuildPhase phase)
        {
            if (phase is null) throw new ArgumentNullException(nameof(phase));

            _resolved = Resolve(phase);
            _phase = phase;
            Version++;
        }

        public void Review(Run tried)
        {
            _played = tried;
            _lastRound = null;
        }

        private UnitType[] InForce(UnitType[] rows)
        {
            var mapped = new UnitType[rows.Length];

            for (int index = 0; index < rows.Length; index++)
            {
                mapped[index] = _inForce.ById(rows[index].Id);
            }

            return mapped;
        }

        private UnitType _against;

        public UnitType Against
        {
            get => InForce(_against);
            set => _against = value;
        }

        public RoundReview LastRound
        {
            get
            {
                if (_lastRound == null && _played != null && _played.Round > 0)
                {
                    _lastRound = RoundReview.Of(_played, _played.Round - 1);
                }

                return _lastRound;
            }
        }

        public TowerTally LastRoundAt(int column, int row)
        {
            Placement? placement = Board.PlacementOn(column, row);
            RoundReview review = placement.HasValue ? LastRound : null;

            if (review == null)
            {
                return null;
            }

            TowerTally kept = null;

            foreach (TowerTally tower in review.Towers)
            {
                if (tower.Placement == placement.Value.Id)
                {
                    kept = tower;
                }
            }

            if (kept == null)
            {
                return null;
            }

            var sold = new HashSet<(int, int)>();

            foreach (BuildAction action in _phase.Actions)
            {
                if (action.Kind == ActionKind.Sell)
                {
                    sold.Add((action.Column, action.Row));
                }

                if (action.Kind == ActionKind.Merge
                    && action.Column == column
                    && action.Row == row
                    && !sold.Contains((action.OtherColumn, action.OtherRow)))
                {
                    kept = kept.JoinedBy(TallyAt(review, action.OtherColumn, action.OtherRow));
                }
            }

            return kept;
        }

        private static TowerTally TallyAt(RoundReview review, int column, int row)
        {
            foreach (TowerTally tower in review.Towers)
            {
                if (tower.Column == column && tower.Row == row)
                {
                    return tower;
                }
            }

            return null;
        }

        public float CrossingSeconds(UnitType creep) =>
            Rates.CrossingTicks(_map, creep) / (float)Match.TicksPerSecond;

        /// <summary>Which round of the run this is.</summary>
        public int Wave { get; }

        /// <summary>The playfield being built on.</summary>
        public HexMap Map => _map;

        public UpgradeLadder Ladder => _ladder;

        public Ruleset Rules => _rules;

        /// <summary>
        /// What has been composed so far. What a commit hands to
        /// <see cref="Run.Advance"/>, unchanged.
        /// </summary>
        public BuildPhase Phase => Picked == 0 ? _phase : _phase.Picking(Picked);

        /// <summary>What would be standing if this round were committed now.</summary>
        public Board Board => _defense ?? _resolved.Board;

        /// <summary>What would be left in the purse if it were committed now.</summary>
        public int Gold => _resolved.Purse.Gold;

        public int CapstoneTokens => _capstoneTokens - _resolved.CapstoneTokensSpent;

        /// <summary>
        /// Every tower that may be stood on an empty cell outright, cheapest
        /// first. What the palette lists.
        /// </summary>
        /// <remarks>
        /// A row some edge of the ladder points at is left off, because it is
        /// refused to <c>place</c> and reached by upgrading the rung below it —
        /// so listing it would be offering an action the rules turn down. See
        /// <see cref="Cheapest"/>.
        /// </remarks>
        public IReadOnlyList<UnitType> Palette => _palette;

        /// <summary>
        /// Every creep the roster can send, cheapest first. What a box's list is
        /// drawn from before legality narrows it.
        /// </summary>
        /// <remarks>
        /// <b>All of them, from wave one.</b> There are no unlocks: the
        /// offering, the take and the rounds that widened them came off with
        /// #179, so what a wave may carry is the roster and the only question
        /// left is price. Same ordering rule as <see cref="Palette"/> for the
        /// same reason -- a list that reshuffled itself as the purse moved would
        /// make the thing under the pointer depend on what was last bought.
        /// </remarks>
        public IReadOnlyList<UnitType> Roster => _roster;

        /// <summary>
        /// The wave as it has been composed: one slot per box, in the order they
        /// arrive in.
        /// </summary>
        /// <remarks>
        /// <b>Never an empty slot.</b> The rules model one -- a phase may carry
        /// a slot nobody filled in, and <see cref="BuildPhase.Resolve"/> skips
        /// it -- and nothing on this side produces one: emptying a box takes it
        /// out of the row and closes the gap. That is a narrowing in what the
        /// screen composes rather than a change to what a phase may say, which
        /// is why nothing about it moved in <c>sim</c>. See #197.
        /// </remarks>
        public IReadOnlyList<WaveSlot> Slots => _phase.Slots;

        /// <summary>What one of these costs, out of the table a purchase is actually priced by.</summary>
        public int PriceOf(UnitType type) => PriceOf(type, One);

        /// <summary>What this many of them come to, out of that same table.</summary>
        public int PriceOf(UnitType type, int count)
        {
            if (type is null)
            {
                throw new ArgumentNullException(nameof(type));
            }

            return _costs.PriceOf(Purchase.Unit(type.Id), count);
        }

        /// <summary>
        /// What the box at <paramref name="index"/> is sending. Never null,
        /// because a composed wave carries no empty slot.
        /// </summary>
        public UnitType CreepIn(int index) => _inForce.ById(Slots[index].TypeId);

        public UnitType TypeOf(int typeId) => _inForce.ById(typeId);

        /// <summary>
        /// The creeps that may fill the box at <paramref name="index"/>, in
        /// roster order. What that box's list offers, and the whole of it.
        /// </summary>
        /// <remarks>
        /// <para>
        /// <b>Three rules, none of them written here.</b> Every one is answered
        /// by resolving a candidate wave and throwing the <see cref="Build"/>
        /// away, exactly as <see cref="Allows"/> does for the board: a creep the
        /// purse cannot cover once the towers have been paid for is absent, and
        /// so is one another box already sends -- <see cref="BuildPhase.Resolve"/>
        /// refuses a duplicate, so the list simply does not offer one. There is
        /// no copy of either rule over here to disagree with <c>sim</c>.
        /// </para>
        /// <para>
        /// <b>The creep already in the box is not in its own list.</b> Choosing
        /// it would be an allocation that allocates nothing, and it would arrive
        /// as a change of count nobody asked for -- see <see cref="Send"/>,
        /// which fills a box with one. Raising a count is
        /// <see cref="SendMore"/>, and it is a separate affordance because it is
        /// a separate decision.
        /// </para>
        /// <para>
        /// <paramref name="index"/> may be one past the last filled box, which
        /// is the trailing empty one: filling it appends a slot and the row
        /// grows by the box behind it. Nothing bounds how far that goes, which
        /// is <c>sim/BuildPhase.cs</c>'s "nothing bounds how many slots a wave
        /// carries" said on screen.
        /// </para>
        /// </remarks>
        public IReadOnlyList<UnitType> Sendable(int index)
        {
            var creeps = new List<UnitType>();

            if (SendsNothing || IsFixed || index < 0 || index > Slots.Count)
            {
                return creeps;
            }

            int standing = index < Slots.Count ? Slots[index].TypeId : 0;

            foreach (UnitType creep in _roster)
            {
                if (creep.Id != standing && Resolves(Rewritten(index, WaveSlot.Of(creep.Id, One))))
                {
                    creeps.Add(creep);
                }
            }

            return creeps;
        }

        /// <summary>
        /// Whether the box at <paramref name="index"/> could send one more than
        /// it does. False where there is no such box.
        /// </summary>
        public bool CanSendMore(int index) =>
            !IsFixed
            && index >= 0
            && index < Slots.Count
            && Resolves(Rewritten(index, WaveSlot.Of(Slots[index].TypeId, Slots[index].Count + One, Slots[index].Delay)));

        /// <summary>
        /// Puts one of <paramref name="creep"/> in the box at
        /// <paramref name="index"/>, appending a box where that is one past the
        /// end.
        /// </summary>
        /// <remarks>
        /// <para>
        /// <b>One of them, never the count the box was holding.</b> A box
        /// holding three of something and handed something dearer would either
        /// refuse or spend the round's purse on a click that read as "this one
        /// instead". Starting at one is the reading that is affordable wherever
        /// the creep was offered at all, because one of it is exactly what
        /// <see cref="Sendable"/> priced.
        /// </para>
        /// <para>
        /// The refusal is not caught, for the reason it is not caught in
        /// <see cref="Do"/>: every box asks <see cref="Sendable"/> first, so a
        /// creep arriving here that does not resolve means something offered
        /// what it should not have.
        /// </para>
        /// </remarks>
        public void Send(int index, UnitType creep)
        {
            if (creep is null)
            {
                throw new ArgumentNullException(nameof(creep));
            }

            // One past the end is the trailing empty box and appends. Anything
            // further along is a box that does not exist, and it is refused
            // rather than clamped: every caller of these four asks Sendable or
            // CanSendMore first, so an index arriving here that names nothing
            // means something on screen counted the row wrong, which wants a
            // stack trace and not a wave quietly composed at the wrong position.
            Bounded(index, Slots.Count);
            Compose(Rewritten(index, WaveSlot.Of(creep.Id, One, HoldOf(index))));
        }

        /// <summary>Sends one more of what the box at <paramref name="index"/> holds.</summary>
        public void SendMore(int index)
        {
            Bounded(index, Slots.Count - One);
            Compose(Rewritten(index, WaveSlot.Of(Slots[index].TypeId, Slots[index].Count + One, Slots[index].Delay)));
        }

        /// <summary>
        /// Whether the box at <paramref name="index"/> can be lowered at all.
        /// False where there is no such box.
        /// </summary>
        /// <remarks>
        /// <b>A count only lowers as far as what is carried.</b> A creep is
        /// bought once and attacks every round after, so the creeps a previous
        /// round paid for are a floor under this one's box rather than a bill it
        /// may reconsider. This is the offering call the wave bar asks before it
        /// offers the verb.
        /// <para>
        /// It asks by resolving the wave that would result and discarding it,
        /// exactly as <see cref="CanSendMore"/> does, so the floor is read off
        /// the same rule that enforces it. Comparing the count against
        /// <c>_carried</c> here would have been a second copy of the monotone
        /// rule, free to disagree with <c>sim</c> -- which is the one thing this
        /// class exists not to have.
        /// </para>
        /// </remarks>
        public bool CanSendFewer(int index) =>
            !IsFixed
            && index >= 0
            && index < Slots.Count
            && Resolves(Lowered(index));

        /// <summary>
        /// The wave this box one lower makes: the count less one, or the box
        /// gone where it was holding a single creep.
        /// </summary>
        private WaveSlot[] Lowered(int index) =>
            Slots[index].Count <= One
                ? Without(index)
                : Rewritten(index, WaveSlot.Of(Slots[index].TypeId, Slots[index].Count - One, Slots[index].Delay));

        /// <summary>
        /// Sends one fewer. At one more than is carried this empties the box,
        /// which takes it out of the row and closes the gap behind it.
        /// </summary>
        /// <remarks>
        /// Lowering costs nothing and is refunded, so it is never refused for
        /// money -- but it is refused below what the round carries, and
        /// <see cref="CanSendFewer"/> is what a screen asks first. Reaching here
        /// on a box already at its floor leaves the wave alone rather than
        /// composing one the simulation would throw on.
        /// </remarks>
        public void SendFewer(int index)
        {
            Bounded(index, Slots.Count - One);

            if (!CanSendFewer(index))
            {
                return;
            }

            Compose(Lowered(index));
        }

        /// <summary>
        /// Takes the box at <paramref name="index"/> out of the row. What is
        /// behind it closes up, so a composed wave never carries a hole.
        /// </summary>
        /// <remarks>
        /// A box holding carried creeps cannot be taken out at all -- there is
        /// no leaving a creep at home -- so this leaves the wave alone rather
        /// than composing one that would be refused.
        /// </remarks>
        public void SendNone(int index)
        {
            Bounded(index, Slots.Count - One);

            if (!Resolves(Without(index)))
            {
                return;
            }

            Compose(Without(index));
        }

        /// <summary>
        /// Moves the box at <paramref name="from"/> to <paramref name="to"/>,
        /// which is what dragging one does.
        /// </summary>
        /// <remarks>
        /// <para>
        /// <b>This is a decision and not a tidy-up.</b> A slot's position is its
        /// release order -- ADR-0051, and <c>sim/BuildPhase.cs</c> -- so the box
        /// dragged to the front is the creep that walks out first, and the same
        /// creeps in another order are a different round rather than a second
        /// spelling of one.
        /// </para>
        /// <para>
        /// It cannot be refused. Rearranging changes neither the bill nor which
        /// creeps are sent, so a wave that resolved resolves in every order. The
        /// resolve below is what re-prices what is on screen rather than what
        /// permits the move, and it is here because every other verb goes
        /// through it and a second path that skipped it is the one that would
        /// leave the purse stale.
        /// </para>
        /// </remarks>
        public void Rearrange(int from, int to)
        {
            if (from < 0 || from >= Slots.Count || to < 0 || to >= Slots.Count || from == to)
            {
                return;
            }

            WaveSlot moved = Slots[from];
            WaveSlot[] shortened = Without(from);
            var rearranged = new WaveSlot[shortened.Length + 1];

            for (int index = 0; index < rearranged.Length; index++)
            {
                rearranged[index] = index == to ? moved : shortened[index < to ? index : index - 1];
            }

            Compose(rearranged);
        }

        /// <summary>Whether the purse could cover one of these, as it stands.</summary>
        public bool CanAfford(UnitType type) => PriceOf(type) <= Gold;

        public int Refusals { get; private set; }

        public void Refuse() => Refusals++;

        public int WaveWorth()
        {
            int worth = 0;

            for (int index = 0; index < Slots.Count; index++)
            {
                worth += PriceOf(CreepIn(index), Slots[index].Count);
            }

            return worth;
        }

        public int WaveCharge()
        {
            int charge = 0;

            for (int index = 0; index < Slots.Count; index++)
            {
                int bought = Slots[index].Count - _carried.CountOf(Slots[index].TypeId);
                charge += PriceOf(CreepIn(index), Math.Max(0, bought));
            }

            return charge;
        }

        /// <summary>
        /// What stands on a cell of the composed board, or null where nothing
        /// does. Includes what this round has placed and not yet committed.
        /// </summary>
        public UnitType StandingOn(int column, int row) => InForce(Board.TypeOn(column, row));

        public int RefundOn(int column, int row) => Board.PlacementOn(column, row)?.Gold ?? 0;

        /// <summary>
        /// Whether the rules would accept <paramref name="action"/> as the next
        /// thing this round does.
        /// </summary>
        /// <remarks>
        /// <para>
        /// <b>The refusal is the answer, and it is thrown away.</b> The
        /// candidate phase is this one with the action appended, resolved
        /// against the round's opening state — the identical call a stored
        /// command stream is validated by. So a hex that does not light is a hex
        /// <see cref="BuildPhase.Resolve"/> would have refused, in the exact
        /// words it would have refused it in, and prevention cannot drift away
        /// from refusal because there is only one of them.
        /// </para>
        /// <para>
        /// <b>What is prevented is what the rules refuse, and nothing more.</b>
        /// An action that is legal and bad resolves, so it is offered. See
        /// ADR-0051.
        /// </para>
        /// </remarks>
        public bool Allows(BuildAction action)
        {
            if (BuildsNothing)
            {
                return false;
            }

            try
            {
                Resolve(_phase.With(action));

                return true;
            }
            catch (SimulationException)
            {
                return false;
            }
        }

        /// <summary>
        /// Adds <paramref name="action"/> to the round.
        /// </summary>
        /// <remarks>
        /// The refusal is not caught. Every affordance on screen asks
        /// <see cref="Allows"/> first, so an action arriving here that does not
        /// resolve means something offered what it should not have — which is a
        /// defect in the view and wants a stack trace, not a shrug. ADR-0051
        /// makes that assertion the reason prevention is safe to rely on.
        /// </remarks>
        public void Do(BuildAction action)
        {
            BuildPhase grown = _phase.With(action);

            _resolved = Resolve(grown);
            _phase = grown;
            Version++;
        }

        public const int OffRoadTick = 300;

        private UnitType _timing;

        public OrderTable OrderTypes => _types.Orders;

        public IReadOnlyList<TimedOrder> Orders => _phase.Orders;

        public bool CanOrderMore => !BuildsNothing && _phase.Orders.Count < OrderTable.MostARound;

        public OrderType Aiming { get; private set; }

        public int Moving { get; private set; } = -1;

        public int Selected { get; set; } = -1;

        public int PointingColumn { get; private set; } = -1;

        public int PointingRow { get; private set; } = -1;

        public bool IsPointing => PointingColumn >= 0;

        public UnitType Timing
        {
            get
            {
                UnitType chosen = InForce(_timing) ?? Against;

                return chosen ?? (_roster.Length > 0 ? _roster[0] : null);
            }

            set => _timing = value;
        }

        public void Point(int column, int row)
        {
            if (column == PointingColumn && row == PointingRow)
            {
                return;
            }

            PointingColumn = column;
            PointingRow = row;
        }

        public void PointNowhere() => Point(-1, -1);

        public void Aim(OrderType type)
        {
            if (type != null && !CanOrderMore)
            {
                Refuse();

                return;
            }

            Aiming = type;
            Moving = -1;
            Version++;
        }

        public void AimMove(int index)
        {
            if (index < 0 || index >= Orders.Count)
            {
                return;
            }

            Aiming = OrderTypes.ById(Orders[index].OrderId);
            Moving = index;
            Selected = index;
            Version++;
        }

        public void StopAiming()
        {
            if (Aiming == null)
            {
                return;
            }

            Aiming = null;
            Moving = -1;
            Version++;
        }

        public bool Allows(TimedOrder order)
        {
            if (BuildsNothing)
            {
                return false;
            }

            try
            {
                Resolve(_phase.Ordering(order));

                return true;
            }
            catch (SimulationException)
            {
                return false;
            }
        }

        public int Order(TimedOrder order)
        {
            TakeOrders(_phase.Ordering(order));
            Selected = IndexOf(order);

            return Selected;
        }

        public void Unorder(int index)
        {
            if (index < 0 || index >= Orders.Count)
            {
                return;
            }

            TakeOrders(_phase.WithoutOrder(index));
            Selected = -1;

            if (Moving == index)
            {
                Aiming = null;
                Moving = -1;
            }
            else if (Moving > index)
            {
                Moving--;
            }
        }

        public int Retime(int index, int tick)
        {
            if (index < 0 || index >= Orders.Count)
            {
                return -1;
            }

            TimedOrder was = Orders[index];

            return Replace(index, TimedOrder.Of(was.OrderId, was.Column, was.Row, Clamp(tick)));
        }

        public int Reposition(int index, int column, int row)
        {
            if (index < 0 || index >= Orders.Count)
            {
                return -1;
            }

            TimedOrder was = Orders[index];

            return Replace(index, TimedOrder.Of(was.OrderId, column, row, was.Tick));
        }

        public int PlaceAimed(int column, int row)
        {
            if (Aiming == null)
            {
                return -1;
            }

            int placed;

            if (Moving >= 0)
            {
                placed = Reposition(Moving, column, row);
            }
            else
            {
                TimedOrder order = TimedOrder.Of(Aiming.Id, column, row, DefaultTickAt(column, row));

                if (!CanOrderMore || !Allows(order))
                {
                    Refuse();

                    return -1;
                }

                placed = Order(order);
            }

            Aiming = null;
            Moving = -1;
            Version++;

            return placed;
        }

        public int DefaultTickAt(int column, int row)
        {
            UnitType creep = Timing;
            int walking = creep is null ? Arrival.OffTheRoad : WalkingTick(creep, column, row);

            return walking == Arrival.OffTheRoad ? OffRoadTick : Clamp(walking);
        }

        public int WalkingTick(UnitType creep, int column, int row) =>
            creep is null ? Arrival.OffTheRoad : Arrival.TickReaching(_map, InForce(creep), 0, column, row);

        public IReadOnlyList<SlotArrival> SlotsReaching(int column, int row) =>
            Arrival.OfSlots(_map, _incoming ?? Phase, _inForce, column, row);

        public int FirstReleaseOf(int slot) => _phase.FirstReleaseOf(slot);

        public int HoldOf(int slot) => slot >= 0 && slot < Slots.Count ? Slots[slot].Delay : 0;

        public bool CanHold(int slot, int ticks) =>
            !IsFixed && slot >= 0 && slot < Slots.Count && ticks >= 0 && ticks <= BuildPhase.LongestDelay;

        public void Hold(int slot, int ticks)
        {
            if (!CanHold(slot, ticks))
            {
                Refuse();

                return;
            }

            BuildPhase held = _phase.Delaying(slot, ticks);

            _resolved = Resolve(held);
            _phase = held;
            Version++;
        }

        public IReadOnlyList<int> ReleaseOrder()
        {
            var slots = new List<int>();

            for (int slot = 0; slot < Slots.Count; slot++)
            {
                slots.Add(slot);
            }

            return slots.OrderBy(FirstReleaseOf).ThenBy(slot => slot).ToList();
        }

        public int ReleasePosition(int slot)
        {
            IReadOnlyList<int> order = ReleaseOrder();

            for (int position = 0; position < order.Count; position++)
            {
                if (order[position] == slot)
                {
                    return position;
                }
            }

            return -1;
        }

        private int Replace(int index, TimedOrder order)
        {
            BuildPhase without = _phase.WithoutOrder(index);
            BuildPhase with = without.Ordering(order);

            try
            {
                Resolve(with);
            }
            catch (SimulationException)
            {
                Refuse();

                return index;
            }

            TakeOrders(with);
            Selected = IndexOf(order);

            if (Moving == index)
            {
                Moving = Selected;
            }
            else if (Moving >= 0)
            {
                Aiming = null;
                Moving = -1;
            }

            return Selected;
        }

        private void TakeOrders(BuildPhase next)
        {
            _resolved = Resolve(next);
            _phase = next;
            Version++;
        }

        private int IndexOf(TimedOrder order)
        {
            for (int index = Orders.Count - 1; index >= 0; index--)
            {
                if (Orders[index].Equals(order))
                {
                    return index;
                }
            }

            return -1;
        }

        private static int Clamp(int tick) => Math.Max(0, Math.Min(OrderTable.LatestTick, tick));

        /// <summary>
        /// The rungs the tower on a cell may be upgraded into right now, in the
        /// order the ladder carries them.
        /// </summary>
        /// <remarks>
        /// Only what resolves: an edge whose target this round cannot afford is
        /// not offered, and neither is anything on a cell with nothing standing
        /// on it. A tower with no affordable upgrade offers none, which is what
        /// ADR-0051's prevention means at a hex. A capstone the round holds no
        /// token for is unaffordable in exactly that sense and drops out here
        /// through the same resolve, with no second rule about it.
        /// </remarks>
        public IReadOnlyList<UnitType> UpgradesOn(int column, int row)
        {
            var rungs = new List<UnitType>();
            UnitType standing = StandingOn(column, row);

            if (standing is null)
            {
                return rungs;
            }

            for (int index = 0; index < _ladder.Count; index++)
            {
                UpgradeEdge edge = _ladder.Edges[index];

                if (edge.From != standing.Id)
                {
                    continue;
                }

                if (Allows(BuildAction.Of(ActionKind.Upgrade, edge.To, column, row)))
                {
                    rungs.Add(_inForce.ById(edge.To));
                }
            }

            return rungs;
        }

        /// <summary>
        /// Whether climbing to this rung from what stands on a cell is bought
        /// with a capstone token rather than with gold.
        /// </summary>
        /// <remarks>
        /// Asked of the ladder, which is where the price is written, so a bar
        /// that prints what a rung costs is reading the same file the refusal
        /// reads. False for a cell with nothing on it: there is no edge to
        /// price, and <see cref="UpgradesOn"/> offers nothing there.
        /// </remarks>
        public bool CostsACapstoneToken(int column, int row, UnitType rung)
        {
            if (rung is null)
            {
                throw new ArgumentNullException(nameof(rung));
            }

            UnitType standing = StandingOn(column, row);

            return !(standing is null) && _ladder.IsCapstoneEdge(standing.Id, rung.Id);
        }

        /// <summary>
        /// One resolution of a candidate, against the round's opening state.
        /// The single call every question in this class is answered by.
        /// </summary>
        private Build Resolve(BuildPhase phase) =>
            phase.Resolve(
                Wave, _carried, _ladder, _opening, _capstoneTokens, _costs, _types, _map, _rules, _standing);

        /// <summary>
        /// Whether a wave would resolve on this phase's actions. The wave half
        /// of <see cref="Allows"/>, and the same discarded candidate.
        /// </summary>
        private bool Resolves(WaveSlot[] slots)
        {
            try
            {
                Resolve(_phase.Sending(slots));

                return true;
            }
            catch (SimulationException)
            {
                return false;
            }
        }

        /// <summary>
        /// Takes a composed wave, and takes the purse and the board that follow
        /// from it. The one write the wave verbs above all end at.
        /// </summary>
        /// <remarks>
        /// The refusal is not caught, for the reason it is not caught in
        /// <see cref="Do"/>. Everything that reaches here either asked
        /// <see cref="Sendable"/> or <see cref="CanSendMore"/> first, or is a
        /// move that spends nothing.
        /// </remarks>
        private void Compose(WaveSlot[] slots)
        {
            BuildPhase sending = _phase.Sending(slots);

            _resolved = Resolve(sending);
            _phase = sending;
            Version++;
        }

        /// <summary>
        /// Refuses a box that is not in the row. <paramref name="last"/> is the
        /// furthest position the verb accepts.
        /// </summary>
        private static void Bounded(int index, int last)
        {
            if (index < 0 || index > last)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(index),
                    index,
                    "There is no such box in the composed wave. The row runs from 0 to "
                    + last.ToString(CultureInfo.InvariantCulture)
                    + " for this verb.");
            }
        }

        /// <summary>
        /// The composed wave with one box's slot replaced, or with a box
        /// appended where <paramref name="index"/> is one past the end.
        /// </summary>
        private WaveSlot[] Rewritten(int index, WaveSlot slot)
        {
            IReadOnlyList<WaveSlot> slots = Slots;
            var rewritten = new WaveSlot[index < slots.Count ? slots.Count : slots.Count + 1];

            for (int at = 0; at < rewritten.Length; at++)
            {
                rewritten[at] = at == index ? slot : slots[at];
            }

            return rewritten;
        }

        /// <summary>The composed wave with one box taken out and the gap closed.</summary>
        private WaveSlot[] Without(int index)
        {
            IReadOnlyList<WaveSlot> slots = Slots;
            var shortened = new WaveSlot[slots.Count - 1];

            for (int at = 0; at < shortened.Length; at++)
            {
                shortened[at] = slots[at < index ? at : at + 1];
            }

            return shortened;
        }

        /// <summary>
        /// Every tower the roster can stand on a cell outright, cheapest first.
        /// </summary>
        /// <remarks>
        /// A row some edge of the ladder points at is left off, because it is
        /// refused to <c>place</c> and reached by upgrading the rung below it.
        /// </remarks>
        private static UnitType[] Buildable(UnitTypeTable types, UpgradeLadder ladder, CostTable costs) =>
            Cheapest(
                types,
                costs,
                type => type.Role == UnitRole.Placed
                    && !ladder.IsTargetOfAnEdge(type.Id)
                    && !ladder.IsResultOfAMerge(type.Id));

        /// <summary>Every creep the roster can send, cheapest first.</summary>
        /// <remarks>
        /// No filter beyond the role. A tower is left off the palette when the
        /// ladder points at it, because placing one is refused; there is no
        /// equivalent on this side -- a wave has no prerequisites and no
        /// unlocks, so every walking row is sendable and price is the only
        /// question. See ADR-0051 and #179.
        /// </remarks>
        private static UnitType[] Walkers(UnitTypeTable types, CostTable costs) =>
            Cheapest(types, costs, type => type.Role == UnitRole.Moving);

        /// <summary>
        /// The rows of a roster that <paramref name="wanted"/> keeps, cheapest
        /// first and then by id so the order is settled.
        /// </summary>
        /// <remarks>
        /// One ordering for both lists, because they are the same list read two
        /// ways: the palette and the wave bar are the two halves of one purse,
        /// and a bar that sorted by price beside one that sorted by id would be
        /// two answers to a question nobody asked twice.
        /// </remarks>
        private static UnitType[] Cheapest(
            UnitTypeTable types, CostTable costs, Func<UnitType, bool> wanted)
        {
            var rows = new List<UnitType>();

            for (int index = 0; index < types.Count; index++)
            {
                UnitType type = types.Types[index];

                if (wanted(type))
                {
                    rows.Add(type);
                }
            }

            rows.Sort((left, right) =>
            {
                int byPrice = costs.PriceOf(Purchase.Unit(left.Id), One)
                    .CompareTo(costs.PriceOf(Purchase.Unit(right.Id), One));

                return byPrice != 0 ? byPrice : left.Id.CompareTo(right.Id);
            });

            return rows.ToArray();
        }
    }
}
