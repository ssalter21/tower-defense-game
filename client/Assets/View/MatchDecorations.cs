using System;
using System.Collections.Generic;
using Sim;
using UnityEngine;

namespace View
{
    /// <summary>
    /// Everything the event stream is allowed to draw: tracers, muzzle flashes,
    /// hit sparks and the shapes a bubble leaves — drawn, and then forgotten.
    /// </summary>
    /// <remarks>
    /// <para>
    /// <b>Nothing in this file is load-bearing for what the match looks like at
    /// a given tick.</b> That is the rule events exist under, and it is what
    /// makes this whole class safe to delete at any moment. Delete every
    /// effect mid-flight and the playfield still shows the same creeps in the
    /// same places doing the same things, because all of that comes from the
    /// snapshot. If anything here ever became necessary to understand the
    /// match, it would have to move into the snapshot instead.
    /// </para>
    /// <para>
    /// <b>The rule is enforced by the interface's shape, not by this
    /// paragraph.</b> Every parameter of every event is an entity id, a count,
    /// or a value off the emitter's row — no positions, no durations, no
    /// references to hold on to. There is nothing here to build state out of,
    /// and where a decoration needs a position it looks the id up in the
    /// snapshot the view is drawing.
    /// </para>
    /// <para>
    /// <b>Effects age in simulation ticks, so nothing here runs on a clock of
    /// its own.</b> That was not the first design and the first design was
    /// wrong twice: wall-clock lifetimes leak, because effects only age where
    /// somebody remembers to age them, and they are inconsistent under
    /// fast-forward, where the match speeds up and the decoration does not.
    /// Aging on the tick puts it in the one place it cannot be forgotten.
    /// <see cref="Clear"/> still exists for seeks: a seek re-simulates, the
    /// events of the re-run ticks are discarded by nobody subscribing, and any
    /// effect still fading from before the seek belongs to a tick that is now
    /// in the future.
    /// </para>
    /// <para>
    /// <b>Real geometry only.</b> A tracer is a thin stretched box, a spark is
    /// a small sphere, a bubble's ring is a flat cylinder and a capstone's
    /// signature is a mesh of solid bars out of <see cref="EffectMeshes"/>,
    /// because the camera orbits freely and the standing art rule is that
    /// nothing may turn to face it. Unity's line renderers and default
    /// particles both billboard, so neither is used here — which is a
    /// constraint that showed up as a choice of primitive rather than as a
    /// problem.
    /// </para>
    /// <para>
    /// <b>A row's bubble and a row's shot are drawn as its own row says.</b>
    /// Every bubble drew one shared disc and every shot one shared tracer until
    /// the capstones needed telling apart; now the entity an event names is
    /// turned into the row that emitted it and that row's
    /// <see cref="BubbleSignature"/> or <see cref="ShotSignature"/> picks the
    /// shape. What a row with neither draws is still the disc and the tracer,
    /// unchanged.
    /// </para>
    /// <para>
    /// <b>A row that walks is one of those rows.</b> Four of the auras on this
    /// roster are carried by creeps, and a pulse names its emitter whichever
    /// side the emitter is on, so a creep's own shape is reached the same way a
    /// tower's is. Where it is <i>centred</i> is the body, because an event
    /// carries an entity id and a walking row names no point on its own art —
    /// see <see cref="AuraPulsed"/>.
    /// </para>
    /// </remarks>
    public sealed class MatchDecorations : IMatchEvents
    {
        private readonly Transform _parent;

        private readonly Func<int, Vector3?> _creepPosition;

        private readonly Func<int, Vector3?> _towerMuzzle;

        private readonly Func<int, Vector3?> _entityGround;

        private readonly Func<int, RowSignature?> _towerSignature;

        private readonly Func<int, RowSignature?> _creepSignature;

        /// <summary>
        /// The board's footprint in world x and z, which is where a ground
        /// effect stops.
        /// </summary>
        /// <remarks>
        /// <b>The shipped match reads this on every disc it lays.</b> Auras used
        /// to be drawn at the reach the bubble reported and stop nowhere, so one
        /// pulsing near a rim hung out over the background; Sam signed clipping
        /// on 7 Sep 2026 — see <see cref="MatchTuning.GroundEffectsClipToBoard"/>
        /// — so an empty rectangle here is now a board with no room on it and
        /// every disc comes out empty. It is handed down from the floor that was
        /// actually built rather than worked out again from the map. A
        /// <see cref="Rect"/> rather than a <see cref="Bounds"/> because the
        /// question is only ever asked in plan: <c>y</c> here is the board's z.
        /// </remarks>
        private readonly Rect _board;

        /// <summary>
        /// Where every number and colour on this page is read from. <see
        /// cref="EffectLook.Shipped"/> unless a capture handed one in, and that
        /// one answers out of <see cref="MatchTuning"/> for every member it was
        /// not asked about — so this is one indirection and never a second set
        /// of values.
        /// </summary>
        private readonly EffectLook _look;

        private readonly List<Effect> _active = new List<Effect>();

        private readonly Dictionary<Piece, Stack<Transform>> _idle =
            new Dictionary<Piece, Stack<Transform>>();

        private readonly Dictionary<Piece, Material> _materials = new Dictionary<Piece, Material>();

        private readonly Dictionary<Piece, Mesh> _meshes = new Dictionary<Piece, Mesh>();

        private readonly Dictionary<Piece, int> _drawn = new Dictionary<Piece, int>();

        private Transform _host;

        private readonly Func<int, int, Vector3?> _towerRelease;

        private readonly Func<int, int, Vector3?> _towerFlash;

        private readonly Func<int, TowerScore> _towerScore;

        private readonly Material _glow;

        private readonly bool _ownsGlow;

        private readonly Dictionary<Piece, GameObject> _models = new Dictionary<Piece, GameObject>();

        private readonly Dictionary<int, int> _struck = new Dictionary<int, int>();

        private readonly List<int> _stale = new List<int>();

        private int _now;

        private int _pendingTarget;

        private int _pendingDelay;

        private ShotSignature _pendingShot;

        public MatchSounds Sounds { get; set; }

