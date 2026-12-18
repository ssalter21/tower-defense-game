using System;
using System.Collections.Generic;
using Sim;
using UnityEngine;

namespace View
{
    /// <summary>
    /// The match on screen: every pixel of it a pure function of an immutable
    /// snapshot pulled from the simulation.
    /// </summary>
    /// <remarks>
    /// <para>
    /// <b>The governing rule, and this class is where it is enforced rather
    /// than described: the snapshot is the only thing the view may draw game
    /// state from, and events may only trigger the purely decorative.</b>
    /// Every creep, tower and projectile on screen is placed by
    /// <see cref="Draw"/> out of <see cref="Current"/> and
    /// <see cref="Previous"/>. Nothing else in this file reads the simulation,
    /// and the event stream goes to <see cref="MatchDecorations"/> and nowhere
    /// else.
    /// </para>
    /// <para>
    /// <b>Two snapshots, matched by id.</b> The view holds the last two and
    /// nothing older. That is enough to interpolate between ticks, and — much
    /// more importantly — it is what makes a vanished entity require no
    /// handling at all: it is an id that stopped appearing, and the pool
    /// releases it by subtraction. There is no despawn message anywhere in this
    /// project, and a projectile whose target died mid-flight is not a special
    /// case in any file.
    /// </para>
    /// <para>
    /// <b>Interpolation is a pure function of three arguments</b> — the two
    /// snapshots and an alpha — so it is not a playback head. It cannot drift,
    /// it holds no accumulated position, and drawing the same alpha twice draws
    /// the same picture. <b>There is no clock in this class at all</b>: it
    /// offers <see cref="StepOneTick"/>, <see cref="ReSimulateTo"/> and
    /// <see cref="Draw"/>, and something else decides when to call them. In the
    /// running client that is <see cref="PlaybackController"/> and nothing
    /// else; the frame capture and the tests drive the same three by hand,
    /// which is the point of their being three separate calls.
    /// </para>
    /// <para>
    /// <b>Draw order is by construction, not by sorting.</b> Everything on the
    /// playfield is opaque geometry in a depth buffer, and each entity's view
    /// object is bound to its id for as long as that id keeps appearing — so
    /// two creeps overtaking swap places in the world and never swap objects.
    /// Nothing re-sorts per frame, so there is nothing to flicker.
    /// </para>
    /// </remarks>
    [DisallowMultipleComponent]
    public sealed class MatchView : MonoBehaviour
    {
        private readonly Dictionary<int, Vector3> _drawnCreepPositions = new Dictionary<int, Vector3>();

        /// <summary>
        /// Which row each of those bodies is, filled in beside the positions
        /// and cleared with them. Kept because a creep's own effect shape is a
        /// property of its row and an event carries only the entity id — the
        /// same lookup problem the position has, with the same at-most-a-tick
        /// -behind answer.
        /// </summary>
        private readonly Dictionary<int, int> _drawnCreepTypes = new Dictionary<int, int>();

        private readonly Dictionary<int, CreepSnapshot> _previousCreeps =
            new Dictionary<int, CreepSnapshot>();

        private readonly Dictionary<int, TowerSnapshot> _previousTowers =
            new Dictionary<int, TowerSnapshot>();

        private readonly Dictionary<int, ProjectileSnapshot> _previousProjectiles =
            new Dictionary<int, ProjectileSnapshot>();

        private readonly Dictionary<int, TowerView> _towers = new Dictionary<int, TowerView>();

        private EntityViewPool<CreepView> _creepPool;

        private EntityViewPool<ProjectileView> _projectilePool;

        private MatchArt _art;

        /// <summary>
        /// The look every effect on this match is drawn at.
        /// <see cref="EffectLook.Shipped"/> unless a capture handed one to
        /// <see cref="Begin"/>; see <see cref="EffectLook"/> for why one would.
        /// </summary>
        private EffectLook _look = EffectLook.Shipped;

        private RoutePath _route;

        private UnitTypeTable _types;

        private readonly Dictionary<int, UnitType> _walking = new Dictionary<int, UnitType>();

        private Ruleset _rules;

        private Material _projectileMaterial;

        /// <summary>
        /// The two segments of the bar every creep wears while something has
        /// granted it a pool. Made once here, because a material per creep is
        /// an asset instance per creep to destroy again.
        /// </summary>
        private Material _healthSegmentMaterial;

