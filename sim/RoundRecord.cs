using System;
using System.Collections.Generic;
using System.Globalization;

namespace Sim
{
    /// <summary>
    /// A stored round: the stage it was played at, the wall that stood and the
    /// wave that walked, in one run of bytes.
    /// </summary>
    /// <remarks>
    /// <para>
    /// <b>A wall and a wave, because that is what a round is to somebody
    /// else.</b> <see cref="RoundOrders"/> is the pair a run resolves against,
    /// and this is that pair written down. A defense on its own would enter a
    /// field with nothing to send, and half of every pairing -- the direction a
    /// run spends health on -- would be an opponent standing still.
    /// </para>
    /// <para>
    /// <b>The stage is the field this kind adds.</b> A pool is drawn from per
    /// stage, so a stored round says which one it was played at and is drawn
    /// against runs standing at that one. Stages are counted from one, as a
    /// wave is: zero is refused rather than read as the first, because a round
    /// nobody played is not a round anybody should meet.
    /// </para>
    /// <para>
    /// <b>Both halves are inlined whole, headers and all.</b> A defense and a
    /// wave each have a reader, a canonical order and a format version of their
    /// own; carrying their bytes means the tower loop and the order loop exist
    /// once, and it means the cross-check that all three headers name one
    /// ruleset comes with them. It is the arrangement
    /// <see cref="ReplayBundle"/> uses for the same two halves.
    /// </para>
    /// <para>
    /// <b>The map is named by the defense and not again here</b>, and the seed
    /// is nowhere at all. A defense already carries the hash that pins the
    /// geometry and the handle that looks a map up; a seed belongs to the run
    /// that played the round, and putting one here would make rolling different
    /// dice a different stored round. See
    /// <c>docs/adr/0057-a-stored-round-is-a-wall-and-a-wave-at-a-stage.md</c>.
    /// </para>
    /// </remarks>
    public sealed class RoundRecord
    {
        /// <summary>The first stage a round can be recorded at. Stages count from one.</summary>
        public const int FirstStage = 1;

        /// <summary>The deepest stage the <c>u16</c> stage field can hold.</summary>
        public const int DeepestStage = 65535;

        private static readonly int[] NoPicks = new int[0];

        private static readonly TimedOrder[] NoOrders = new TimedOrder[0];

        private readonly int[] _picks;

        private readonly TimedOrder[] _orders;

        private RoundRecord(
            RecordHeader header,
            int stage,
            GhostRecord ghost,
            WaveRecord wave,
            int[] picks,
            TimedOrder[] orders)
        {
            Header = header;
            Stage = stage;
            Ghost = ghost;
            Wave = wave;
            _picks = picks;
            _orders = orders;
        }

        public IReadOnlyList<int> Picks => _picks;

        public IReadOnlyList<TimedOrder> Orders => _orders;

        /// <summary>Magic, format version, simulation version, content hash.</summary>
        public RecordHeader Header { get; }

        /// <summary>Which round of a run this was, counted from one.</summary>
        public int Stage { get; }

        /// <summary>The wall that stood.</summary>
        public GhostRecord Ghost { get; }

        /// <summary>The wave that walked.</summary>
        public WaveRecord Wave { get; }

        /// <summary>The hash of the parsed grid the wall was built on.</summary>
        public Hash64 MapHash => Ghost.MapHash;

        /// <summary>
        /// Which map the wall claims to be on, or
        /// <see cref="GhostRecord.NoMapHandle"/> where it does not say.
        /// </summary>
        public int MapHandle => Ghost.MapHandle;

        /// <summary>Records a live round, at the current format version.</summary>
        /// <param name="map">The board the wall stands on, by hash.</param>
        /// <param name="defense">The wall, in canonical order.</param>
        /// <param name="wave">What was sent.</param>
        /// <param name="types">The roster both halves are read against.</param>
        /// <param name="stage">Which round of the run this was, counted from one.</param>
        /// <param name="mapHandle">Which map the wall claims to be on, for looking one up.</param>
        public static RoundRecord Of(
            HexMap map,
            TowerLayout defense,
            WaveScript wave,
            UnitTypeTable types,
            int stage,
            int mapHandle) =>
            Of(map, defense, wave, types, stage, mapHandle, NoPicks, NoOrders);

