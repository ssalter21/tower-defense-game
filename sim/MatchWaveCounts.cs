using System.Collections.Generic;

namespace Sim
{
    public sealed partial class Match
    {
        private readonly Fix64[] _travelledByOrder;

        private readonly Fix64[] _furthestByOrder;

        private readonly int[] _endedByOrder;

        public Fix64 RouteLength => _routeLength;

        public IReadOnlyList<Fix64> TravelledByOrder => _travelledByOrder;

        public IReadOnlyList<Fix64> FurthestByOrder => _furthestByOrder;

        public IReadOnlyList<int> EndedByOrder => _endedByOrder;

        private void Ended(int orderIndex, bool raised, Fix64 distance)
        {
            if (raised)
            {
                return;
            }

            Fix64 reached = distance > _routeLength ? _routeLength : distance;

            _travelledByOrder[orderIndex] += reached;
            _endedByOrder[orderIndex]++;

            if (reached > _furthestByOrder[orderIndex])
            {
                _furthestByOrder[orderIndex] = reached;
            }
        }
    }
}