        private Material _shieldSegmentMaterial;

        private Transform _creepParent;

        private Transform _projectileParent;

        private HexMap _map;

        private TowerLayout _layout;

        private WaveScript _wave;

        private ulong _seed;

        /// <summary>The match being drawn.</summary>
        public Match Match { get; private set; }

        /// <summary>The snapshot before <see cref="Current"/>, or null on the first tick.</summary>
        public Snapshot Previous { get; private set; }

        /// <summary>The snapshot being drawn.</summary>
        public Snapshot Current { get; private set; }

        /// <summary>The corridor, in world space.</summary>
        public RoutePath Route => _route;

        /// <summary>The effects the event stream drives, and the only thing it drives.</summary>
        public MatchDecorations Decorations { get; private set; }

        public OrderMarks OrderMarks { get; private set; }

        public MatchSounds Sounds { get; } = new MatchSounds();

        /// <summary>The creep views, live and idle.</summary>
        public EntityViewPool<CreepView> Creeps => _creepPool;

        /// <summary>The projectile views, live and idle.</summary>
        public EntityViewPool<ProjectileView> Projectiles => _projectilePool;

        /// <summary>The six towers, by the id the snapshot calls them.</summary>
        public IReadOnlyDictionary<int, TowerView> Towers => _towers;

        /// <summary>True once <see cref="Begin"/> has run.</summary>
        public bool IsRunning => Match != null;

        /// <summary>
        /// The tick the match ends on, known before anybody has watched a
        /// single frame of it.
        /// </summary>
        /// <remarks>
        /// <para>
        /// Measured at <see cref="Begin"/> by resolving a throwaway match —
        /// which costs one instant-resolve, is the same call as every other
        /// scenario, and allocates nothing because nobody pulls a snapshot from
        /// it. The build gate holds that run under ten milliseconds.
        /// </para>
        /// <para>
        /// A scrub bar needs a length before the first drag. The alternatives
        /// are guessing one or growing it as the match plays, and the second is
        /// a slider whose far end moves while you are dragging towards it.
        /// </para>
        /// </remarks>
        public int FinalTick { get; private set; }

        /// <summary>
        /// True when the simulation will advance no further. The view keeps
        /// drawing the last snapshot rather than clearing, because a finished
        /// match still has a picture.
        /// </summary>
        public bool IsFinished => Match != null && Match.IsFinished;

        /// <summary>
        /// Starts drawing a match. Builds the towers, which are static for its
        /// whole length, and pulls the first snapshot.
        /// </summary>
        /// <param name="board">
        /// The board's footprint in world x and z, which is where a ground
        /// effect stops — see <see cref="MatchDecorations"/>. It is handed down
        /// from the floor that was actually built rather than worked out again
        /// from the map, because two answers to "where does the board end" is
        /// exactly the second opinion this project keeps deleting.
        /// </param>
        public void Begin(
            HexMap map,
            Ruleset rules,
            UnitTypeTable types,
            TowerLayout layout,
            WaveScript wave,
            ulong seed,
            MatchArt art,
            Rect board,
            EffectLook look = null)
        {
            if (map is null) throw new ArgumentNullException(nameof(map));
            if (rules is null) throw new ArgumentNullException(nameof(rules));
            if (layout is null) throw new ArgumentNullException(nameof(layout));
            if (wave is null) throw new ArgumentNullException(nameof(wave));

            _types = types ?? throw new ArgumentNullException(nameof(types));
            Walking(wave);
            _art = art ?? throw new ArgumentNullException(nameof(art));
            _look = look ?? EffectLook.Shipped;

            // Kept so a seek can build the match again from nothing but these.
            // A seek re-simulates, so these five are the whole of what the view
            // has to remember about a match -- there is no cache below them.
            _map = map;
            _rules = rules;
            _layout = layout;
            _wave = wave;
            _seed = seed;

            _route = RoutePath.For(map);
            _projectileMaterial = ViewMaterials.Create("Projectile", _look.ProjectileColor);
            _healthSegmentMaterial = ViewMaterials.Create("HealthSegment", _look.HealthSegmentColor);
            _shieldSegmentMaterial = ViewMaterials.Create("ShieldSegment", _look.ShieldSegmentColor);

            _creepParent = MakeGroup("Creeps");
            _projectileParent = MakeGroup("Projectiles");
            Transform towerParent = MakeGroup("Towers");

            _creepPool = new EntityViewPool<CreepView>(MakeCreepView);
            _projectilePool = new EntityViewPool<ProjectileView>(MakeProjectileView);

            BuildTowers(layout, towerParent);

            Decorations = new MatchDecorations(
                transform,
                CreepPositionOf,
                TowerMuzzleOf,
                EntityGroundOf,
                TowerSignatureOf,
                CreepSignatureOf,
                board,
                _look,
                TowerReleaseOf,
                _art.Glow,
                TowerScoreOf,
                TowerFlashOf);
            Decorations.Sounds = Sounds;
            SoundDirector.Attend(Sounds);

            // Instant-resolve, and it is the same call as everything else:
            // construct, run, and never pull a snapshot.
            FinalTick = new Match(map, rules, layout, wave, seed).Resolve().FinalTick;
            OrderMarks = new OrderMarks(transform, map, layout.Orders, FinalTick);
            Decorations.Orders = OrderMarks;

            // Starting a match and seeking to its first tick are the same
            // thing, so they are the same code. Nothing about a seek is a
            // special case of anything.
            RunFromTheBeginningTo(0);
        }

