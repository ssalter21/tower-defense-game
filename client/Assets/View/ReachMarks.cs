using System;
using System.Collections.Generic;
using System.Globalization;
using Sim;
using UnityEngine;
using UnityEngine.UIElements;

namespace View
{
    public sealed class ReachMarks
    {
        private const float ReachFill = 0.14f;

        private const float RouteReachFill = 0.42f;

        private const float HiddenFill = 0.5f;

        private const float PipRadius = 7f;

        private const float PipRing = 2.5f;

        private static int[] _edgeOfDirection;

        private readonly HexMap _map;

        private readonly HashSet<Hex> _route = new HashSet<Hex>();

        private readonly List<Hex> _reach = new List<Hex>();

        private readonly HashSet<Hex> _reached = new HashSet<Hex>();

        private readonly List<Vector2[]> _reachCorners = new List<Vector2[]>();

        private readonly List<Hex> _hidden = new List<Hex>();

        private readonly List<Vector2[]> _hiddenCorners = new List<Vector2[]>();

        private readonly List<Vector2> _coveredPips = new List<Vector2>();

        private readonly List<Vector2> _hiddenPips = new List<Vector2>();

        public ReachMarks(HexMap map)
        {
            _map = map ?? throw new ArgumentNullException(nameof(map));

            foreach (Hex step in map.Route)
            {
                _route.Add(step);
            }
        }

        public Color Tint { get; set; } = ChromeTheme.Palette.Mine;

        public bool Picked { get; private set; }

        public Color EdgeTint => Picked ? ChromeTheme.Palette.Pick : Tint;

        public IReadOnlyList<Hex> Covered => _reach;

        public IReadOnlyList<Hex> Hidden => _hidden;

        public int CoveredRoadPips => _coveredPips.Count;

        public int HiddenRoadPips => _hiddenPips.Count;

        public void Clear()
        {
            _reach.Clear();
            _reached.Clear();
            _reachCorners.Clear();
            _hidden.Clear();
            _hiddenCorners.Clear();
            _coveredPips.Clear();
            _hiddenPips.Clear();
            Picked = false;
        }

        public void Find(UnitType type, Ruleset rules, int towerColumn, int towerRow)
        {
            Clear();

            if (type is null || type.RangeMilliHex <= 0)
            {
                return;
            }

            Picked = PickedRows.Was(type, row => row.RangeMilliHex.ToString(CultureInfo.InvariantCulture)).Length > 0;
            Hex from = Hex.FromOddRowOffset(towerColumn, towerRow);
            int range = SightedReach.RangeOf(_map, rules, type, towerColumn, towerRow);

            for (int row = 0; row < _map.Height; row++)
            {
                for (int column = 0; column < _map.Width; column++)
                {
                    Hex cell = Hex.FromOddRowOffset(column, row);

                    if (!SightedReach.InRange(_map, from, range, cell))
                    {
                        continue;
                    }

                    if (Sight.Clear(_map, from, cell))
                    {
                        _reach.Add(cell);
                        _reached.Add(cell);
                    }
                    else if (_route.Contains(cell))
                    {
                        _hidden.Add(cell);
                    }
                }
            }
        }

        public void FindArea(int column, int row, int radiusMilliHex)
        {
            Clear();

            if (!_map.IsOnTheGrid(column, row))
            {
                return;
            }

            Hex centre = Hex.FromOddRowOffset(column, row);
            int level = _map.LevelAt(centre);

            for (int cellRow = 0; cellRow < _map.Height; cellRow++)
            {
                for (int cellColumn = 0; cellColumn < _map.Width; cellColumn++)
                {
                    Hex cell = Hex.FromOddRowOffset(cellColumn, cellRow);

                    if (cell == centre || Reach.Encloses(centre, level, radiusMilliHex, cell, _map.LevelAt(cell)))
                    {
                        _reach.Add(cell);
                        _reached.Add(cell);
                    }
                }
            }
        }

        public void Project(Func<Vector3, Vector2> toPanel)
        {
            _reachCorners.Clear();
            _hiddenCorners.Clear();
            _coveredPips.Clear();
            _hiddenPips.Clear();

            foreach (Hex cell in _reach)
            {
                _reachCorners.Add(CornersOf(cell, toPanel));

                if (_route.Contains(cell))
                {
                    _coveredPips.Add(toPanel(HexGeometry.ToWorld(cell, _map.LevelAt(cell))));
                }
            }

            foreach (Hex cell in _hidden)
            {
                _hiddenCorners.Add(CornersOf(cell, toPanel));
                _hiddenPips.Add(toPanel(HexGeometry.ToWorld(cell, _map.LevelAt(cell))));
            }
        }

