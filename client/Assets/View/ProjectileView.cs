using UnityEngine;

namespace View
{
    /// <summary>
    /// One mortar shell in the air.
    /// </summary>
    /// <remarks>
    /// <para>
    /// <b>A projectile is a real snapshot entity, and that is the point of
    /// having one.</b> The obvious implementation — spawn a particle when a
    /// tower fires and let it fly on its own — produces something that cannot
    /// be scrubbed backwards through, because the event that created it is in
    /// the past and nothing will re-emit it. So the projectile is state, the
    /// snapshot carries it, and only its trail would ever be an event.
    /// </para>
    /// <para>
    /// <b>Homing is free because the simulation never computed a
    /// position.</b> A projectile in the snapshot is a countdown and a
    /// reference to a target. The view draws it somewhere between here and
    /// wherever that target is <i>in the snapshot being drawn right now</i>, so
    /// a creep that moved is tracked without a line of homing code, and a creep
    /// that died is not tracked at all — the projectile simply stopped
    /// appearing, and the pool took its object back by subtraction.
    /// </para>
    /// <para>
    /// <b>Where it comes from is derived, not remembered.</b> The snapshot does
    /// not name the tower that fired a shell, so the view finds it: the tower
    /// of the shell's own type whose release was as many ticks ago as the
    /// shell has been flying, or failing that the nearest one. That is a pure
    /// function of the snapshot, so it scrubs correctly. See ADR-0068.
    /// </para>
    /// </remarks>
    [DisallowMultipleComponent]
    public sealed class ProjectileView : MonoBehaviour
    {
        /// <summary>The shell mesh, once built.</summary>
        public GameObject Model { get; private set; }

        /// <summary>Where the last <see cref="Pose"/> call put it. For tests.</summary>
        public Vector3 LastPosition { get; private set; }

        /// <summary>
        /// Builds the shell: real geometry at a real size, because the camera
        /// orbits freely and anything flat would turn to face it.
        /// </summary>
        /// <param name="radius">
        /// How big across the shell is, in metres. <see cref="MatchTuning"/>'s
        /// own value unless a capture is standing a candidate in front of it —
        /// the shipped 0.16 is about twenty pixels of dark grey crossing a
        /// bright floor at the size the game is played at, which issue #280
        /// says reads as a hole rather than as a shell. Only a capture ever
        /// passes anything else; see <see cref="EffectLook.ProjectileRadius"/>.
        /// </param>
        public void Build(Material material, float radius) => Build(material, radius, null, null);

        public void Build(Material material, float radius, TowerScore score, Material glow)
        {
            if (score == null || glow == null)
            {
                Model = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                Model.name = "Shell";
                Model.transform.SetParent(transform, worldPositionStays: false);
                Model.transform.localScale = Vector3.one * (radius * 2f);
                Destroy(Model.GetComponent<Collider>());
                Model.GetComponent<MeshRenderer>().sharedMaterial = material;
                return;
            }

            _glowing = true;
            Model = new GameObject("Shell");
            Model.transform.SetParent(transform, worldPositionStays: false);

            if (score.Shot != null)
            {
                GlowPaint.Model(Model.transform, score.Shot, score.ShotScale);
                _core = VfxTuning.ShellSmokeColour;
                _trail = VfxTuning.ShellFuseColour;
            }
            else
            {
                MeshRenderer orb = GlowPaint.Piece(Model.transform, "Orb", VfxLibrary.Orb, glow);
                orb.transform.localScale = Vector3.one * VfxTuning.OrbCore;
                GlowPaint.Paint(orb, GlowPaint.Hdr(VfxTuning.OrbColour, VfxTuning.OrbCoreIntensity), 1f);
                MeshRenderer halo = GlowPaint.Piece(Model.transform, "Halo", VfxLibrary.Orb, glow);
                halo.transform.localScale = Vector3.one * VfxTuning.OrbHalo;
                GlowPaint.Paint(halo, GlowPaint.Hdr(VfxTuning.OrbColour, VfxTuning.OrbHaloIntensity), 0.45f);
                _core = VfxTuning.OrbColour;
                _trail = VfxTuning.OrbColour;
            }

            _streak = GlowPaint.Piece(transform, "Streak", VfxLibrary.Streak, glow);
            _puffs = new MeshRenderer[VfxTuning.ShellPuffs];

            for (int puff = 0; puff < _puffs.Length; puff++)
            {
                _puffs[puff] = GlowPaint.Piece(transform, "Puff", VfxLibrary.Orb, glow);
            }
        }