        /// <summary>
        /// Builds the decorations under <paramref name="parent"/>.
        /// </summary>
        /// <param name="parent">Where the effect objects hang.</param>
        /// <param name="creepPosition">
        /// Where a creep is right now, or null if it is not in the snapshot.
        /// Asked of the view, so an effect aimed at something that has already
        /// gone simply does not appear.
        /// </param>
        /// <param name="towerMuzzle">Where a tower's shots leave from.</param>
        /// <param name="entityGround">
        /// Where a creep or a tower is standing, or null if it is not on the
        /// board. One lookup for both, because the simulation gives towers,
        /// creeps and projectiles ids out of one space and a bubble's centre
        /// can be a tower or a creep depending on which column the row filled
        /// in.
        /// </param>
        /// <param name="towerSignature">
        /// What the tower with this id draws its own bubble and its own shot
        /// as, or null when the id is not a tower the view is holding. <b>The
        /// null is load-bearing and is not the same answer as a pair of
        /// <c>None</c>s:</b> a tower that draws the plain disc and a creep that
        /// a shell arrived at are different cases and <see cref="BlastLanded"/>
        /// draws them differently.
        /// </param>
        /// <param name="creepSignature">
        /// The same, for the id of a creep the view is holding, and null for
        /// anything else. <b>A second lookup rather than one over both</b>,
        /// because the two answers are asked at different moments and one of
        /// them is load-bearing by being empty: <see cref="BlastLanded"/> reads
        /// a centre that is not a tower as the body a shot arrived at, and a
        /// lookup that answered for creeps as well would draw a walking row's
        /// own aura shape under a body a mortar shell had just landed on.
        /// </param>
        /// <param name="board">
        /// The board's footprint in world x and z, which is where a ground
        /// effect stops. <b>Required, because the shipped look clips to it</b>:
        /// a rectangle with no area would draw every aura as nothing, so one is
        /// refused rather than obeyed.
        /// </param>
        /// <param name="look">
        /// The look to draw every effect at, or null for the one the game
        /// ships. <b>Only a capture ever passes one</b>, and it passes one
        /// because every number and colour here is declared a placeholder in
        /// <see cref="MatchTuning"/>'s own header: a candidate is judged by
        /// being photographed through the real match beside the shipped value,
        /// which needs a way to play the match at a look the file does not
        /// hold. See <see cref="EffectLook"/>.
        /// </param>
        public MatchDecorations(
            Transform parent,
            Func<int, Vector3?> creepPosition,
            Func<int, Vector3?> towerMuzzle,
            Func<int, Vector3?> entityGround,
            Func<int, RowSignature?> towerSignature,
            Func<int, RowSignature?> creepSignature,
            Rect board,
            EffectLook look = null,
            Func<int, int, Vector3?> towerRelease = null,
            Material glow = null,
            Func<int, TowerScore> towerScore = null,
            Func<int, int, Vector3?> towerFlash = null)
        {
            _look = look ?? EffectLook.Shipped;
            _towerFlash = towerFlash;
            _board = board;
            _towerRelease = towerRelease;
            _towerScore = towerScore;
            _glow = glow;

            if (_glow == null)
            {
                _glow = GlowPaint.Fallback();
                _ownsGlow = _glow != null;
            }

            // A board of no width is not a board, and since the shipped look
            // clips to it every disc would come out empty -- which looks
            // exactly like a roster whose auras stopped firing. Loud here
            // rather than silent on screen.
            if (_look.GroundEffectsClipToBoard && (board.width <= 0f || board.height <= 0f))
            {
                throw new ArgumentException(
                    "Ground effects clip to the board, and this one has no area, so every aura "
                    + "would be drawn as nothing. Pass the floor's own footprint -- MatchRoot "
                    + "hands down HexFloor.WorldBounds -- or a look that turns clipping off.",
                    nameof(board));
            }
            _parent = parent != null ? parent : throw new ArgumentNullException(nameof(parent));
            _creepPosition = creepPosition ?? throw new ArgumentNullException(nameof(creepPosition));
            _towerMuzzle = towerMuzzle ?? throw new ArgumentNullException(nameof(towerMuzzle));
            _entityGround = entityGround ?? throw new ArgumentNullException(nameof(entityGround));
            _towerSignature = towerSignature ?? throw new ArgumentNullException(nameof(towerSignature));
            _creepSignature = creepSignature ?? throw new ArgumentNullException(nameof(creepSignature));
            _materials[Piece.Tracer] = ViewMaterials.Create("Tracer", _look.TracerColor);
            _materials[Piece.MuzzleFlash] = ViewMaterials.Create("MuzzleFlash", _look.MuzzleFlashColor);
            _materials[Piece.Spark] = ViewMaterials.Create("HitSpark", _look.HitSparkColor);
            _materials[Piece.MortarBurst] =
                ViewMaterials.Create("MortarBurst", _look.MortarBurstColor);
            _materials[Piece.LongShot] = ViewMaterials.Create("LongShot", _look.LongShotColor);
            _materials[Piece.ThrownKnife] = ViewMaterials.Create("ThrownKnife", _look.KnifeColor);
            _materials[Piece.MagicBolt] = ViewMaterials.Create("MagicBolt", _look.MagicBoltColor);
            _materials[Piece.ArmourStrip] =
                ViewMaterials.Create("ArmourStrip", _look.ArmourStripColor);

            // Every aura is one translucent circle, so every aura's material is
            // built the one way and differs only in colour.
            Aura(Piece.BubbleRing, "BubbleRing", _look.BubbleRingColor);
            Aura(Piece.SlowRing, "SlowRing", _look.SlowRingColor);
            Aura(Piece.GroundShock, "GroundShock", _look.GroundShockColor);
            Aura(Piece.TowerGlow, "TowerGlow", _look.BlessingGlowColor);
            Aura(Piece.ConsecrationLight, "ConsecrationLight", _look.ConsecrationLightColor);
            Aura(Piece.HasteRing, "HasteRing", _look.HasteRingColor);
            Aura(Piece.WardDome, "WardDome", _look.WardDomeColor);
            Aura(Piece.HexPlates, "HexPlates", _look.HexPlateColor);
            Aura(Piece.FrostSpikes, "FrostSpikes", _look.FrostSpikeColor);
        }

        /// <summary>
        /// Builds one aura's material: its own colour, at the one alpha every
        /// aura circle is drawn at.
        /// </summary>
        /// <remarks>
        /// <b>The alpha is applied here rather than carried on the colour.</b>
        /// Each of those colours is written in <see cref="MatchTuning"/> as an
        /// opaque hue, so how see-through the circles are is one number in one
        /// place instead of nine that could drift apart — which matters while
        /// it is a placeholder somebody is going to look at and change.
        /// </remarks>
        private void Aura(Piece piece, string name, Color colour)
        {
            colour.a = _look.AuraDiscAlpha;

            _materials[piece] = ViewMaterials.Translucent(name, colour);
        }

        /// <summary>
        /// The pooled objects, one pool each. A signature is its own kind
        /// rather than its mesh's kind — the slow ring and the tower glow are
        /// the same ring at two sizes in two colours, and keeping them apart is
        /// what lets anything looking at the playfield tell which one it found.
        /// </summary>
        private enum Piece
        {
            Tracer,
            MuzzleFlash,
            Spark,
            BubbleRing,
            SlowRing,
            GroundShock,
            TowerGlow,
            MortarBurst,
            LongShot,
            ThrownKnife,
            MagicBolt,
            ConsecrationLight,
            ArmourStrip,
            HasteRing,
            WardDome,
            HexPlates,
            FrostSpikes,
            Arrow,
            Bolt,
            Slash,
            Cleave,
            Smite,
            Shockwave,
            Debris,
            Streak,
            Motes,
            Smoke,
        }

        /// <summary>How many effects are on screen. For tests.</summary>
        public int ActiveCount => _active.Count;

        /// <summary>
        /// How many events this has ever been told about. For tests, and
        /// deliberately not reset by <see cref="Clear"/>.
        /// </summary>
        /// <remarks>
        /// The counter a seek has to answer to. What a seek claims is that the
        /// re-run ticks' events never arrived — which is a different and much
        /// stronger thing than their effects having been tidied up afterwards,
        /// and the two are indistinguishable from anything that resets here.
        /// </remarks>
        public int EventsHeard { get; private set; }

        /// <summary>How many tracers have been drawn since the last clear. For tests.</summary>
        /// <remarks>
        /// <b>Every count below reads one kind out of one tally, and the tally
        /// is kept where an effect is registered rather than beside each place
        /// that draws one.</b> A counter incremented at the drawing site is a
        /// counter the next shape can be written without, and a shape that
        /// draws correctly while reporting nothing is invisible to every test
        /// that would have caught it.
        /// </remarks>
        public int TracersDrawn => Drawn(Piece.Tracer);

        /// <summary>
        /// How many muzzle flashes have been drawn since the last clear. For
        /// tests, and the count that says a row fired from its anchor at all.
        /// </summary>
        public int FlashesDrawn => Drawn(Piece.MuzzleFlash);

        /// <summary>How many hit sparks have been drawn since the last clear. For tests.</summary>
        public int SparksDrawn => Drawn(Piece.Spark);

