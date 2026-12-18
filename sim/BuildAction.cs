using System;
using System.Globalization;

namespace Sim
{
    /// <summary>Which of the three things a defensive action does to the board.</summary>
    /// <remarks>
    /// Place and upgrade are separate rather than one instruction the board
    /// disambiguates by whether the cell is occupied, because each names the
    /// other's mistake: a <c>place</c> on a taken cell and an <c>upgrade</c> on
    /// an empty one are both refusals, and a single verb would silently do
    /// whichever the board happened to be in a position for. A <c>sell</c>
    /// names the type it expects to find for the same reason.
    /// </remarks>
    public enum ActionKind
    {
        /// <summary>Stand a new thing on an empty cell. It takes the next placement ordinal.</summary>
        Place = 0,

        /// <summary>Change the type of the placement already standing on a cell, keeping its identity.</summary>
        Upgrade = 1,

        Sell = 2,

        Merge = 3,
    }

    /// <summary>
    /// One instruction of a build phase that changes the board: which of the three
    /// things it does, the type it names, and the cell it names.
    /// </summary>
    /// <remarks>
    /// <para>
    /// <b>An action is not a placement.</b> An action is the instruction and a
    /// <see cref="Placement"/> is what it creates or changes -- an action has no
    /// identity, survives nothing and is the same value however many times it is
    /// written. See <c>docs/adr/0048-a-board-is-not-a-layout.md</c>.
    /// </para>
    /// <para>
    /// <b>Actions have no canonical order and must not get one.</b> Their order
    /// is meaning: a phase may upgrade what it has just placed, the placement
    /// ordinals fall out of the sequence, and the same two actions written the
    /// other way round are a different run rather than a different spelling of
    /// one. The wave slots beside them used to be exactly the opposite and
    /// ascended strictly by type id; since #191 a slot's position is its release
    /// order, so both halves of a build phase are read the same way and for the
    /// same reason.
    /// </para>
    /// <para>
    /// <b>A type id and not a type.</b> Nothing here holds a
    /// <see cref="UnitTypeTable"/>, so what an id names, whether that row is a
    /// tower, whether the run has unlocked it and whether the purse can afford
    /// it are all questions for whatever applies the action.
    /// </para>
    /// <para>
    /// <b>The cell is a column and a row</b>, spelled the way
    /// <c>content/map.txt</c> is written and <c>content/defense.txt</c> names
    /// one, so that a person can count characters in the map to compose an
    /// action. The conversion to axial happens where the cell meets the map --
    /// <see cref="Footing"/> and <see cref="Placement"/> -- through the one
    /// canonical <see cref="Hex.FromOddRowOffset"/>, and not here, because a
    /// coordinate that is off the map is a question an action may ask and only a
    /// map can answer.
    /// </para>
    /// <para>
    /// <c>default</c> is a place of type id 0, which <see cref="Of"/> refuses.
    /// Nothing produces one -- <see cref="Of"/> is the only way to get an action
    /// -- and a value nobody built naming a type nothing defines is the safe
    /// direction for it to be wrong in.
    /// </para>
    /// </remarks>
    public readonly struct BuildAction : IEquatable<BuildAction>
    {
        /// <summary>
        /// The range a column or a row may fall in. Signed 16-bit, because a
        /// record stores a cell as an axial pair of those, and negative because
        /// a coordinate off the edge of the grid is a thing a person can write
        /// and the map is what refuses it.
        /// </summary>
        public const int LeastCoordinate = -32768;

        /// <summary>The other end of that range.</summary>
        public const int GreatestCoordinate = 32767;

        /// <summary>
        /// The largest type id an action may name. Unsigned 16-bit, which is
        /// what every format that stores a type id stores one as.
        /// </summary>
        public const int GreatestTypeId = 65535;

        private BuildAction(ActionKind kind, int typeId, int column, int row, int otherColumn, int otherRow)
        {
            Kind = kind;
            TypeId = typeId;
            Column = column;
            Row = row;
            OtherColumn = otherColumn;
            OtherRow = otherRow;
        }

        /// <summary>Whether this stands something new, changes what stands or takes it away.</summary>
        public ActionKind Kind { get; }

        /// <summary>Which row of the unit table it names.</summary>
        public int TypeId { get; }

        /// <summary>The column of the cell. Offset coordinates, as the map grid is written.</summary>
        public int Column { get; }

        /// <summary>The row of the cell.</summary>
        public int Row { get; }

        public int OtherColumn { get; }

        public int OtherRow { get; }

        /// <summary>One action, of a kind, on a type, at a cell.</summary>
        public static BuildAction Of(ActionKind kind, int typeId, int column, int row)
        {
            if (kind == ActionKind.Merge)
            {
                throw new SimulationException(
                    "A build action of kind merge was made with one cell. A merge names the two cells it joins, "
                    + "so it is made by BuildAction.Merge and never by naming the kind beside a single cell.");
            }

            if (kind != ActionKind.Place && kind != ActionKind.Upgrade && kind != ActionKind.Sell)
            {
                throw new SimulationException(
                    "A build action is of kind "
                    + ((int)kind).ToString(CultureInfo.InvariantCulture)
                    + ", and the kinds there are are "
                    + ((int)ActionKind.Place).ToString(CultureInfo.InvariantCulture)
                    + ", "
                    + ((int)ActionKind.Upgrade).ToString(CultureInfo.InvariantCulture)
                    + ", "
                    + ((int)ActionKind.Sell).ToString(CultureInfo.InvariantCulture)
                    + " and "
                    + ((int)ActionKind.Merge).ToString(CultureInfo.InvariantCulture)
                    + ". A kind nothing declares is an instruction no board has a branch for.");
            }

            RequireTypeAndCell(typeId, column, row);

            return new BuildAction(kind, typeId, column, row, 0, 0);
        }

        public static BuildAction Merge(int resultTypeId, int column, int row, int otherColumn, int otherRow)
        {
            RequireTypeAndCell(resultTypeId, column, row);
            RequireTypeAndCell(resultTypeId, otherColumn, otherRow);

            return new BuildAction(ActionKind.Merge, resultTypeId, column, row, otherColumn, otherRow);
        }

        private static void RequireTypeAndCell(int typeId, int column, int row)
        {
            if (typeId < 1 || typeId > GreatestTypeId)
            {
                throw new SimulationException(
                    "A build action names type id "
                    + typeId.ToString(CultureInfo.InvariantCulture)
                    + ". An action names one row of the unit table, and every row is identified from one.");
            }

            if (column < LeastCoordinate
                || column > GreatestCoordinate
                || row < LeastCoordinate
                || row > GreatestCoordinate)
            {
                throw new SimulationException(
                    "A build action names column "
                    + column.ToString(CultureInfo.InvariantCulture)
                    + ", row "
                    + row.ToString(CultureInfo.InvariantCulture)
                    + ". A cell is two signed 16-bit coordinates, because that is what a record stores one "
                    + "as, so a cell outside that could be decided and never written down.");
            }
        }

        public static bool operator ==(BuildAction a, BuildAction b) => a.Equals(b);

        public static bool operator !=(BuildAction a, BuildAction b) => !a.Equals(b);

        public bool Equals(BuildAction other) =>
            Kind == other.Kind
            && TypeId == other.TypeId
            && Column == other.Column
            && Row == other.Row
            && OtherColumn == other.OtherColumn
            && OtherRow == other.OtherRow;

        public override bool Equals(object? obj) => obj is BuildAction other && Equals(other);

        public override int GetHashCode() =>
            (((((int)Kind * 31 ^ TypeId) * 31 ^ Column) * 31 ^ Row) * 31 ^ OtherColumn) * 31 ^ OtherRow;

        public override string ToString() =>
            (Kind == ActionKind.Place
                ? "place "
                : Kind == ActionKind.Upgrade ? "upgrade " : Kind == ActionKind.Sell ? "sell " : "merge into ")
            + "type "
            + TypeId.ToString(CultureInfo.InvariantCulture)
            + " at column "
            + Column.ToString(CultureInfo.InvariantCulture)
            + ", row "
            + Row.ToString(CultureInfo.InvariantCulture)
            + (Kind == ActionKind.Merge
                ? " with column "
                    + OtherColumn.ToString(CultureInfo.InvariantCulture)
                    + ", row "
                    + OtherRow.ToString(CultureInfo.InvariantCulture)
                : string.Empty);
    }
}
