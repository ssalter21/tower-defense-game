using System;
using System.Collections.Generic;
using System.Globalization;

namespace Sim
{
    /// <summary>
    /// One player's round: the defense that stands, and the wave that is sent.
    /// </summary>
    /// <remarks>
    /// <para>
    /// <b>One type for both sides of a pairing.</b> This is what a build phase
    /// decided, and it is also what enters somebody else's field a round later,
    /// so a run's own rounds go into a <see cref="FieldPool"/> with nothing
    /// converted between the two. Nothing here says which of the two roles a
    /// given pair is playing, because nothing has to.
    /// </para>
    /// <para>
    /// The defense and the wave arrive already checked against a unit type
    /// table, exactly as a match's do, so nothing downstream re-resolves an id
    /// it was already told is good.
    /// </para>
    /// </remarks>
    public sealed class RoundOrders
    {
        private static readonly int[] NoPicks = new int[0];

        private readonly int[] _picks;

        private RoundOrders(TowerLayout defense, WaveScript wave)
            : this(defense, wave, NoPicks, defense, wave)
        {
        }

        private RoundOrders(
            TowerLayout defense,
            WaveScript wave,
            int[] picks,
            TowerLayout fieldedDefense,
            WaveScript fieldedWave)
        {
            Defense = defense;
            Wave = wave;
            _picks = picks;
            FieldedDefense = fieldedDefense;
            FieldedWave = fieldedWave;
        }

        public IReadOnlyList<int> Picks => _picks;

        public TowerLayout FieldedDefense { get; }

        public WaveScript FieldedWave { get; }

        /// <summary>What stands against every wave the field sends this round.</summary>
        public TowerLayout Defense { get; }

        /// <summary>What is sent at every defense the field stands this round.</summary>
        public WaveScript Wave { get; }

        /// <summary>A round's orders. Both halves, because a round measures both directions.</summary>
        public static RoundOrders Of(TowerLayout defense, WaveScript wave)
        {
            if (defense is null)
            {
                throw new ArgumentNullException(nameof(defense));
            }

            if (wave is null)
            {
                throw new ArgumentNullException(nameof(wave));
            }

            return new RoundOrders(defense, wave);
        }

        public static RoundOrders Of(TowerLayout defense, WaveScript wave, IReadOnlyList<int> picks, UnitTypeTable types)
        {
            if (defense is null)
            {
                throw new ArgumentNullException(nameof(defense));
            }

            if (wave is null)
            {
                throw new ArgumentNullException(nameof(wave));
            }

            if (picks is null)
            {
                throw new ArgumentNullException(nameof(picks));
            }

            if (types is null)
            {
                throw new ArgumentNullException(nameof(types));
            }

            var kept = new int[picks.Count];

            for (int index = 0; index < kept.Length; index++)
            {
                types.Modifiers.ById(picks[index]);

                if (index > 0 && picks[index] <= kept[index - 1])
                {
                    throw new SimulationException(
                        "A round's picks in force name modifier id "
                        + picks[index].ToString(CultureInfo.InvariantCulture)
                        + " after "
                        + kept[index - 1].ToString(CultureInfo.InvariantCulture)
                        + ". The modifiers in force are a set, held in ascending order, so each is named once.");
                }

                kept[index] = picks[index];
            }

            if (kept.Length == 0)
            {
                return new RoundOrders(defense, wave);
            }

            UnitTypeTable fielded = types.Under(kept);

            return new RoundOrders(defense, wave, kept, defense.Under(fielded), wave.Under(fielded));
        }
    }
}