        /// <summary>
        /// Advances the simulation one tick and pulls the snapshot for it.
        /// </summary>
        /// <remarks>
        /// The pull is what makes this a watched match. A run that never calls
        /// it never builds a snapshot and never allocates one — which is the
        /// whole of what instant-resolve is, and why the headless command line
        /// is the same code path with nobody looking.
        /// </remarks>
        public void StepOneTick()
        {
            if (Match == null || Match.IsFinished)
            {
                return;
            }

            RememberPrevious(Current);
            Previous = Current;

            // Events go to the decorations and nowhere else. Nothing the
            // simulation says here changes where anything is drawn.
            Sounds.Hear(Current.Tick + 1);
            Match.Advance(1, Decorations);
            Current = Match.PullSnapshot();
            Settle();

            // Decoration ages on the tick, not on a wall clock. This is the one
            // place that cannot forget to do it, so a view driven a tick at a
            // time -- by a capture tool, or by a scrub bar -- ages its effects
            // correctly without knowing it has any.
            Decorations.AgeOneTick();
        }

        /// <summary>
        /// Draws everything, <paramref name="alpha"/> of the way from
        /// <see cref="Previous"/> to <see cref="Current"/>.
        /// </summary>
        /// <remarks>
        /// The order is creeps, then towers, then projectiles, and it is not
        /// arbitrary: a tower faces where its target is <i>now</i> and a shell
        /// falls onto where its target is <i>now</i>, so both read positions
        /// this frame's creep pass has already computed. Nothing reads a
        /// position from last frame.
        /// </remarks>
        public void Draw(float alpha)
        {
            if (Current == null)
            {
                return;
            }

            float blend = Mathf.Clamp01(alpha);

            _presence = Presence;
            Decorations.Presence = _presence;

            DrawCreeps(blend);
            DrawTowers(blend);
            DrawProjectiles(blend);
            Decorations.Pose(blend);
            OrderMarks?.Pose(Previous == null ? Current.Tick : Previous.Tick + blend);
        }

        private readonly Dictionary<int, Vector3> _settledCreepPositions = new Dictionary<int, Vector3>();

        private readonly Dictionary<int, int> _settledCreepTypes = new Dictionary<int, int>();

        private void Settle()
        {
            _settledCreepPositions.Clear();
            _settledCreepTypes.Clear();

            foreach (CreepSnapshot creep in Current.Creeps)
            {
                _settledCreepPositions[creep.Id] = _route.PointAt(
                    SimUnits.ToFloat(creep.DistanceAlongPath), SimUnits.ToFloat(creep.LateralOffset));
                _settledCreepTypes[creep.Id] = creep.TypeId;
            }
        }

        private TowerScore TowerScoreOf(int towerId) =>
            _towers.TryGetValue(towerId, out TowerView view) ? view.Score : null;

        private Func<float> _cameraDistance;

        private float _presence = 1f;

        public void PresenceFrom(Func<float> cameraDistance) => _cameraDistance = cameraDistance;

        public float Presence => _cameraDistance == null ? 1f : VfxTuning.PresenceAt(_cameraDistance());