        public static RoundRecord Of(
            HexMap map,
            TowerLayout defense,
            WaveScript wave,
            UnitTypeTable types,
            int stage,
            int mapHandle,
            IReadOnlyList<int> picks,
            IReadOnlyList<TimedOrder> orders)
        {
            if (types is null)
            {
                throw new ArgumentNullException(nameof(types));
            }

            if (picks is null)
            {
                throw new ArgumentNullException(nameof(picks));
            }

            if (orders is null)
            {
                throw new ArgumentNullException(nameof(orders));
            }

            RequireStage(stage);

            var keptPicks = new int[picks.Count];

            for (int index = 0; index < keptPicks.Length; index++)
            {
                RequirePick(picks[index], index == 0 ? 0 : keptPicks[index - 1]);
                keptPicks[index] = picks[index];
            }

            var keptOrders = new TimedOrder[orders.Count];

            for (int index = 0; index < keptOrders.Length; index++)
            {
                if (index > 0 && orders[index].Tick < keptOrders[index - 1].Tick)
                {
                    throw new SimulationException(
                        "A stored round gives "
                        + orders[index].ToString()
                        + " after "
                        + keptOrders[index - 1].ToString()
                        + ". Orders are stored in the order their ticks come round.");
                }

                keptOrders[index] = orders[index];
            }

            return new RoundRecord(
                RecordHeader.Current(RecordKind.Round, types.ContentHash),
                stage,
                GhostRecord.Of(map, defense, types, mapHandle),
                WaveRecord.Of(wave, types),
                keptPicks,
                keptOrders);
        }

        /// <summary>Reads a stored round from bytes, naming them in any error message.</summary>
        public static RoundRecord FromBytes(string record, byte[] bytes) =>
            FromBytes(record, bytes, halvesMayBeEmpty: false);

        internal static RoundRecord FromBytes(string record, byte[] bytes, bool halvesMayBeEmpty)
        {
            var cursor = new ByteCursor(record, bytes);
            RecordHeader header = RecordHeader.Read(cursor, RecordKind.Round);

            switch (header.FormatVersion)
            {
                case 0:
                    return ReadBody(cursor, header, halvesMayBeEmpty, timed: false);

                case 1:
                    return ReadBody(cursor, header, halvesMayBeEmpty, timed: true);

                default:
                    throw cursor.Fault(
                        "is stored round format version "
                        + header.FormatVersion.ToString(CultureInfo.InvariantCulture)
                        + ", which the read gate accepted and this reader has no branch for. The two "
                        + "lists have drifted apart, which is a fault in this build rather than in the "
                        + "record.");
            }
        }

        /// <summary>The bytes, in the layout of the format version this record is stamped with -- the current one for every record made here.</summary>
        public byte[] ToBytes()
        {
            byte[] ghost = Ghost.ToBytes();
            byte[] wave = Wave.ToBytes();
            bool timed = Header.FormatVersion >= RecordFormat.TimedRoundVersion;
            int tail = timed
                ? 4 + (_picks.Length * RecordFormat.PickBytes) + (_orders.Length * RecordFormat.TimedOrderBytes)
                : 0;

            var writer = new ByteWriter(RecordFormat.HeaderBytes + 2 + ghost.Length + wave.Length + tail);

            Header.Write(writer);
            writer.U16("stage", Stage);
            writer.Raw(ghost);
            writer.Raw(wave);

            if (timed)
            {
                writer.U16("pick count", _picks.Length);

                for (int index = 0; index < _picks.Length; index++)
                {
                    writer.U16("pick modifier id", _picks[index]);
                }

                writer.U16("order count", _orders.Length);

                for (int index = 0; index < _orders.Length; index++)
                {
                    writer.U16("order id", _orders[index].OrderId);
                    writer.I16("order column", _orders[index].Column);
                    writer.I16("order row", _orders[index].Row);
                    writer.U32("order tick", _orders[index].Tick);
                }
            }

            return writer.ToArray();
        }

        /// <summary>
        /// The round as a pool wants it: the pair a field is resolved against,
        /// resolved against a type table.
        /// </summary>
        /// <remarks>
        /// Both halves refuse a type id this table has never heard of, and
        /// neither drops the row -- a stored round read with a tower or an order
        /// missing is an opponent nobody played against.
        /// </remarks>
        public RoundOrders ToOrders(UnitTypeTable types, HexMap map)
        {
            if (types is null)
            {
                throw new ArgumentNullException(nameof(types));
            }

            if (map is null)
            {
                throw new ArgumentNullException(nameof(map));
            }

            TowerLayout defense = Ghost.ToLayout(types);
            WaveScript wave = Wave.ToScript(types);

            try
            {
                defense = defense.Giving(types.Orders.Placed(_orders, map));
            }
            catch (SimulationException refused)
            {
                throw new RecordException(
                    "stored round",
                    "holds an order this content and map cannot give. " + refused.Message);
            }

            try
            {
                return RoundOrders.Of(defense, wave, _picks, types);
            }
            catch (SimulationException refused)
            {
                throw new RecordException(
                    "stored round",
                    "holds a pick this content cannot apply. " + refused.Message);
            }
        }

        public override string ToString() =>
            Header.ToString()
            + ", stage "
            + Stage.ToString(CultureInfo.InvariantCulture)
            + ", "
            + Ghost.Count.ToString(CultureInfo.InvariantCulture)
            + " towers and "
            + Wave.Count.ToString(CultureInfo.InvariantCulture)
            + " orders on map "
            + MapHash.ToString();

