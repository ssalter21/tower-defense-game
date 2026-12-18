using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using Sim;

namespace View
{
    public static class PickedRows
    {
        private static readonly ConditionalWeakTable<UnitType, UnitType> Bases = new ConditionalWeakTable<UnitType, UnitType>();

        public static UnitTypeTable Under(UnitTypeTable types, IReadOnlyList<int> picks)
        {
            if (types is null) throw new ArgumentNullException(nameof(types));
            if (picks is null) throw new ArgumentNullException(nameof(picks));

            UnitTypeTable under = types.Under(picks);

            if (ReferenceEquals(under, types))
            {
                return under;
            }

            for (int index = 0; index < types.Count; index++)
            {
                UnitType row = under.Types[index];

                Bases.Remove(row);
                Bases.Add(row, types.Types[index]);
            }

            return under;
        }

        public static UnitType BaseOf(UnitType row)
        {
            if (row is null)
            {
                return null;
            }

            return Bases.TryGetValue(row, out UnitType bare) ? bare : row;
        }

        public static string Was(UnitType row, Func<UnitType, string> figure)
        {
            if (row is null || figure is null)
            {
                return string.Empty;
            }

            UnitType bare = BaseOf(row);

            if (ReferenceEquals(bare, row))
            {
                return string.Empty;
            }

            string before = figure(bare);

            return before == figure(row) ? string.Empty : before;
        }
    }
}