        /// <summary>How many plain bubble discs have been drawn since the last clear. For tests.</summary>
        public int RingsDrawn => Drawn(Piece.BubbleRing);

        /// <summary>How many slow rings have been drawn since the last clear. For tests.</summary>
        public int SlowRingsDrawn => Drawn(Piece.SlowRing);

        /// <summary>How many ground shocks have been drawn since the last clear. For tests.</summary>
        public int ShocksDrawn => Drawn(Piece.GroundShock);

        /// <summary>
        /// How many tower glows have been drawn since the last clear. For
        /// tests. One per tower reached, so a single pulse over four towers
        /// counts four.
        /// </summary>
        public int GlowsDrawn => Drawn(Piece.TowerGlow);

        /// <summary>How many bursts have been drawn since the last clear. For tests.</summary>
        public int BurstsDrawn => Drawn(Piece.MortarBurst);

        /// <summary>
        /// How many of the Overwatch's shots have been drawn since the last
        /// clear. For tests, and counted apart from
        /// <see cref="TracersDrawn"/> — a row falling back to the plain tracer
        /// is exactly the failure this reports.
        /// </summary>
        public int LongShotsDrawn => Drawn(Piece.LongShot);

        /// <summary>
        /// How many knives have been drawn since the last clear. For tests. One
        /// per shot, so one throw of the Fan of Knives counts three.
        /// </summary>
        public int KnivesDrawn => Drawn(Piece.ThrownKnife);

        /// <summary>
        /// How many bolts have been drawn since the last clear. For tests, and
        /// counted apart from <see cref="TracersDrawn"/> — a magic row falling
        /// back to the plain tracer is exactly the failure this reports.
        /// </summary>
        public int BoltsDrawn => Drawn(Piece.MagicBolt);

        /// <summary>How many discs of the Consecration's light have been drawn since the last clear.</summary>
        public int LightsDrawn => Drawn(Piece.ConsecrationLight);

        /// <summary>
        /// How many patches of the Overgrowth's roots have been drawn since the
        /// last clear. For tests. One per body the aura is holding, so a single
        /// pulse over four bodies counts four.
        /// </summary>
        /// <summary>How many of the Unravel's armour strips have been drawn since the last clear.</summary>
        public int StripsDrawn => Drawn(Piece.ArmourStrip);

        /// <summary>
        /// How many rings over a hastened creep's head have been drawn since
        /// the last clear. For tests. One per body the Skeleton Mage's pulse
        /// reached, so a single pulse over four bodies counts four.
        /// </summary>
        public int HasteRingsDrawn => Drawn(Piece.HasteRing);

        /// <summary>How many of the Necromancer's ward cages have been drawn since the last clear.</summary>
        public int WardDomesDrawn => Drawn(Piece.WardDome);

        /// <summary>How many of the Witch's bands of plates have been drawn since the last clear.</summary>
        public int HexPlatesDrawn => Drawn(Piece.HexPlates);

        /// <summary>
        /// How many crowns of frost have been drawn since the last clear. For
        /// tests, and counted apart from every other aura shape because the
        /// Frost Wight is the one row whose aura reaches the tower side.
        /// </summary>
        public int FrostSpikesDrawn => Drawn(Piece.FrostSpikes);

        public int ArrowsDrawn => Drawn(Piece.Arrow);

        public int SlashesDrawn => Drawn(Piece.Slash) + Drawn(Piece.Cleave);

        public int ShockwavesDrawn => Drawn(Piece.Shockwave);

        public int Memory => VfxTuning.DecorationMemory;

        public Material Glow => _glow;

        public int Skipped { get; private set; }

        public void TowerFired(int towerId, int targetId)
        {
            EventsHeard++;
            _pendingTarget = 0;

            Vector3? muzzle = _towerRelease != null ? _towerRelease(towerId, targetId) : _towerMuzzle(towerId);

            if (!muzzle.HasValue)
            {
                return;
            }

            ShotSignature shot = _towerSignature(towerId)?.Shot ?? ShotSignature.None;
            Vector3 flash = _towerFlash?.Invoke(towerId, targetId) ?? muzzle.Value;
            Sounds?.Cue(MatchSoundPalette.Shot(shot), towerId, muzzle.Value);

            Spawn(new Effect
            {
                Piece = Piece.MuzzleFlash,
                Motion = Motion.Expands,
                FullScale = Vector3.one * (_look.MuzzleFlashRadius * (shot == ShotSignature.Lobbed ? 4.5f : 2.4f)),
                Lifetime = _look.MuzzleFlashTicks + 2,
                Colour = GlowPaint.Hdr(FlashColour(shot), VfxTuning.Glow),
                From = flash,
                Spin = towerId * 37f,
            });

            if (shot == ShotSignature.Lobbed)
            {
                Spawn(new Effect
                {
                    Piece = Piece.Smoke,
                    Motion = Motion.Bursts,
                    FullScale = Vector3.one * 1.4f,
                    Lifetime = VfxTuning.SmokeTicks,
                    Colour = VfxTuning.SmokeColour,
                    From = flash,
                });
            }

            Vector3? target = _creepPosition(targetId);

            if (!target.HasValue)
            {
                return;
            }

            _pendingTarget = targetId;
            _pendingShot = shot;
            _pendingDelay = Crossing(shot, towerId, muzzle.Value, target.Value + (Vector3.up * _look.HitSparkHeight));
        }

        public void CreepDamaged(int creepId, int amount)
        {
            EventsHeard++;

            Vector3? at = _creepPosition(creepId);

            if (!at.HasValue)
            {
                return;
            }

            bool shot = creepId == _pendingTarget;
            int delay = shot ? _pendingDelay : 0;
            ShotSignature kind = shot ? _pendingShot : ShotSignature.None;

            _struck[creepId] = _now + delay;
            Sounds?.Cue(shot ? MatchSoundPalette.Impact(kind) : Sound.HitLight, creepId, at.Value, delay);

            Spawn(new Effect
            {
                Piece = Piece.Spark,
                Motion = Motion.Bursts,
                FullScale = Vector3.one * VfxTuning.ImpactSize,
                Lifetime = VfxTuning.ImpactTicks + delay,
                Delay = delay,
                Colour = GlowPaint.Hdr(ImpactColour(kind), VfxTuning.Glow),
                Gravity = VfxTuning.ImpactGravity,
                From = at.Value + (Vector3.up * _look.HitSparkHeight),
                Spin = creepId * 53f,
            });
        }

        public Vector3 FullScaleOf(Transform drawn)
        {
            foreach (Effect effect in _active)
            {
                if (effect.Transform == drawn)
                {
                    return effect.FullScale;
                }
            }

            return drawn.localScale;
        }

        public float HitAge(int creepId, float alpha)
        {
            if (!_struck.TryGetValue(creepId, out int stamp))
            {
                return -1f;
            }

            float age = _now - 2 + alpha - stamp;

            return age < 0f || age > VfxTuning.HitFlashTicks ? -1f : age;
        }

        /// <summary>
        /// A creep began dying. Nothing is drawn: the death is the death clip,
        /// and the death clip is driven by the snapshot's <c>Dying</c> state
        /// for exactly the ticks the simulation gave it. Decorating it here
        /// would be a second, shorter opinion about how long a death lasts.
        /// </summary>
        public void CreepDied(int creepId)
        {
            EventsHeard++;
            CueAt(Sound.BoneDeath, creepId);
        }

        /// <summary>
        /// A creep reached the exit. Nothing yet — the exit has no marker to
        /// flash, and inventing one would be an art decision this ticket does
        /// not get to make.
        /// </summary>
        public void CreepLeaked(int creepId)
        {
            EventsHeard++;
            Sounds?.Cue(Sound.LeakSting, creepId);
        }