        /// <summary>
        /// Version 0: <c>u16 stage</c>, then a whole defense record and a whole
        /// wave record.
        /// </summary>
        private static RoundRecord ReadBody(
            ByteCursor cursor, RecordHeader header, bool halvesMayBeEmpty, bool timed)
        {
            int stage = cursor.U16("the stage");

            if (stage < FirstStage)
            {
                throw cursor.Fault(
                    "was played at stage "
                    + stage.ToString(CultureInfo.InvariantCulture)
                    + ". A run counts its rounds from one, so stage zero is a round nobody played rather "
                    + "than the first one.");
            }

            GhostRecord ghost = GhostRecord.ReadFrom(cursor, halvesMayBeEmpty);
            WaveRecord wave = WaveRecord.ReadFrom(cursor, halvesMayBeEmpty);
            int[] picks = NoPicks;
            TimedOrder[] orders = NoOrders;

            if (timed)
            {
                (picks, orders) = ReadPicksAndOrders(cursor);
            }

            cursor.ExpectEnd("stored round");

            CrossCheck(cursor, header, ghost.Header, "defense");
            CrossCheck(cursor, header, wave.Header, "wave");

            return new RoundRecord(header, stage, ghost, wave, picks, orders);
        }

        private static (int[] Picks, TimedOrder[] Orders) ReadPicksAndOrders(ByteCursor cursor)
        {
            var picks = new int[cursor.U16("the pick count")];

            for (int index = 0; index < picks.Length; index++)
            {
                int modifier = cursor.U16("the modifier id of a pick");

                try
                {
                    RequirePick(modifier, index == 0 ? 0 : picks[index - 1]);
                }
                catch (SimulationException refused)
                {
                    throw cursor.Fault("cannot be read. " + refused.Message);
                }

                picks[index] = modifier;
            }

            var orders = new TimedOrder[cursor.U16("the order count")];

            for (int index = 0; index < orders.Length; index++)
            {
                int orderId = cursor.U16("the order id of an order");
                int column = cursor.I16("the column of an order");
                int row = cursor.I16("the row of an order");
                long tick = cursor.U32("the tick of an order");

                if (tick > TimedOrder.LatestTick || (index > 0 && tick < orders[index - 1].Tick))
                {
                    throw cursor.Fault(
                        "gives an order on tick "
                        + tick.ToString(CultureInfo.InvariantCulture)
                        + ", past the last a run can count to or before the order stored above it.");
                }

                try
                {
                    orders[index] = TimedOrder.Of(orderId, column, row, (int)tick);
                }
                catch (SimulationException refused)
                {
                    throw cursor.Fault("cannot be read. " + refused.Message);
                }
            }

            return (picks, orders);
        }

        private static void RequirePick(int modifier, int previous)
        {
            if (modifier < 1 || modifier > WaveSlot.Largest || modifier <= previous)
            {
                throw new SimulationException(
                    "A stored round holds modifier id "
                    + modifier.ToString(CultureInfo.InvariantCulture)
                    + " after "
                    + previous.ToString(CultureInfo.InvariantCulture)
                    + ". The picks in force are a set of u16 ids counted from one, stored ascending so one set "
                    + "has one spelling.");
            }
        }

        /// <summary>
        /// The record and both halves inside it name one ruleset, or the record
        /// is refused. Format versions are deliberately not compared: they are
        /// counted per record kind, so a stored round at version 0 holding a
        /// defense at version 1 is ordinary rather than suspicious.
        /// </summary>
        private static void CrossCheck(ByteCursor cursor, RecordHeader outer, RecordHeader inner, string what)
        {
            if (outer.SimVersion != inner.SimVersion)
            {
                throw cursor.Fault(
                    "is stamped simulation version "
                    + outer.SimVersion.ToString(CultureInfo.InvariantCulture)
                    + " and the "
                    + what
                    + " inside it is stamped "
                    + inner.SimVersion.ToString(CultureInfo.InvariantCulture)
                    + ". A stored round that contradicts its own contents is refused outright: this is "
                    + "not a record from an older ruleset, it is a record assembled from two of them.");
            }

            if (outer.ContentHash != inner.ContentHash)
            {
                throw cursor.Fault(
                    "is stamped content "
                    + outer.ContentHash.ToString()
                    + " and the "
                    + what
                    + " inside it is stamped "
                    + inner.ContentHash.ToString()
                    + ". A wave from one roster stapled to a wall from another is an opponent nobody "
                    + "played, and it is refused here rather than at the draw that would meet it.");
            }
        }

        /// <summary>A stage a run could have reached, refused if it is not one.</summary>
        private static void RequireStage(int stage)
        {
            if (stage >= FirstStage && stage <= DeepestStage)
            {
                return;
            }

            throw new SimulationException(
                "A round was recorded at stage "
                + stage.ToString(CultureInfo.InvariantCulture)
                + ". A run counts its rounds from one and the record stores the stage as a u16, so a "
                + "round outside "
                + FirstStage.ToString(CultureInfo.InvariantCulture)
                + " to "
                + DeepestStage.ToString(CultureInfo.InvariantCulture)
                + " is a stage no run reached rather than a deep one.");
        }
    }
}
