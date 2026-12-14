using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace Sim
{
    public enum LobbyWrite
    {
        Write = 0,

        AlreadyThere = 1,

        Taken = 2,
    }

    public sealed class LobbyRound
    {
        private readonly StorableRound _round;

        internal LobbyRound(string player, int stage, StorableRound round)
        {
            Player = player;
            Stage = stage;
            FileName = LobbyNaming.FileName(player, stage);
            _round = round;
        }

        public string Player { get; }

        public int Stage { get; }

        public string FileName { get; }

        public byte[] Bytes => _round.Bytes;

        public bool IsStorable => _round.IsStorable;

        public string? Refusal => _round.Refusal;

        public string Taken =>
            FileName
            + " is already in the lobby folder and holds a different round. Another player has the name "
            + Player
            + ", or this lobby already has a stage "
            + Stage.ToString(CultureInfo.InvariantCulture)
            + " from it; a round in the folder is never written over.";

        public LobbyWrite Against(byte[]? existing)
        {
            if (!IsStorable)
            {
                throw new SimulationException(
                    "A round that cannot be stored was offered to the lobby folder: "
                    + Refusal
                    + " Nothing is written for it, so there is nothing to compare.");
            }

            if (existing is null)
            {
                return LobbyWrite.Write;
            }

            if (existing.Length != Bytes.Length)
            {
                return LobbyWrite.Taken;
            }

            for (int index = 0; index < existing.Length; index++)
            {
                if (existing[index] != Bytes[index])
                {
                    return LobbyWrite.Taken;
                }
            }

            return LobbyWrite.AlreadyThere;
        }
    }

    public sealed class LobbyBarrier
    {
        private static readonly string[] Nobody = new string[0];

        private readonly string[] _waitingFor;

        private readonly string[] _notYetReadable;

        private LobbyBarrier(
            int stage,
            LobbyField? field,
            string[] waitingFor,
            int morePlayersNeeded,
            string[] notYetReadable)
        {
            Stage = stage;
            Field = field;
            _waitingFor = waitingFor;
            MorePlayersNeeded = morePlayersNeeded;
            _notYetReadable = notYetReadable;
        }

        public int Stage { get; }

        public bool IsClear => Field is object;

        public LobbyField? Field { get; }

        public IReadOnlyList<string> WaitingFor => _waitingFor;

        public int MorePlayersNeeded { get; }

        public IReadOnlyList<string> NotYetReadable => _notYetReadable;

        public override string ToString()
        {
            var line = new StringBuilder()
                .Append("stage ")
                .Append(Stage.ToString(CultureInfo.InvariantCulture))
                .Append(": ");

            if (Field is LobbyField field)
            {
                line.Append("clear, against ").Append(field.Size.ToString(CultureInfo.InvariantCulture));

                for (int index = 0; index < field.Size; index++)
                {
                    line.Append(index == 0 ? " (" : ", ").Append(field.Others[index].Player);
                }

                return line.Append(field.Size == 0 ? string.Empty : ")").ToString();
            }

            line.Append("waiting");

            if (_waitingFor.Length > 0)
            {
                line.Append(" for ").Append(string.Join(", ", _waitingFor));
            }

            if (MorePlayersNeeded > 0)
            {
                line
                    .Append(_waitingFor.Length > 0 ? " and " : " for ")
                    .Append(MorePlayersNeeded.ToString(CultureInfo.InvariantCulture))
                    .Append(" more to join");
            }

            return line.ToString();
        }

        internal static LobbyBarrier Clear(LobbyField field) =>
            new LobbyBarrier(field.Stage, field, Nobody, 0, Nobody);

        internal static LobbyBarrier Waiting(
            int stage,
            List<string> waitingFor,
            int morePlayersNeeded,
            List<string> notYetReadable) =>
            new LobbyBarrier(stage, null, waitingFor.ToArray(), morePlayersNeeded, notYetReadable.ToArray());
    }
}