        /// <summary>
        /// A creep became another row. Nothing is drawn here, and the two halves
        /// of why are both worth saying.
        /// </summary>
        /// <remarks>
        /// <b>The body swap is not a decoration.</b> Which row a creep is is a
        /// field of the snapshot, so the model changes on the tick and a scrub
        /// back across it draws the old body again without this method being
        /// called at all -- which is the point of the field being in the
        /// snapshot rather than on this stream.
        /// <b>And what would go on top of it has not been chosen.</b> A puff, a
        /// flash or a shockwave at the moment of the change is an art decision,
        /// and inventing one here is not this ticket's to make.
        /// </remarks>
        public void CreepTransformed(int creepId, int typeId)
        {
            EventsHeard++;
        }

        /// <summary>
        /// A creep put another body on the corridor. Nothing is drawn here, for
        /// the two reasons the transformation is not drawn either.
        /// </summary>
        /// <remarks>
        /// <b>The body arriving is not a decoration.</b> A raised creep is an
        /// entity in the snapshot from the tick it is raised, so it is claimed,
        /// posed and given its bar by the ordinary draw -- and a scrub back
        /// across the tick takes it off screen again without this method being
        /// called at all.
        /// <b>And what would go on top of it has not been chosen.</b> A grave
        /// bursting, a green flash or a column of light at the raise is an art
        /// decision, and inventing one here is not this ticket's to make.
        /// </remarks>
        public void CreepRaised(int creepId, int raisedCreepId)
        {
            EventsHeard++;
            CueAt(Sound.Raise, raisedCreepId);
        }

        /// <summary>
        /// A body that pays for being killed was killed. Nothing is drawn here,
        /// for the two reasons the transformation and the raise are not drawn
        /// either.
        /// </summary>
        /// <remarks>
        /// <b>The gold itself is not a decoration.</b> What a match has paid is
        /// a number on the match, and a seek re-simulates it from tick zero
        /// rather than replaying a stream -- so a scrub either side of this tick
        /// reads the running total without this method being called at all.
        /// <b>And what would go on top of it has not been chosen.</b> A coin, a
        /// number floating off the body or a flash on the purse is an art
        /// decision, and inventing one here is not this ticket's to make.
        /// </remarks>
        public void BountyPaid(int creepId, int gold)
        {
            EventsHeard++;
        }

        /// <summary>
        /// A shot lost its target mid-flight. Nothing is drawn, and that is the
        /// interesting case rather than an omission: the projectile stops being
        /// in the snapshot on this tick, so its object is already going back in
        /// the pool by subtraction. A fizzle here would be decoration on top of
        /// a disappearance that has already happened correctly without it.
        /// </summary>
        public void ProjectileOrphaned(int projectileId)
        {
            EventsHeard++;
        }

        /// <summary>
        /// One creep drew ahead of another. Nothing is drawn: the overtake is
        /// visible because the two are on different lateral offsets and both
        /// are being drawn from the snapshot, which is the point of the
        /// landmark row.
        /// </summary>
        public void CreepOvertook(int creepId, int overtakenCreepId)
        {
            EventsHeard++;
        }

        /// <summary>
        /// A bubble went off with a shot: the emitting row's signature, at the
        /// size the bubble reached.
        /// </summary>
        /// <remarks>
        /// <para>
        /// <b>A sweep names its shooter and a blast names its victim, and that
        /// is the whole of why this method is two cases.</b> A bubble centred
        /// on itself is centred on the tower that fired it, so the centre is
        /// the emitter and its row's signature is reachable — that is the
        /// Slam's ground shock. A bubble centred on its target is centred on
        /// the body the shot arrived at, and the shooter is not in the event at
        /// all: a mortar's shell carries its type and its target, there are
        /// several mortars, and reading the firing tower off an earlier
        /// <c>TowerFired</c> would be building state out of an event stream
        /// that seeks discard. So a blast that arrived on a body is drawn off
        /// the shape of the event rather than off a row — a burst at the radius
        /// it reached, which is the shape the Mortar's line signs and which the
        /// Mage's and the Sorcerer's splash therefore wear too.
        /// </para>
        /// <para>
        /// <b>What tells those unreachable cases apart is
        /// <paramref name="payload"/>, which is the only thing on the event
        /// that is not the victim.</b> An armour blast on a body is the
        /// Unravel's bolt stripping the hex and a damage blast is the Mortar's
        /// shell arriving, so the two draw different shapes without anything
        /// having to know which tower fired. It is a shape chosen by the
        /// payload rather than by the row and that is the whole of its
        /// weakness: a second row authoring a target-centred armour blast would
        /// wear the strip too, exactly as the Mage's and the Sorcerer's splash
        /// wear the burst. <b>The payload still says nothing about
        /// colour.</b> What a payload should look like in general is a decision
        /// nobody has taken; this is two signed shapes told apart by the one
        /// handle that exists, not four colours invented to have used the
        /// parameter. What the payload then does to a unit is that unit's own
        /// picture and not this one's — see <see cref="EffectMarks"/>.
        /// </para>
        /// </remarks>
        public void BlastLanded(int centreId, int radiusMilliHex, BubblePayload payload)
        {
            EventsHeard++;

            RowSignature? emitter = _towerSignature(centreId);

            if (emitter.HasValue)
            {
                CueAt(MatchSoundPalette.Bubble(emitter.Value.Bubble), centreId);
                Signature(emitter.Value.Bubble, centreId, radiusMilliHex);

                return;
            }

            if (radiusMilliHex <= 0)
            {
                Afflicted(centreId, payload);

                return;
            }

            CueAt(payload == BubblePayload.Armour ? Sound.ArcaneHit : Sound.Explosion, centreId);
            Arrived(centreId, radiusMilliHex, payload);
        }

        private void Afflicted(int creepId, BubblePayload payload)
        {
            Vector3? ground = _entityGround(creepId);

            if (!ground.HasValue)
            {
                return;
            }

            Vector3 at = ground.Value;

            switch (payload)
            {
                case BubblePayload.Speed:
                    Ring(
                        Piece.SlowRing,
                        at,
                        VfxTuning.AfflictionMarkDiameter,
                        VfxTuning.AfflictionRingHeight,
                        _look.SlowRingTicks,
                        GlowPaint.Hdr(_look.SlowRingColor, VfxTuning.Glow),
                        0.3f);
                    return;

                case BubblePayload.Armour:
                    Spawn(new Effect
                    {
                        Piece = Piece.ArmourStrip,
                        Motion = Motion.Expands,
                        From = at + (Vector3.up * VfxTuning.AfflictionStripHeight),
                        FullScale = new Vector3(VfxTuning.AfflictionMarkDiameter, 1.5f, VfxTuning.AfflictionMarkDiameter),
                        Start = 0.4f,
                        Lifetime = _look.ArmourStripTicks,
                        Colour = GlowPaint.Hdr(_look.ArmourStripColor, VfxTuning.Glow),
                        Spin = creepId * 19f,
                    });
                    return;
            }
        }