        private bool _glowing;

        public float Presence { get; set; } = 1f;

        private Color _core;

        private Color _trail;

        private MeshRenderer _streak;

        private MeshRenderer[] _puffs;

        public void Pose(Vector3 origin, Vector3 target, float fraction)
        {
            float travelled = Mathf.Clamp01(fraction);
            Vector3 position = Vector3.Lerp(origin, target, travelled);
            position.y += MatchTuning.ProjectileArcBulge * 4f * travelled * (1f - travelled);
            LastPosition = position;
            transform.position = position;
        }

        public void Pose(Vector3 origin, Vector3 target, float fraction, float arc)
        {
            float travelled = Mathf.Clamp01(fraction);
            Vector3 position = Along(origin, target, travelled, arc);
            Vector3 ahead = Along(origin, target, Mathf.Min(1f, travelled + 0.02f), arc) - Along(origin, target, Mathf.Max(0f, travelled - 0.02f), arc);

            LastPosition = position;
            transform.SetPositionAndRotation(position, Quaternion.identity);

            if (!_glowing)
            {
                return;
            }

            Quaternion facing = ahead.sqrMagnitude > 1e-8f ? Quaternion.LookRotation(ahead.normalized, Vector3.up) : Quaternion.identity;
            Model.transform.rotation = facing * Quaternion.AngleAxis(travelled * VfxTuning.ShellSpin, Vector3.forward);
            Model.transform.localScale = Vector3.one * Presence;

            float span = Vector3.Distance(origin, target);
            float length = Mathf.Min(travelled * span, VfxTuning.ShellStreakLength);
            _streak.transform.SetPositionAndRotation(position, facing);
            _streak.transform.localScale = new Vector3(VfxTuning.ShellStreakWidth * Presence, VfxTuning.ShellStreakWidth * Presence, Mathf.Max(0.01f, length));
            GlowPaint.Paint(_streak, GlowPaint.Hdr(_trail, VfxTuning.ShellStreakIntensity), 0.8f);

            for (int puff = 0; puff < _puffs.Length; puff++)
            {
                float behind = travelled - ((puff + 1) * VfxTuning.ShellPuffSpacing);
                MeshRenderer drawn = _puffs[puff];

                if (behind <= 0f)
                {
                    drawn.enabled = false;
                    continue;
                }

                drawn.enabled = true;
                float older = (puff + 1) / (float)_puffs.Length;
                drawn.transform.position = Along(origin, target, behind, arc) + (Vector3.up * (older * 0.25f));
                drawn.transform.localScale = Vector3.one * (Mathf.Lerp(VfxTuning.ShellPuffSmallest, VfxTuning.ShellPuffLargest, older) * Mathf.Sqrt(Presence));
                GlowPaint.Paint(drawn, _core, 1f - older, older * 0.6f);
            }
        }

        public static Vector3 Along(Vector3 origin, Vector3 target, float travelled, float arc)
        {
            Vector3 position = Vector3.Lerp(origin, target, travelled);
            float span = Vector3.Distance(new Vector3(origin.x, 0f, origin.z), new Vector3(target.x, 0f, target.z));
            position.y += arc * span * 4f * travelled * (1f - travelled);
            return position;
        }

        /// <summary>
        /// Where a shell aimed at <paramref name="target"/> starts from: up,
        /// and back along the corridor so it falls at an angle rather than down
        /// a wire.
        /// </summary>
        /// <remarks>
        /// Static and pure, so the caller can compute it from the same route it
        /// used to place the target, and so a test can check the flight without
        /// a game object in it.
        /// </remarks>
        public static Vector3 OriginFor(Vector3 target, Vector3 corridorTangent) =>
            target
            + (Vector3.up * MatchTuning.ProjectileApexHeight)
            - (corridorTangent * (MatchTuning.ProjectileLeadHexes * SimUnits.MetresPerHex));
    }
}