        private readonly Dictionary<int, (int Tick, Vector3 Origin)> _shotOrigins = new Dictionary<int, (int, Vector3)>();

        public Vector3? ShotOriginOf(int towerId) =>
            Current != null && _shotOrigins.TryGetValue(towerId, out (int Tick, Vector3 Origin) shot) && shot.Tick == Current.Tick - 1
                ? shot.Origin
                : (Vector3?)null;

        private Vector3 AimOf(TowerView view, int targetId) =>
            _settledCreepPositions.TryGetValue(targetId, out Vector3 target)
                ? target
                : view.transform.position + (view.transform.forward * 4f);

        private readonly Dictionary<int, (int Tick, int Target)> _lastAims = new Dictionary<int, (int, int)>();

        private int LastAimOf(int towerId)
        {
            if (!_lastAims.TryGetValue(towerId, out (int Tick, int Target) aim))
            {
                return 0;
            }

            int since = Current.Tick - 1 - aim.Tick;

            return since >= 0 && since < VfxTuning.DecorationMemory ? aim.Target : 0;
        }

        private Vector3? TowerReleaseOf(int towerId, int targetId)
        {
            if (!_towers.TryGetValue(towerId, out TowerView view))
            {
                return null;
            }

            if (_shotOrigins.TryGetValue(towerId, out (int Tick, Vector3 Origin) released) && released.Tick == Match.Tick)
            {
                return released.Origin;
            }

            _lastAims[towerId] = (Match.Tick, targetId);

            Vector3 origin = view.ReleasePoint(AimOf(view, targetId));

            if (_settledCreepPositions.ContainsKey(targetId))
            {
                _shotOrigins[towerId] = (Match.Tick, origin);
            }

            return origin;
        }

        private Vector3? TowerFlashOf(int towerId, int targetId) =>
            _towers.TryGetValue(towerId, out TowerView view)
                ? view.FlashPoint(AimOf(view, targetId))
                : (Vector3?)null;

        private TowerView EmitterOf(ProjectileSnapshot shell, Vector3 target)
        {
            TowerView nearest = null;
            float best = float.MaxValue;

            foreach (TowerSnapshot tower in Current.Towers)
            {
                if (!_towers.TryGetValue(tower.Id, out TowerView view) || view.Type.Id != shell.TypeId)
                {
                    continue;
                }

                int since = tower.State == TowerState.Backswing
                    ? tower.TicksInState
                    : tower.State == TowerState.Idle
                        ? view.Type.BackswingTicks + tower.TicksInState
                        : -1;

                if (since >= 0 && Mathf.Abs(since - shell.TicksInFlight) <= 1)
                {
                    return view;
                }

                float distance = (view.transform.position - target).sqrMagnitude;

                if (distance < best)
                {
                    best = distance;
                    nearest = view;
                }
            }

            return nearest;
        }

        /// <summary>
        /// Drops every effect. What a seek does: the events of the ticks a seek
        /// re-runs are discarded, so anything still fading belongs to a tick
        /// that has not happened yet.
        /// </summary>
        public void ClearDecorations() => Decorations?.Clear();

        /// <summary>
        /// The materials this made are destroyed here, because whoever made one
        /// destroys it.
        /// </summary>
        /// <remarks>
        /// A material is an asset instance, and destroying the object that draws
        /// with it leaves it behind. It never showed while one match was the
        /// whole play session and four orphans were a constant; a run begins a
        /// match a round and ends it again, so what used to be a constant is now
        /// four per wave. Same rule as <see cref="PlaybackControls"/>'s panel
        /// settings and <see cref="BuildBoard"/>'s hex light.
        /// </remarks>
        private void OnDestroy()
        {
            SoundDirector.Leave(Sounds);

            if (_projectileMaterial != null)
            {
                Destroy(_projectileMaterial);
            }

            if (_healthSegmentMaterial != null)
            {
                Destroy(_healthSegmentMaterial);
            }

            if (_shieldSegmentMaterial != null)
            {
                Destroy(_shieldSegmentMaterial);
            }

            Decorations?.DestroyAssets();
            OrderMarks?.Destroy();
        }