        /// <summary>
        /// A bubble pulsed on its own clock: the emitting row's signature,
        /// under or over whatever is emitting it.
        /// </summary>
        /// <remarks>
        /// <para>
        /// <b>The emitter is the centre here in every case, so the row is
        /// always reachable</b> — and it is reachable on both sides, because
        /// four of the auras on this roster are carried by creeps. A tower is
        /// looked up first and a creep second; a row neither lookup answers for
        /// draws the plain disc, which is what every bubble drew before any row
        /// had a signature.
        /// </para>
        /// <para>
        /// <b>A creep's pulse leaves the body and not the staff it is
        /// holding.</b> An event carries an entity id, so the position comes
        /// out of the snapshot the view is drawing, and a walking row names no
        /// effect anchor at all — <c>ImportedArtTests</c> asserts it carries
        /// none, since nothing would ever resolve one. Where an aura should
        /// leave a creep's art from is therefore an open question and not
        /// something this method quietly answers.
        /// </para>
        /// </remarks>
        public void AuraPulsed(int emitterId, int radiusMilliHex, BubblePayload payload)
        {
            EventsHeard++;

            RowSignature? emitter = _towerSignature(emitterId) ?? _creepSignature(emitterId);
            CueAt(MatchSoundPalette.Bubble(emitter?.Bubble ?? BubbleSignature.None), emitterId);

            Signature(emitter?.Bubble ?? BubbleSignature.None, emitterId, radiusMilliHex);
        }

        public OrderMarks Orders { get; set; }

        public int OrdersHeard { get; private set; }

        public void OrderFired(int orderId, int column, int row, int tick, int radiusMilliHex)
        {
            EventsHeard++;
            OrdersHeard++;

            if (Sounds == null || Orders == null || !Orders.Heard(column, row, out Vector3 at))
            {
                return;
            }

            foreach (PlacedOrder order in Orders.Orders)
            {
                if (order.Type.Id == orderId && order.Column == column && order.Row == row && order.Tick == tick)
                {
                    Sounds.Cue(OrderMarks.SoundOf(order.Type), -1 - orderId, at);

                    return;
                }
            }
        }


        private void CueAt(Sound sound, int entityId)
        {
            if (Sounds == null)
            {
                return;
            }

            Vector3? at = _entityGround(entityId);

            if (at.HasValue)
            {
                Sounds.Cue(sound, entityId, at.Value);
            }
            else
            {
                Sounds.Cue(sound, entityId);
            }
        }

        public void AgeOneTick()
        {
            _pendingTarget = 0;

            for (int index = _active.Count - 1; index >= 0; index--)
            {
                Effect effect = _active[index];
                effect.Elapsed++;

                if (effect.Elapsed >= effect.Lifetime)
                {
                    Retire(effect);
                    _active.RemoveAt(index);
                    continue;
                }

                Place(effect, effect.Elapsed - 1, true);
                _active[index] = effect;
            }

            _now++;

            if ((_now & 31) == 0)
            {
                Prune();
            }
        }

        public float Presence { get; set; } = 1f;

        public void Pose(float alpha)
        {
            for (int index = 0; index < _active.Count; index++)
            {
                Effect effect = _active[index];
                Place(effect, effect.Elapsed - 2 + alpha, true);
            }
        }

        public void Clear()
        {
            foreach (Effect effect in _active)
            {
                Retire(effect);
            }

            _active.Clear();
            _drawn.Clear();
            _struck.Clear();
            _now = 0;
            _pendingTarget = 0;
            Skipped = 0;
        }

        public void DestroyAssets()
        {
            foreach (Material material in _materials.Values)
            {
                UnityEngine.Object.Destroy(material);
            }

            foreach (Mesh mesh in _meshes.Values)
            {
                UnityEngine.Object.Destroy(mesh);
            }

            if (_ownsGlow && _glow != null)
            {
                UnityEngine.Object.Destroy(_glow);
            }

            _materials.Clear();
            _meshes.Clear();
        }

        private void Prune()
        {
            _stale.Clear();

            foreach (KeyValuePair<int, int> struck in _struck)
            {
                if (_now - struck.Value > VfxTuning.HitFlashTicks + 2)
                {
                    _stale.Add(struck.Key);
                }
            }

            foreach (int creep in _stale)
            {
                _struck.Remove(creep);
            }
        }

        private int Crossing(ShotSignature signature, int towerId, Vector3 from, Vector3 to)
        {
            Vector3 along = to - from;
            float distance = along.magnitude;

            if (distance < 1e-3f)
            {
                return 0;
            }

            Vector3 flat = new Vector3(along.x, 0f, along.z);
            Vector3 toward = flat.sqrMagnitude > 1e-6f ? flat.normalized : Vector3.forward;
            Quaternion facing = Quaternion.LookRotation(along / distance, Vector3.up);
            Vector3 ground = to - (Vector3.up * _look.HitSparkHeight);

            switch (signature)
            {
                case ShotSignature.Lobbed:
                    return 0;

                case ShotSignature.Slash:
                    Swing(Piece.Slash, to - (toward * 0.25f), toward, VfxTuning.SlashSize, VfxTuning.SlashColour, (towerId & 1) == 0 ? 18f : -18f);
                    return 0;

                case ShotSignature.Cleave:
                    Swing(Piece.Cleave, to - (toward * 0.3f), toward, VfxTuning.CleaveSize, VfxTuning.CleaveColour, 38f);
                    Ring(Piece.Shockwave, ground, 2.6f, 0.35f, VfxTuning.ShockwaveTicks, GlowPaint.Hdr(VfxTuning.CleaveColour, VfxTuning.SoftGlow), 0.2f);
                    Scatter(Piece.Debris, ground, 1.1f, VfxTuning.DebrisTicks, VfxTuning.DebrisColour, 0, towerId);
                    return 0;

                case ShotSignature.Smite:
                    Spawn(new Effect
                    {
                        Piece = Piece.Smite,
                        Motion = Motion.Expands,
                        From = to,
                        FullScale = Vector3.one * 1.8f,
                        Start = 0.3f,
                        Lifetime = 8,
                        Colour = GlowPaint.Hdr(VfxTuning.SmiteColour, VfxTuning.Glow),
                        Spin = towerId * 41f,
                    });
                    Ring(Piece.Shockwave, ground, 2.2f, 0.3f, VfxTuning.ShockwaveTicks, GlowPaint.Hdr(VfxTuning.SmiteColour, VfxTuning.SoftGlow), 0.2f);
                    return 0;

                case ShotSignature.Arrow:
                {
                    int flight = Mathf.Clamp(
                        Mathf.RoundToInt(distance / VfxTuning.ArrowMetresPerTick),
                        VfxTuning.ArrowShortestFlight,
                        VfxTuning.ArrowLongestFlight);
                    Fly(Piece.Arrow, towerId, from, to, flight, distance * 0.04f, 0f, Vector3.one);
                    Streak(from, to, flight, distance * 0.04f, VfxTuning.ArrowStreakColour, VfxTuning.StreakWidth);
                    return flight;
                }

                case ShotSignature.LongShot:
                    Spawn(new Effect
                    {
                        Piece = Piece.LongShot,
                        Motion = Motion.Stays,
                        From = (from + to) * 0.5f,
                        Facing = facing,
                        FullScale = new Vector3(_look.LongShotThickness * 0.6f, _look.LongShotThickness * 0.6f, distance),
                        Lifetime = _look.LongShotTicks,
                        Colour = GlowPaint.Hdr(_look.LongShotColor, VfxTuning.Glow),
                    });
                    Fly(Piece.Bolt, towerId, from, to, VfxTuning.BoltFlight, 0f, 0f, Vector3.one);
                    return VfxTuning.BoltFlight;

                case ShotSignature.ThrownKnife:
                {
                    int flight = Mathf.Clamp(Mathf.RoundToInt(distance / 2.2f), 3, _look.KnifeFlightTicks);
                    Fly(Piece.ThrownKnife, towerId, from, to, flight, distance * 0.05f, VfxTuning.KnifeSpin, Vector3.one);
                    Streak(from, to, flight, distance * 0.05f, VfxTuning.KnifeStreakColour, VfxTuning.StreakWidth * 0.7f);
                    return flight;
                }

                case ShotSignature.MagicBolt:
                case ShotSignature.Thorn:
                {
                    Color colour = signature == ShotSignature.Thorn ? VfxTuning.ThornColour : _look.MagicBoltColor;
                    int flight = _look.MagicBoltFlightTicks;
                    Spawn(new Effect
                    {
                        Piece = Piece.MagicBolt,
                        Motion = Motion.Travels,
                        From = from,
                        To = to,
                        Flight = flight,
                        Arc = distance * 0.08f,
                        FullScale = Vector3.one * 0.34f,
                        Lifetime = flight + 2,
                        Colour = GlowPaint.Hdr(colour, VfxTuning.OrbCoreIntensity),
                    });
                    Streak(from, to, flight, distance * 0.08f, colour, VfxTuning.StreakWidth * 1.8f);
                    return flight;
                }

                default:
                    Spawn(new Effect
                    {
                        Piece = Piece.Tracer,
                        Motion = Motion.Shrinks,
                        From = (from + to) * 0.5f,
                        Facing = facing,
                        FullScale = new Vector3(_look.TracerThickness * 1.5f, _look.TracerThickness * 1.5f, distance),
                        Lifetime = _look.TracerTicks,
                        Colour = GlowPaint.Hdr(_look.TracerColor, VfxTuning.Glow),
                    });
                    return 0;
            }
        }