        public void DrawFill(Painter2D painter)
        {
            painter.fillColor = ChromeTheme.Fade(ChromeTheme.Palette.InkSolid, HiddenFill);

            foreach (Vector2[] corners in _hiddenCorners)
            {
                Outline(painter, corners);
                painter.Fill();
            }

            for (int index = 0; index < _reach.Count; index++)
            {
                painter.fillColor = ChromeTheme.Fade(Tint, _route.Contains(_reach[index]) ? RouteReachFill : ReachFill);
                Outline(painter, _reachCorners[index]);
                painter.Fill();
            }
        }

        public void DrawEdge(Painter2D painter, float strength)
        {
            if (_reach.Count == 0)
            {
                return;
            }

            int[] edges = EdgeOfDirection();

            for (int pass = 0; pass < 2; pass++)
            {
                Color line = pass == 0 ? ChromeTheme.Palette.InkSolid : EdgeTint;
                painter.strokeColor = ChromeTheme.Fade(line, strength);
                painter.lineWidth = pass == 0 ? 5f : 2.5f;
                painter.lineCap = LineCap.Round;
                painter.BeginPath();

                for (int index = 0; index < _reach.Count; index++)
                {
                    Vector2[] corners = _reachCorners[index];

                    for (int direction = 0; direction < Hex.DirectionCount; direction++)
                    {
                        if (_reached.Contains(_reach[index].Neighbour(direction)))
                        {
                            continue;
                        }

                        int corner = edges[direction];
                        painter.MoveTo(corners[corner]);
                        painter.LineTo(corners[(corner + 1) % 6]);
                    }
                }

                painter.Stroke();
            }
        }

        public void DrawPips(Painter2D painter)
        {
            foreach (Vector2 pip in _coveredPips)
            {
                painter.fillColor = Tint;
                Circle(painter, pip, PipRadius);
                painter.Fill();

                painter.strokeColor = ChromeTheme.Palette.InkSolid;
                painter.lineWidth = PipRing;
                Circle(painter, pip, PipRadius);
                painter.Stroke();
            }

            foreach (Vector2 pip in _hiddenPips)
            {
                painter.fillColor = ChromeTheme.Palette.InkSolid;
                Circle(painter, pip, PipRadius + PipRing);
                painter.Fill();

                painter.strokeColor = ChromeTheme.Palette.Danger;
                painter.lineWidth = PipRing;
                painter.lineCap = LineCap.Round;
                Circle(painter, pip, PipRadius);
                painter.Stroke();

                Vector2 slash = new Vector2(PipRadius, -PipRadius) * 0.7071f;
                painter.BeginPath();
                painter.MoveTo(pip - slash);
                painter.LineTo(pip + slash);
                painter.Stroke();
            }
        }

        private Vector2[] CornersOf(Hex cell, Func<Vector3, Vector2> toPanel)
        {
            Vector3 middle = HexGeometry.ToWorld(cell, _map.LevelAt(cell));
            var corners = new Vector2[6];

            for (int corner = 0; corner < corners.Length; corner++)
            {
                corners[corner] = toPanel(middle + HexGeometry.Corner(corner));
            }

            return corners;
        }

        private static int[] EdgeOfDirection()
        {
            if (_edgeOfDirection != null)
            {
                return _edgeOfDirection;
            }

            var edges = new int[Hex.DirectionCount];
            var origin = new Hex(0, 0);
            Vector3 middle = HexGeometry.ToWorld(origin);

            for (int direction = 0; direction < Hex.DirectionCount; direction++)
            {
                Vector3 toward = HexGeometry.ToWorld(origin.Neighbour(direction)) - middle;
                float best = float.MinValue;

                for (int corner = 0; corner < 6; corner++)
                {
                    Vector3 edge = HexGeometry.Corner(corner) + HexGeometry.Corner((corner + 1) % 6);
                    float along = (toward.x * edge.x) + (toward.z * edge.z);

                    if (along > best)
                    {
                        best = along;
                        edges[direction] = corner;
                    }
                }
            }

            _edgeOfDirection = edges;

            return edges;
        }

        private static void Outline(Painter2D painter, Vector2[] corners)
        {
            painter.BeginPath();
            painter.MoveTo(corners[0]);

            for (int corner = 1; corner < corners.Length; corner++)
            {
                painter.LineTo(corners[corner]);
            }

            painter.ClosePath();
        }

        private static void Circle(Painter2D painter, Vector2 centre, float radius)
        {
            painter.BeginPath();
            painter.Arc(centre, radius, Angle.Degrees(0f), Angle.Degrees(360f));
            painter.ClosePath();
        }
    }
}