        /// <summary>
        /// Puts the match on <paramref name="tick"/> by playing it again from
        /// tick zero, and draws it. The mechanism behind every seek.
        /// </summary>
        /// <remarks>
        /// <para>
        /// <b>There is no snapshot cache and this is what happens instead.</b>
        /// A cache can never disagree with itself, so scrubbing one would prove
        /// nothing; re-simulating makes every drag of the scrub bar a fresh
        /// determinism check that either produces the same match or does not.
        /// </para>
        /// <para>
        /// <b>The events of the re-run ticks are discarded — by nobody
        /// subscribing, rather than by anybody filtering.</b>
        /// <see cref="Match.Advance(int, IMatchEvents)"/> takes the sink as an
        /// argument and this call does not pass one, so the whole match's
        /// tracers, flashes and sparks are never built in the first place.
        /// Seeking to the end therefore does not detonate them in one frame.
        /// </para>
        /// <para>
        /// <b>Only the decorations are cleared</b>, because effects are the one
        /// remaining thing in this client that owns a clock. Audio would be the
        /// other and there is none yet; when there is, it clears here, next to
        /// this line, and for the same reason.
        /// </para>
        /// <para>
        /// <b>The object pool is deliberately left alone.</b> The draw at the
        /// end of this method syncs it against the new snapshot, and everything
        /// whose id is not in that snapshot goes back in the pool by
        /// subtraction — the same path every ordinary frame uses. Clearing it
        /// here would be a second opinion about what exists, and the two would
        /// disagree exactly when something interesting happened.
        /// </para>
        /// </remarks>
        public void ReSimulateTo(int tick)
        {
            if (Match == null)
            {
                throw new InvalidOperationException(
                    "There is no match to seek in. Begin one first.");
            }

            RunFromTheBeginningTo(tick);
        }

        /// <summary>
        /// Builds the match again from the five things <see cref="Begin"/>
        /// remembered, runs it to <paramref name="tick"/> in silence, and draws
        /// the result. The one place a match ever starts.
        /// </summary>
        private void RunFromTheBeginningTo(int tick)
        {
            if (tick < 0)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(tick), "There is no tick before the first one.");
            }

            Match = new Match(_map, _rules, _layout, _wave, _seed);

            int unheard = Mathf.Max(0, tick - Decorations.Memory);
            Match.Advance(unheard);

            Previous = null;
            Current = Match.PullSnapshot();
            RememberPrevious(Current);
            Settle();

            Decorations.Clear();
            Sounds.Clear();
            _lastAims.Clear();
            _shotOrigins.Clear();
            Sounds.Hushed = true;

            for (int replayed = unheard; replayed < tick; replayed++)
            {
                StepOneTick();
            }

            Sounds.Hushed = false;

            // No previous snapshot, because the tick before this one was not
            // watched. Interpolating across a discontinuity would draw a frame
            // belonging to neither side of it.
            Previous = null;
            RememberPrevious(Current);