        private void Swing(Piece piece, Vector3 at, Vector3 toward, float size, Color colour, float tilt)
        {
            Vector3 side = Vector3.Cross(Vector3.up, toward);

            Spawn(new Effect
            {
                Piece = piece,
                Motion = Motion.Swings,
                From = at,
                Facing = Quaternion.AngleAxis(tilt, toward) * Quaternion.LookRotation(side, Vector3.up),
                FullScale = Vector3.one * size,
                Lifetime = VfxTuning.SlashTicks + 2,
                Colour = GlowPaint.Hdr(colour, VfxTuning.Glow),
            });
        }

        private void Fly(Piece piece, int towerId, Vector3 from, Vector3 to, int flight, float arc, float spin, Vector3 scale)
        {
            if (!_models.ContainsKey(piece))
            {
                _models[piece] = _towerScore?.Invoke(towerId)?.Shot;
            }

            Spawn(new Effect
            {
                Piece = piece,
                Motion = Motion.Travels,
                From = from,
                To = to,
                Flight = flight,
                Arc = arc,
                Spin = spin,
                FullScale = scale,
                Lifetime = flight + 2,
                Colour = GlowPaint.Hdr(_look.KnifeColor, VfxTuning.SoftGlow),
            });
        }

        private void Streak(Vector3 from, Vector3 to, int flight, float arc, Color colour, float width) =>
            Spawn(new Effect
            {
                Piece = Piece.Streak,
                Motion = Motion.Trails,
                From = from,
                To = to,
                Flight = flight,
                Arc = arc,
                FullScale = new Vector3(width, width, VfxTuning.StreakLength),
                Lifetime = flight + 4,
                Colour = GlowPaint.Hdr(colour, VfxTuning.Glow),
            });

        private void Ring(Piece piece, Vector3 at, float diameter, float height, int ticks, Color colour, float start) =>
            Spawn(new Effect
            {
                Piece = piece,
                Motion = Motion.Expands,
                From = at + (Vector3.up * _look.FloorClearance),
                FullScale = new Vector3(diameter, height, diameter),
                Start = start,
                Lifetime = ticks,
                Colour = colour,
            });

        private void Scatter(Piece piece, Vector3 at, float size, int ticks, Color colour, int delay, int seed) =>
            Spawn(new Effect
            {
                Piece = piece,
                Motion = Motion.Bursts,
                From = at,
                FullScale = Vector3.one * size,
                Lifetime = ticks + delay,
                Delay = delay,
                Gravity = VfxTuning.ImpactGravity,
                Colour = colour,
                Spin = seed * 67f,
            });

        private void Signature(BubbleSignature signature, int centreId, int radiusMilliHex)
        {
            if (signature == BubbleSignature.OvergrowthRoots)
            {
                return;
            }

            if (!Reached(centreId, radiusMilliHex, out Vector3 at, out float diameter))
            {
                return;
            }

            if (_look.GroundEffectShrunkToBoard)
            {
                diameter = Mathf.Min(diameter, Fits(at));
            }

            if (diameter <= 0f)
            {
                return;
            }

            Piece piece = PieceFor(signature);
            int ticks = TicksFor(signature);
            Color colour = ColourFor(piece);
            colour.a = _look.AuraDiscAlpha;
            Color glowing = GlowPaint.Hdr(colour, VfxTuning.SoftGlow);

            switch (piece)
            {
                case Piece.WardDome:
                    Spawn(new Effect
                    {
                        Piece = piece,
                        Motion = Motion.Expands,
                        From = at,
                        FullScale = new Vector3(diameter, diameter * 0.55f, diameter),
                        Start = 0.55f,
                        Lifetime = ticks,
                        Colour = glowing,
                    });
                    return;

                case Piece.FrostSpikes:
                    Spawn(new Effect
                    {
                        Piece = piece,
                        Motion = Motion.Grows,
                        From = at,
                        FullScale = new Vector3(diameter, 1.8f, diameter),
                        Lifetime = ticks,
                        Colour = GlowPaint.Hdr(colour, VfxTuning.SoftGlow) + new Color(0f, 0f, 0f, 0.4f),
                        Spin = centreId * 29f,
                    });
                    return;

                case Piece.HexPlates:
                    Ring(piece, at, diameter, 0.3f, ticks, glowing, 0.5f);
                    return;
            }

            Ring(piece, at, diameter, VfxTuning.ShockwaveHeight, ticks, glowing, 0.12f);

            switch (piece)
            {
                case Piece.TowerGlow:
                case Piece.ConsecrationLight:
                case Piece.HasteRing:
                    Spawn(new Effect
                    {
                        Piece = Piece.Motes,
                        Motion = Motion.Bursts,
                        From = at,
                        FullScale = Vector3.one * diameter,
                        Lifetime = Mathf.Max(ticks, VfxTuning.MotesTicks),
                        Colour = GlowPaint.Hdr(colour, VfxTuning.Glow),
                        Spin = centreId * 31f,
                    });
                    break;

                case Piece.GroundShock:
                    Scatter(Piece.Debris, at, 1.3f, VfxTuning.DebrisTicks, VfxTuning.DebrisColour, 0, centreId);
                    break;
            }
        }

        private static Piece PieceFor(BubbleSignature signature) => signature switch
        {
            BubbleSignature.SlowRing => Piece.SlowRing,
            BubbleSignature.GroundShock => Piece.GroundShock,
            BubbleSignature.TowerGlow => Piece.TowerGlow,
            BubbleSignature.ConsecrationLight => Piece.ConsecrationLight,
            BubbleSignature.HasteRing => Piece.HasteRing,
            BubbleSignature.WardDome => Piece.WardDome,
            BubbleSignature.HexPlates => Piece.HexPlates,
            BubbleSignature.FrostSpikes => Piece.FrostSpikes,
            _ => Piece.BubbleRing,
        };

        private int TicksFor(BubbleSignature signature) => signature switch
        {
            BubbleSignature.SlowRing => _look.SlowRingTicks,
            BubbleSignature.GroundShock => _look.GroundShockTicks,
            BubbleSignature.TowerGlow => _look.BlessingGlowTicks,
            BubbleSignature.ConsecrationLight => _look.ConsecrationLightTicks,
            BubbleSignature.HasteRing => _look.HasteRingTicks,
            BubbleSignature.WardDome => _look.WardDomeTicks,
            BubbleSignature.HexPlates => _look.HexPlateTicks,
            BubbleSignature.FrostSpikes => _look.FrostSpikeTicks,
            _ => _look.BubbleRingTicks,
        };

