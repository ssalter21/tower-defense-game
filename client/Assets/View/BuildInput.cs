using System;
using System.Collections.Generic;
using Sim;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace View
{
    [DisallowMultipleComponent]
    public sealed class BuildInput : MonoBehaviour
    {
        private static readonly Vector2Int None = new Vector2Int(-1, -1);

        private ComposedRound _round;

        private HexWheel _wheel;

        private BuildBoard _board;

        private WaveBar _wave;

        private Camera _camera;

        private UIDocument _otherChrome;

        private Vector2Int _lit = None;

        private bool _opens;

        private UnitType _openedAgainst;

        public HexWheel Wheel => _wheel;

        public BonusHover Bonus { get; private set; }

        public RangeHover Range { get; private set; }

        public OrderPins Orders { get; private set; }

        public static BuildInput Build(
            Transform parent,
            ComposedRound round,
            HexWheel wheel,
            BuildBoard board,
            WaveBar wave,
            Camera camera,
            UIDocument otherChrome)
        {
            if (parent == null) throw new ArgumentNullException(nameof(parent));
            if (round == null) throw new ArgumentNullException(nameof(round));
            if (wheel == null) throw new ArgumentNullException(nameof(wheel));
            if (board == null) throw new ArgumentNullException(nameof(board));
            if (wave == null) throw new ArgumentNullException(nameof(wave));

            var host = new GameObject("BuildInput");
            host.transform.SetParent(parent, worldPositionStays: false);

            var input = host.AddComponent<BuildInput>();

            input._round = round;
            input._wheel = wheel;
            input._board = board;
            input._wave = wave;
            input._camera = camera;
            input._otherChrome = otherChrome;
            input.Bonus = BonusHover.Build(host.transform, camera, round.Map, round.Rules);
            input.Range = RangeHover.Build(
                host.transform,
                camera,
                round.Map,
                round.Rules,
                round.StandingOn,
                round.LastRoundAt,
                (column, row) => FusionWords.Of(round.Ladder, round.TypeOf, round.StandingOn(column, row)));

            input.Orders = OrderPins.Build(host.transform, camera, round);

            wheel.Keep(otherChrome == null ? 0f : RunHeader.BarHeight, WaveBar.BarHeight);
            wave.Changed += input.Redraw;

            return input;
        }

        public void Point(Vector2 screenPoint)
        {
            if (_round.Aiming != null)
            {
                Aim(screenPoint);

                return;
            }

            if (_wheel.IsOpen)
            {
                Bonus.Hide();
                Range.Hide();
                _wheel.Hover(_wheel.WedgeAt(screenPoint));
                _board.Lit(_wheel.Column, _wheel.Row);

                return;
            }

            if (IsOverChrome(screenPoint) || !TryPick(screenPoint, out int column, out int row))
            {
                _lit = None;
                _board.Unlit();
                Bonus.Hide();
                Range.Hide();
                _round.PointNowhere();

                return;
            }

            _round.Point(column, row);
            Bonus.Show(column, row);
            Range.Show(column, row);

            var cell = new Vector2Int(column, row);

            if (cell != _lit)
            {
                _lit = cell;
                _opens = HexWheelChoices.Opens(_round, column, row);
            }

            if (!_opens)
            {
                _board.Unlit();

                return;
            }

            _board.Lit(column, row);
        }

        public bool Click(Vector2 screenPoint)
        {
            if (_round.Aiming != null)
            {
                return !IsOverChrome(screenPoint)
                    && HexPicking.TryPick(_camera, screenPoint, _round.Map, out int aimedColumn, out int aimedRow)
                    && PlaceOrder(aimedColumn, aimedRow);
            }

            if (_wheel.IsOpen)
            {
                int wedge = _wheel.WedgeAt(screenPoint);

                if (wedge >= 0)
                {
                    return Choose(wedge);
                }

                Dismiss();

                return false;
            }

            if (IsOverChrome(screenPoint))
            {
                return false;
            }

            _wave.Close();

            if (!TryPick(screenPoint, out int column, out int row))
            {
                return false;
            }

            Open(column, row);

            return false;
        }

        public bool Open(int column, int row)
        {
            IReadOnlyList<HexWheelWedge> wedges = HexWheelChoices.At(_round, column, row);

            if (wedges.Count == 0)
            {
                _wheel.Close();

                return false;
            }

            Bonus.Hide();
            Range.Hide();
            _wave.Close();
            _wheel.Open(column, row, wedges);
            _openedAgainst = _round.Against;
            _board.Lit(column, row);

            return true;
        }

        public bool FollowAgainst()
        {
            if (!_wheel.IsOpen || ReferenceEquals(_round.Against, _openedAgainst))
            {
                return false;
            }

            _openedAgainst = _round.Against;
            _wheel.Refresh(HexWheelChoices.At(_round, _wheel.Column, _wheel.Row));

            return true;
        }

        public bool Choose(int index)
        {
            if (!_wheel.IsOpen || index < 0 || index >= _wheel.Wedges.Count)
            {
                return false;
            }

            HexWheelWedge wedge = _wheel.Wedges[index];

            if (!wedge.Takeable)
            {
                if (wedge.Refused)
                {
                    _round.Refuse();
                }

                return false;
            }

            ActionKind kind = wedge.Merges ? ActionKind.Merge
                : wedge.Sells ? ActionKind.Sell
                : _round.StandingOn(_wheel.Column, _wheel.Row) is null ? ActionKind.Place
                : ActionKind.Upgrade;

            _round.Do(
                wedge.Merges
                    ? BuildAction.Merge(wedge.Type.Id, _wheel.Column, _wheel.Row, wedge.PartnerColumn, wedge.PartnerRow)
                    : BuildAction.Of(kind, wedge.Type.Id, _wheel.Column, _wheel.Row));
            SoundDirector.Play(wedge.Capstone ? Sound.Capstone : kind == ActionKind.Place ? Sound.PlaceTower : Sound.Upgrade);
            _wheel.Close();
            Redraw();

            return true;
        }

        public bool Shortcut(int index) => index < HexWheel.ShortcutCount && Choose(index);

        public bool PlaceOrder(int column, int row)
        {
            if (_round.Aiming == null)
            {
                return false;
            }

            bool placed = _round.PlaceAimed(column, row) >= 0;

            SoundDirector.Play(placed ? Sound.PlaceTower : Sound.Refusal);
            Orders.HideAim();
            Orders.Follow();

            return placed;
        }

        private void Aim(Vector2 screenPoint)
        {
            if (_wheel.IsOpen)
            {
                _wheel.Close();
            }

            Bonus.Hide();
            Range.Hide();

            if (IsOverChrome(screenPoint) || !HexPicking.TryPick(_camera, screenPoint, _round.Map, out int column, out int row))
            {
                _round.PointNowhere();
                Orders.HideAim();
                _board.Unlit();

                return;
            }

            _round.Point(column, row);
            Orders.ShowAim(column, row);
            _board.Lit(column, row);
        }

        public bool Dismiss()
        {
            if (_round.Aiming != null)
            {
                _round.StopAiming();
                Orders.HideAim();

                return true;
            }

            if (!_wheel.IsOpen)
            {
                return false;
            }

            _wheel.Close();
            _lit = None;
            _board.Unlit();

            return true;
        }

        public bool TryPick(Vector2 screenPoint, out int column, out int row) =>
            Range.TryPickTower(screenPoint, out column, out row)
            || HexPicking.TryPick(_camera, screenPoint, _round.Map, out column, out row);

        private void Update()
        {
            FollowAgainst();

            Mouse mouse = Mouse.current;

            if (mouse != null)
            {
                Vector2 pointer = mouse.position.ReadValue();

                Point(pointer);

                if (mouse.leftButton.wasPressedThisFrame)
                {
                    Click(pointer);
                }

                if (mouse.rightButton.wasPressedThisFrame)
                {
                    Dismiss();
                }
            }

            Keyboard keyboard = Keyboard.current;

            if (keyboard == null)
            {
                return;
            }

            for (int index = 0; index < HexWheel.ShortcutCount; index++)
            {
                if (keyboard[Key.Digit1 + index].wasPressedThisFrame)
                {
                    Shortcut(index);
                }
            }
        }

        private void OnDisable()
        {
            if (Bonus != null)
            {
                Bonus.Hide();
            }

            if (Range != null)
            {
                Range.Hide();
            }

            if (_wheel != null)
            {
                _wheel.Close();
            }
        }

        private void OnDestroy()
        {
            if (_wave != null)
            {
                _wave.Changed -= Redraw;
            }
        }

        private void Redraw()
        {
            _lit = None;

            _wheel.Close();
            _wave.Close();
            _board.Follow();
        }

        private bool IsOverChrome(Vector2 screenPoint) =>
            _wave.Covers(screenPoint)
            || RuntimePanel.Covers(_otherChrome, screenPoint);
    }
}
