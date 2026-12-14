using System;
using System.Collections.Generic;
using System.Globalization;
using Sim;

namespace View
{
    public enum LobbyStep
    {
        Idle = 0,

        Writing = 1,

        Waiting = 2,

        Settling = 3,

        Ready = 4,

        Stopped = 5,
    }

    public sealed class LobbySession
    {
        public const string CannotWrite = "Your round couldn't be saved to the lobby folder yet. Trying again.";

        public const string FolderGone = "The lobby folder can't be found. Still looking.";

        public const string StillCopying = "A round in the folder can't be read yet. It may still be copying.";

        public const string WentWrong = "Something went wrong in the lobby: ";

        private readonly List<string> _done = new List<string>();

        private BuildPhase _phase;

        private LobbyRound _round;

        public LobbySession(Lobby lobby, LobbyDirectory folder)
        {
            Lobby = lobby ?? throw new ArgumentNullException(nameof(lobby));
            Folder = folder ?? throw new ArgumentNullException(nameof(folder));
        }

        public Lobby Lobby { get; }

        public LobbyDirectory Folder { get; }

        public LobbyStep Step { get; private set; }

        public int Stage => Lobby.Stage;

        public LobbyBarrier Barrier { get; private set; }

        public bool FolderFound { get; private set; } = true;

        public string Problem { get; private set; }

        public IReadOnlyList<string> Done => _done;

        public BuildPhase Phase => _phase;

        public static string Taken(string identity, int stage) =>
            "A different round is already saved as \"" + identity + "\" for wave "
            + stage.ToString(CultureInfo.InvariantCulture)
            + ". Someone else may be using this name, or it is left from an earlier game. "
            + "Pick another name in Settings, or empty the lobby folder.";

        public void Commit(BuildPhase phase)
        {
            if (phase == null) throw new ArgumentNullException(nameof(phase));

            if (Step != LobbyStep.Idle)
            {
                throw new InvalidOperationException(
                    "A lobby round was committed while the last one is still " + Step + ".");
            }

            _phase = phase;
            Barrier = null;
            _done.Clear();

            Guarded(() =>
            {
                _round = Lobby.Round(phase);

                if (!_round.IsStorable)
                {
                    Stop(_round.Refusal);

                    return;
                }

                Step = LobbyStep.Writing;
                TryWrite();
            });
        }

        public void Take(LobbyReading reading)
        {
            if (reading == null) throw new ArgumentNullException(nameof(reading));

            if (reading.Stage != Stage || (Step != LobbyStep.Writing && Step != LobbyStep.Waiting))
            {
                return;
            }

            Guarded(() =>
            {
                FolderFound = reading.FolderFound;

                if (Step == LobbyStep.Writing)
                {
                    TryWrite();

                    if (Step != LobbyStep.Waiting)
                    {
                        return;
                    }
                }

                if (!reading.FolderFound)
                {
                    Problem = FolderGone;

                    return;
                }

                _done.Clear();
                _done.AddRange(reading.FiledAt(Stage));

                LobbyBarrier barrier = Lobby.Barrier(reading.Files);

                Barrier = barrier;
                Problem = barrier.NotYetReadable.Count > 0 ? StillCopying : null;

                if (barrier.IsClear)
                {
                    Step = Lobby.IsSettled ? LobbyStep.Ready : LobbyStep.Settling;
                }
            });
        }

        public bool Settle(int ticks)
        {
            if (Step != LobbyStep.Settling)
            {
                return Step == LobbyStep.Ready;
            }

            Guarded(() =>
            {
                if (Lobby.Settle(ticks))
                {
                    Step = LobbyStep.Ready;
                }
            });

            return Step == LobbyStep.Ready;
        }

        public RoundReport Advance()
        {
            if (Step != LobbyStep.Ready)
            {
                throw new InvalidOperationException(
                    "A lobby round was resolved while it is " + Step + ", before the barrier cleared and the "
                    + "matches were played.");
            }

            RoundReport report = Lobby.Advance(_phase);

            Step = LobbyStep.Idle;
            Problem = null;
            _round = null;

            return report;
        }

        public void Fail(Exception fault) => Stop(WentWrong + fault.Message);

        private void TryWrite()
        {
            try
            {
                LobbyWrite written = Folder.Write(_round);

                if (written == LobbyWrite.Taken)
                {
                    Stop(Taken(Lobby.Me, _round.Stage));

                    return;
                }

                Problem = null;
                Step = LobbyStep.Waiting;
            }
            catch (Exception unwritable) when (unwritable is System.IO.IOException
                || unwritable is UnauthorizedAccessException
                || unwritable is ArgumentException
                || unwritable is NotSupportedException)
            {
                Problem = CannotWrite;
            }
        }

        private void Guarded(Action step)
        {
            try
            {
                step();
            }
            catch (Exception fault) when (!(fault is OutOfMemoryException))
            {
                Fail(fault);
            }
        }

        private void Stop(string why)
        {
            Problem = why;
            Step = LobbyStep.Stopped;
        }
    }
}