        private Color ColourFor(Piece piece) => piece switch
        {
            Piece.SlowRing => _look.SlowRingColor,
            Piece.GroundShock => _look.GroundShockColor,
            Piece.TowerGlow => _look.BlessingGlowColor,
            Piece.ConsecrationLight => _look.ConsecrationLightColor,
            Piece.HasteRing => _look.HasteRingColor,
            Piece.WardDome => _look.WardDomeColor,
            Piece.HexPlates => _look.HexPlateColor,
            Piece.FrostSpikes => _look.FrostSpikeColor,
            _ => _look.BubbleRingColor,
        };

        private Color FlashColour(ShotSignature shot) => shot switch
        {
            ShotSignature.MagicBolt => _look.MagicBoltColor,
            ShotSignature.Thorn => VfxTuning.ThornColour,
            ShotSignature.Smite => VfxTuning.SmiteColour,
            ShotSignature.Slash => VfxTuning.SlashColour,
            ShotSignature.Cleave => VfxTuning.CleaveColour,
            ShotSignature.Lobbed => VfxTuning.ShellFuseColour,
            _ => _look.MuzzleFlashColor,
        };

        private Color ImpactColour(ShotSignature shot) => shot switch
        {
            ShotSignature.MagicBolt => _look.MagicBoltColor,
            ShotSignature.Thorn => VfxTuning.ThornColour,
            ShotSignature.Smite => VfxTuning.SmiteColour,
            ShotSignature.Slash => VfxTuning.SlashColour,
            ShotSignature.Cleave => VfxTuning.CleaveColour,
            ShotSignature.ThrownKnife => VfxTuning.KnifeStreakColour,
            ShotSignature.Arrow => VfxTuning.ArrowStreakColour,
            _ => _look.HitSparkColor,
        };

        private void Arrived(int centreId, int radiusMilliHex, BubblePayload payload)
        {
            if (!Reached(centreId, radiusMilliHex, out Vector3 at, out float diameter))
            {
                return;
            }

            if (payload == BubblePayload.Armour)
            {
                Spawn(new Effect
                {
                    Piece = Piece.ArmourStrip,
                    Motion = Motion.Expands,
                    From = at + (Vector3.up * (_look.FloorClearance + 0.4f)),
                    FullScale = new Vector3(diameter, 3f, diameter),
                    Start = 0.3f,
                    Lifetime = _look.ArmourStripTicks,
                    Colour = GlowPaint.Hdr(_look.ArmourStripColor, VfxTuning.Glow),
                    Spin = centreId * 19f,
                });
                return;
            }

            Spawn(new Effect
            {
                Piece = Piece.MortarBurst,
                Motion = Motion.Expands,
                From = at + (Vector3.up * _look.HitSparkHeight),
                FullScale = Vector3.one * Mathf.Max(1.6f, diameter * 0.55f),
                Start = 0.35f,
                Lifetime = _look.MortarBurstTicks,
                Colour = GlowPaint.Hdr(_look.MortarBurstColor, VfxTuning.Glow * 1.4f),
                Spin = centreId * 23f,
            });
            Ring(Piece.Shockwave, at, _look.GroundEffectShrunkToBoard ? Mathf.Min(diameter, Fits(at)) : diameter, VfxTuning.ShockwaveHeight, VfxTuning.ShockwaveTicks, GlowPaint.Hdr(_look.MortarBurstColor, VfxTuning.SoftGlow), 0.15f);
            Scatter(Piece.Debris, at + (Vector3.up * 0.2f), 1.4f, VfxTuning.DebrisTicks, VfxTuning.DebrisColour, 0, centreId);
            Spawn(new Effect
            {
                Piece = Piece.Smoke,
                Motion = Motion.Bursts,
                From = at,
                FullScale = Vector3.one * Mathf.Max(2f, diameter * 0.5f),
                Lifetime = VfxTuning.SmokeTicks,
                Colour = VfxTuning.SmokeColour,
                Spin = centreId * 13f,
            });
        }

        private float Fits(Vector3 at)
        {
            if (_board.width <= 0f || _board.height <= 0f)
            {
                return float.MaxValue;
            }

            float room = Mathf.Min(
                Mathf.Min(at.x - _board.xMin, _board.xMax - at.x),
                Mathf.Min(at.z - _board.yMin, _board.yMax - at.z));

            return Mathf.Max(0f, room * 2f);
        }

        private bool Reached(int centreId, int radiusMilliHex, out Vector3 at, out float diameter)
        {
            at = default;
            diameter = 0f;

            if (radiusMilliHex <= 0)
            {
                return false;
            }

            Vector3? ground = _entityGround(centreId);

            if (!ground.HasValue)
            {
                return false;
            }

            at = ground.Value;
            diameter = 2f * SimUnits.MetresFromMilliHex(radiusMilliHex);

            return true;
        }

        private void Spawn(Effect effect)
        {
            if (_active.Count >= VfxTuning.LiveEffects)
            {
                Skipped++;
                return;
            }

            if (effect.Facing.x == 0f && effect.Facing.y == 0f && effect.Facing.z == 0f && effect.Facing.w == 0f)
            {
                effect.Facing = Quaternion.identity;
            }

            effect.Transform = Take(effect.Piece);
            effect.Renderer = effect.Transform.GetComponent<MeshRenderer>();

            if (effect.Renderer != null)
            {
                effect.Renderer.sharedMaterial = MaterialFor(effect.Piece);
            }

            _drawn.TryGetValue(effect.Piece, out int already);
            _drawn[effect.Piece] = already + 1;

            Place(effect, 0f, false);
            _active.Add(effect);
        }

        private Material MaterialFor(Piece piece)
        {
            if (_glow != null)
            {
                return _glow;
            }

            if (_materials.TryGetValue(piece, out Material material))
            {
                return material;
            }

            Material made = ViewMaterials.Create(piece.ToString(), Color.white);
            _materials[piece] = made;
            return made;
        }

        private float MarkPresence(Piece piece) =>
            piece == Piece.MuzzleFlash || piece == Piece.Spark ? Mathf.Sqrt(Presence) : 1f;

        private static Vector3 Arcing(Vector3 from, Vector3 to, float travelled, float arc)
        {
            Vector3 position = Vector3.Lerp(from, to, travelled);
            position.y += arc * 4f * travelled * (1f - travelled);
            return position;
        }