            Draw(0f);
        }

        // ---------------------------------------------------------------
        // Drawing
        // ---------------------------------------------------------------

        private void DrawCreeps(float alpha)
        {
            _drawnCreepPositions.Clear();
            _drawnCreepTypes.Clear();
            _creepPool.BeginSync();

            foreach (CreepSnapshot creep in Current.Creeps)
            {
                CreepView view = _creepPool.Claim(creep.Id, creep.TypeId);

                bool paired = _previousCreeps.TryGetValue(creep.Id, out CreepSnapshot before);

                float distance = paired
                    ? Mathf.Lerp(SimUnits.ToFloat(before.DistanceAlongPath), SimUnits.ToFloat(creep.DistanceAlongPath), alpha)
                    : SimUnits.ToFloat(creep.DistanceAlongPath);

                float lateral = paired
                    ? Mathf.Lerp(SimUnits.ToFloat(before.LateralOffset), SimUnits.ToFloat(creep.LateralOffset), alpha)
                    : SimUnits.ToFloat(creep.LateralOffset);

                Vector3 position = _route.PointAt(distance, lateral);

                _drawnCreepPositions[creep.Id] = position;
                _drawnCreepTypes[creep.Id] = creep.TypeId;

                view.Pose(
                    position,
                    _route.FacingAt(distance),
                    distance,
                    creep.State,
                    DyingFraction(creep, before, paired, alpha));

                // The pool it is carrying, straight off the same row and
                // never interpolated: a pool a creep half has is a pool nothing
                // could spend.
                view.Marks.Show(creep.Hp, RowOf(creep.TypeId).MaxHp, creep.Shield);
                view.Marks.Afflictions(creep.SpeedMagnitude, creep.ArmourMagnitude, creep.State == CreepState.Dying, Decorations.Glow);
                view.Struck(Decorations.HitAge(creep.Id, alpha), Decorations.Glow);
                view.Dissolve(DyingFraction(creep, before, paired, alpha), RowOf(creep.TypeId).DyingTicks, Decorations.Glow);
            }

            _creepPool.EndSync();
        }

        /// <summary>
        /// How far through its death a creep is. Interpolated only when both
        /// snapshots agree it was dying — the tick it starts dying, there is no
        /// previous dying state to come from and blending would start the clip
        /// part-way through.
        /// </summary>
        private float DyingFraction(CreepSnapshot creep, CreepSnapshot before, bool paired, float alpha)
        {
            if (creep.State != CreepState.Dying)
            {
                return 0f;
            }

            int dyingTicks = RowOf(creep.TypeId).DyingTicks;

            if (dyingTicks <= 0)
            {
                return 1f;
            }

            float ticks = paired && before.State == CreepState.Dying
                ? Mathf.Lerp(before.TicksInState, creep.TicksInState, alpha)
                : creep.TicksInState;

            return ticks / dyingTicks;
        }

        private void DrawTowers(float alpha)
        {
            foreach (TowerSnapshot tower in Current.Towers)
            {
                if (!_towers.TryGetValue(tower.Id, out TowerView view))
                {
                    continue;
                }

                bool paired = _previousTowers.TryGetValue(tower.Id, out TowerSnapshot before);

                float ticksInState = paired && before.State == tower.State
                    ? Mathf.Lerp(before.TicksInState, tower.TicksInState, alpha)
                    : tower.TicksInState;

                int aimedAt = tower.TargetId > 0 ? tower.TargetId : LastAimOf(tower.Id);

                Vector3? target = aimedAt > 0 && _drawnCreepPositions.TryGetValue(aimedAt, out Vector3 at)
                    ? at
                    : (Vector3?)null;

                view.Pose(tower.State, ticksInState, target, Current.Tick, tower.TicksInState);
            }
        }

        private void DrawProjectiles(float alpha)
        {
            _projectilePool.BeginSync();

            foreach (ProjectileSnapshot shell in Current.Projectiles)
            {
                // A shell whose target is not in this snapshot is a shell whose
                // target has gone. It is not drawn, and it needed no handling
                // to not be drawn -- the simulation will have dropped it on the
                // same tick, so this is belt and braces rather than the
                // mechanism.
                if (shell.Target.Kind != TargetKind.Creep
                    || !_drawnCreepPositions.TryGetValue(shell.Target.Id, out Vector3 target))
                {
                    continue;
                }

                ProjectileView view = _projectilePool.Claim(shell.Id, shell.TypeId);
                view.Presence = _presence;

                bool paired = _previousProjectiles.TryGetValue(shell.Id, out ProjectileSnapshot before);

                float ticks = paired
                    ? Mathf.Lerp(before.TicksInFlight, shell.TicksInFlight, alpha)
                    : shell.TicksInFlight;

                float fraction = shell.FlightDurationTicks <= 0
                    ? 1f
                    : ticks / shell.FlightDurationTicks;

                // The corridor's direction at the target, so the shell comes
                // down the line of the path rather than from a fixed compass
                // bearing.
                TowerView emitter = EmitterOf(shell, target);
                Vector3 aim = target + (Vector3.up * _look.HitSparkHeight);

                if (emitter != null && emitter.Score != null)
                {
                    Vector3 origin = emitter.ReleasePoint(target);

                    if (shell.TicksInFlight <= 1
                        && _shotOrigins.TryGetValue(emitter.Id, out (int Tick, Vector3 Origin) fired)
                        && fired.Tick == Current.Tick - 1)
                    {
                        _shotOrigins[emitter.Id] = (fired.Tick, origin);
                    }

                    view.Pose(origin, aim, fraction, emitter.Score.Arc);
                    continue;
                }

                Vector3 tangent = _route.TangentAt(TargetDistance(shell.Target.Id));

                view.Pose(ProjectileView.OriginFor(target, tangent), target, fraction);
            }

            _projectilePool.EndSync();
        }

        /// <summary>
        /// How far along the corridor a creep is, out of the snapshot being
        /// drawn. Zero when it is not there, which only happens on the frame it
        /// left.
        /// </summary>
        private float TargetDistance(int creepId)
        {
            foreach (CreepSnapshot creep in Current.Creeps)
            {
                if (creep.Id == creepId)
                {
                    return SimUnits.ToFloat(creep.DistanceAlongPath);
                }
            }

            return 0f;
        }

        // ---------------------------------------------------------------
        // Building
        // ---------------------------------------------------------------

        private void BuildTowers(TowerLayout layout, Transform parent)
        {
            var standing = new HashSet<(int Column, int Row)>();

            for (int index = 0; index < layout.Count; index++)
            {
                standing.Add((layout.Towers[index].Column, layout.Towers[index].Row));
            }

            for (int index = 0; index < layout.Count; index++)
            {
                PlacedTower placed = layout.Towers[index];

                // The id is the tower's one-based place in the defense, which is
                // exactly what the snapshot calls it. Joining the two on that
                // number is what lets the snapshot carry no position and no type
                // for a thing that never moves and never changes.
                int id = index + 1;

                var host = new GameObject("Tower " + id + " " + placed.Type.Label);
                host.transform.SetParent(parent, worldPositionStays: false);
                host.transform.localPosition = HexGeometry.ToWorld(placed.Hex, _map.LevelAt(placed.Hex));

                var view = host.AddComponent<TowerView>();
                Quaternion resting = _route.FacingFrom(host.transform.localPosition);

                // Everything this unit type is drawn with, in one piece. What
                // decides whether it can be posed is whether its own art
                // carries clips -- not its delivery, which is a rule about
                // where its damage comes from and says nothing about how it
                // holds itself. Keying on delivery is what put the bow in the
                // mage's hands and left the archer holding air.
                UnitArt art = _art.ArtFor(placed.Type.Id);

                if (art.IsPosed)
                {
                    view.BuildAnimated(id, placed.Type, art, resting, _art.ScoreFor(placed.Type.Id));
                }
                else
                {
                    view.BuildStatic(id, placed.Type, art, resting);
                }

                // The layout never changes once a match is up, so once is enough.
                view.StandBesideOn(_map, (column, row) => standing.Contains((column, row)), placed.Column, placed.Row);

                _towers.Add(id, view);
            }
        }

        private void Walking(WaveScript wave)
        {
            _walking.Clear();

            foreach (UnitOrder order in wave.Orders)
            {
                _walking[order.Type.Id] = order.Type;

                for (UnitType raised = order.Type.Raises; raised != null && !_walking.ContainsKey(raised.Id); raised = raised.Raises)
                {
                    _walking[raised.Id] = raised;
                }
            }
        }

        private UnitType RowOf(int typeId) =>
            _walking.TryGetValue(typeId, out UnitType row) ? row : _types.ById(typeId);

        /// <summary>
        /// One creep view, built for one unit type. The pool asks for a type
        /// rather than for "a creep", because a view carries its type's model
        /// and cannot be lent to a body of another.
        /// </summary>
        private CreepView MakeCreepView(int unitId)
        {
            var host = new GameObject("Creep " + _types.ById(unitId).Label);
            host.transform.SetParent(_creepParent, worldPositionStays: false);

            var view = host.AddComponent<CreepView>();
            view.Build(
                _art.ArtFor(unitId),
                _art.WalkClipFor(unitId),
                _art.DeathClipFor(unitId),
                _healthSegmentMaterial,
                _shieldSegmentMaterial,
                _look);

            return view;
        }

        private ProjectileView MakeProjectileView(int typeId)
        {
            var host = new GameObject("Shell");
            host.transform.SetParent(_projectileParent, worldPositionStays: false);

            var view = host.AddComponent<ProjectileView>();
            view.Build(_projectileMaterial, _look.ProjectileRadius, _art.ScoreFor(typeId), Decorations.Glow);

            return view;
        }

        private Transform MakeGroup(string name)
        {
            var group = new GameObject(name);
            group.transform.SetParent(transform, worldPositionStays: false);

            return group.transform;
        }

        // ---------------------------------------------------------------
        // Bookkeeping
        // ---------------------------------------------------------------

        /// <summary>
        /// Indexes a snapshot by id so the next frame can pair entities up.
        /// </summary>
        /// <remarks>
        /// Dictionaries reused rather than rebuilt, because this runs thirty
        /// times a second for the length of the match and a fresh allocation
        /// per tick is garbage the collector has to find later, in the middle
        /// of somebody watching.
        /// </remarks>
        private void RememberPrevious(Snapshot snapshot)
        {
            _previousCreeps.Clear();
            _previousTowers.Clear();
            _previousProjectiles.Clear();

            foreach (CreepSnapshot creep in snapshot.Creeps)
            {
                _previousCreeps[creep.Id] = creep;
            }

            foreach (TowerSnapshot tower in snapshot.Towers)
            {
                _previousTowers[tower.Id] = tower;
            }

            foreach (ProjectileSnapshot shell in snapshot.Projectiles)
            {
                _previousProjectiles[shell.Id] = shell;
            }
        }

        /// <summary>
        /// Where a creep was last drawn — what the decorations aim at.
        /// </summary>
        /// <remarks>
        /// Events arrive during <see cref="Match.Advance(int, IMatchEvents)"/>,
        /// before the snapshot for that tick has been pulled, so this answers
        /// with the frame that was drawn a moment ago. At most one tick behind,
        /// and it is allowed to be: everything that reads it is decoration, and
        /// decoration is by rule not load-bearing for what the match looks like
        /// at a given tick.
        /// </remarks>
        private Vector3? CreepPositionOf(int creepId) =>
            _settledCreepPositions.TryGetValue(creepId, out Vector3 at) ? at : (Vector3?)null;

        private Vector3? TowerMuzzleOf(int towerId) =>
            _towers.TryGetValue(towerId, out TowerView view) ? view.Muzzle : (Vector3?)null;

        /// <summary>
        /// Where an entity is standing, whichever kind it is — what a bubble's
        /// ring is drawn under.
        /// </summary>
        /// <remarks>
        /// Towers, creeps and projectiles are numbered out of one id space, so
        /// a caller holding an id that could be either does not have to be told
        /// which — and cannot be told wrong. A tower is at its own transform
        /// and does not move; a creep is where it was last drawn, which is the
        /// same at-most-a-tick-behind answer <see cref="CreepPositionOf"/>
        /// gives and is allowed to be for the same reason.
        /// </remarks>
        private Vector3? EntityGroundOf(int entityId)
        {
            if (_towers.TryGetValue(entityId, out TowerView tower))
            {
                return tower.transform.position;
            }

            return CreepPositionOf(entityId);
        }

        /// <summary>
        /// What the tower with this id draws its own bubble and its own shot
        /// as, or null when the id is not a tower.
        /// </summary>
        /// <remarks>
        /// <b>Null and a pair of <c>None</c>s are different answers.</b> A
        /// bubble is centred on an entity out of the one id
        /// space, and which kind of entity that is decides what the decoration
        /// means: a tower at the centre is the row that emitted, and anything
        /// else is a body a shot arrived at. Collapsing the two would draw a
        /// tower's plain disc under a creep a mortar shell had just landed on.
        /// </remarks>
        private RowSignature? TowerSignatureOf(int entityId) =>
            _towers.TryGetValue(entityId, out TowerView tower)
                ? tower.Signature
                : (RowSignature?)null;

        /// <summary>
        /// What the creep with this id draws its own bubble as, or null when
        /// the id is not a body the view last drew.
        /// </summary>
        /// <remarks>
        /// <para>
        /// <b>Separate from <see cref="TowerSignatureOf"/> and not folded into
        /// it.</b> That one's null is what tells a bubble centred on its
        /// emitter from a blast centred on its victim, so a lookup answering
        /// for creeps as well would draw a walking row's aura shape under a
        /// body a mortar shell had just landed on. Only the aura asks this one,
        /// and an aura is always centred on the thing that emitted it.
        /// </para>
        /// <para>
        /// The row comes from the frame the view last drew rather than from the
        /// snapshot being pulled, which is the at-most-a-tick-behind answer
        /// <see cref="CreepPositionOf"/> gives and is allowed to be for the same
        /// reason: a body that has just left is one the view is no longer
        /// holding art for, and its pulse reaches nothing rather than reaching
        /// a row nothing is drawn as.
        /// </para>
        /// </remarks>
        private RowSignature? CreepSignatureOf(int entityId) =>
            _settledCreepTypes.TryGetValue(entityId, out int typeId)
                ? _art.ArtFor(typeId).Signature
                : (RowSignature?)null;

    }
}