        private void Place(in Effect effect, float age, bool shown)
        {
            float local = age - effect.Delay;
            bool visible = shown && local >= 0f;
            local = Mathf.Max(0f, local);
            float span = Mathf.Max(1f, effect.Lifetime - 2 - effect.Delay);
            float t = Mathf.Clamp01(local / span);
            Transform drawn = effect.Transform;
            float fade = 1f;
            float dissolve = 0f;
            float shrink = 1f;
            float seconds = 0f;

            switch (effect.Motion)
            {
                case Motion.Expands:
                {
                    float grow = 1f - ((1f - t) * (1f - t) * (1f - t));
                    drawn.SetPositionAndRotation(effect.From, Quaternion.Euler(0f, effect.Spin, 0f));
                    drawn.localScale = effect.FullScale * (Mathf.Lerp(effect.Start, 1f, grow) * MarkPresence(effect.Piece));
                    fade = 1f - t;
                    dissolve = t * t;
                    break;
                }

                case Motion.Bursts:
                    drawn.SetPositionAndRotation(effect.From, Quaternion.Euler(0f, effect.Spin, 0f));
                    drawn.localScale = effect.FullScale * MarkPresence(effect.Piece);
                    seconds = local / Match.TicksPerSecond;
                    shrink = 1f - (t * 0.8f);
                    fade = 1f - (t * t);
                    dissolve = t * 0.5f;
                    break;

                case Motion.Grows:
                    drawn.SetPositionAndRotation(effect.From, Quaternion.Euler(0f, effect.Spin, 0f));
                    drawn.localScale = effect.FullScale;
                    shrink = Mathf.Min(1f, t * 4f);
                    fade = 1f - Mathf.Clamp01((t - 0.6f) / 0.4f);
                    dissolve = Mathf.Clamp01((t - 0.5f) / 0.5f);
                    break;

                case Motion.Travels:
                case Motion.Trails:
                {
                    float flight = Mathf.Max(1f, effect.Flight);
                    float travelled = Mathf.Clamp01(local / flight);
                    Vector3 here = Arcing(effect.From, effect.To, travelled, effect.Arc);
                    Vector3 ahead = Arcing(effect.From, effect.To, Mathf.Min(1f, travelled + 0.05f), effect.Arc)
                        - Arcing(effect.From, effect.To, Mathf.Max(0f, travelled - 0.05f), effect.Arc);
                    Quaternion facing = ahead.sqrMagnitude > 1e-8f
                        ? Quaternion.LookRotation(ahead.normalized, Vector3.up)
                        : Quaternion.identity;

                    if (effect.Motion == Motion.Travels)
                    {
                        drawn.SetPositionAndRotation(here, facing * Quaternion.AngleAxis(local * effect.Spin, Vector3.right));
                        drawn.localScale = effect.FullScale * Presence;
                        visible &= local <= flight;
                        break;
                    }

                    float after = Mathf.Max(0f, local - flight);
                    fade = 1f - Mathf.Clamp01(after / 2f);
                    float length = Mathf.Min(Vector3.Distance(effect.From, here), effect.FullScale.z * Presence) * fade;
                    drawn.SetPositionAndRotation(here, facing);
                    drawn.localScale = new Vector3(effect.FullScale.x * Presence, effect.FullScale.y * Presence, Mathf.Max(0.01f, length));
                    visible &= after < 2f;
                    break;
                }

                case Motion.Swings:
                {
                    float sweep = Mathf.Clamp01(t / 0.45f);
                    float eased = 1f - ((1f - sweep) * (1f - sweep));
                    float angle = Mathf.Lerp(VfxTuning.SlashSweep * 0.5f, -VfxTuning.SlashSweep * 0.5f, eased);
                    drawn.SetPositionAndRotation(effect.From, effect.Facing * Quaternion.AngleAxis(angle, Vector3.forward));
                    drawn.localScale = effect.FullScale;
                    fade = 1f - (t * t);
                    dissolve = Mathf.Clamp01((t - 0.35f) / 0.65f);
                    break;
                }

                case Motion.Shrinks:
                    drawn.SetPositionAndRotation(effect.From, effect.Facing);
                    drawn.localScale = new Vector3(effect.FullScale.x * (1f - t), effect.FullScale.y * (1f - t), effect.FullScale.z);
                    fade = 1f - (t * 0.5f);
                    break;

                default:
                    drawn.SetPositionAndRotation(effect.From, effect.Facing);
                    drawn.localScale = new Vector3(
                        effect.FullScale.x * (1f - (t * 0.7f)),
                        effect.FullScale.y * (1f - (t * 0.7f)),
                        effect.FullScale.z);
                    fade = 1f - t;
                    dissolve = t * t;
                    break;
            }

            if (effect.Renderer == null)
            {
                if (!visible)
                {
                    drawn.localScale = Vector3.zero;
                }

                return;
            }

            effect.Renderer.enabled = visible;

            if (visible && _glow != null)
            {
                GlowPaint.Paint(effect.Renderer, effect.Colour, fade, dissolve, seconds, effect.Gravity, shrink);
            }
        }

        private int Drawn(Piece piece) => _drawn.TryGetValue(piece, out int count) ? count : 0;

        private Transform Take(Piece piece)
        {
            if (_idle.TryGetValue(piece, out Stack<Transform> idle) && idle.Count > 0)
            {
                Transform reused = idle.Pop();
                reused.gameObject.SetActive(true);

                return reused;
            }

            return Make(piece);
        }

        private Mesh MeshFor(Piece piece)
        {
            switch (piece)
            {
                case Piece.Tracer:
                case Piece.LongShot:
                    return VfxLibrary.Box;
                case Piece.MuzzleFlash:
                case Piece.MortarBurst:
                case Piece.Smite:
                    return VfxLibrary.Flare;
                case Piece.Spark:
                    return VfxLibrary.Shards;
                case Piece.Debris:
                    return VfxLibrary.Debris;
                case Piece.MagicBolt:
                    return VfxLibrary.Orb;
                case Piece.Streak:
                    return VfxLibrary.Streak;
                case Piece.Slash:
                case Piece.Cleave:
                    return VfxLibrary.Slash;
                case Piece.HexPlates:
                    return VfxLibrary.Hex;
                case Piece.WardDome:
                    return VfxLibrary.Dome;
                case Piece.FrostSpikes:
                    return VfxLibrary.Spikes;
                case Piece.Motes:
                    return VfxLibrary.Motes;
                case Piece.Smoke:
                    return VfxLibrary.Smoke;
                case Piece.BubbleRing:
                case Piece.SlowRing:
                case Piece.GroundShock:
                case Piece.TowerGlow:
                case Piece.ConsecrationLight:
                case Piece.HasteRing:
                case Piece.Shockwave:
                    return VfxLibrary.Ring;
            }

            if (_meshes.TryGetValue(piece, out Mesh built))
            {
                return built;
            }

            Mesh made = piece == Piece.ArmourStrip
                ? EffectMeshes.BrokenRing(
                    _look.ArmourStripSides,
                    _look.ArmourStripBandFraction * EffectMeshes.OuterRadius,
                    _look.ArmourStripThickness)
                : EffectMeshes.Knife(
                    _look.KnifeBladeWidthFraction,
                    _look.KnifeGuardFraction,
                    _look.KnifeThicknessFraction);

            _meshes[piece] = made;

            return made;
        }

        private Transform Make(Piece piece)
        {
            if (_host == null)
            {
                var host = new GameObject("Decorations");
                host.transform.SetParent(_parent, worldPositionStays: false);
                _host = host.transform;
            }

            if (_models.TryGetValue(piece, out GameObject model) && model != null)
            {
                GameObject holder = GlowPaint.Model(_host, model, 1f);
                holder.name = piece.ToString();
                return holder.transform;
            }

            MeshRenderer renderer = GlowPaint.Piece(_host, piece.ToString(), MeshFor(piece), MaterialFor(piece));

            return renderer.transform;
        }

        private void Retire(Effect effect)
        {
            if (effect.Transform == null)
            {
                return;
            }

            effect.Transform.gameObject.SetActive(false);

            if (!_idle.TryGetValue(effect.Piece, out Stack<Transform> idle))
            {
                idle = new Stack<Transform>();
                _idle[effect.Piece] = idle;
            }

            idle.Push(effect.Transform);
        }

        private enum Motion
        {
            Stays,
            Shrinks,
            Expands,
            Bursts,
            Grows,
            Travels,
            Trails,
            Swings,
        }

        private struct Effect
        {
            public Transform Transform;

            public MeshRenderer Renderer;

            public Vector3 FullScale;

            public int Lifetime;

            public int Elapsed;

            public int Delay;

            public Piece Piece;

            public Motion Motion;

            public Vector3 From;

            public Vector3 To;

            public Quaternion Facing;

            public int Flight;

            public float Arc;

            public float Spin;

            public float Start;

            public float Gravity;

            public Color Colour;
        }
    }
}
