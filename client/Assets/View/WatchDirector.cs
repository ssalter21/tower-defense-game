using System;
using UnityEngine;

namespace View
{
    [DisallowMultipleComponent]
    public sealed class WatchDirector : MonoBehaviour
    {
        private PlaybackController _playback;

        private OrbitCameraRig _rig;

        private RoutePath _route;

        private bool _moved;

        public WatchPlan Plan { get; private set; }

        public bool Directing { get; private set; }

        public bool Shakes { get; set; } = true;

        public event Action<bool> DirectingChanged;

        public static WatchDirector Build(
            Transform parent,
            PlaybackController playback,
            WatchPlan plan,
            OrbitCameraRig rig,
            RoutePath route,
            bool directing)
        {
            if (parent == null) throw new ArgumentNullException(nameof(parent));
            if (playback == null) throw new ArgumentNullException(nameof(playback));
            if (plan == null) throw new ArgumentNullException(nameof(plan));
            if (rig == null) throw new ArgumentNullException(nameof(rig));
            if (route == null) throw new ArgumentNullException(nameof(route));

            var host = new GameObject("WatchDirector");
            host.transform.SetParent(parent, worldPositionStays: false);

            var director = host.AddComponent<WatchDirector>();
            director._playback = playback;
            director.Plan = plan;
            director._rig = rig;
            director._route = route;
            director.Directing = directing;
            rig.Steered += director.Yield;

            return director;
        }

        public void Direct(bool directing)
        {
            if (Directing == directing)
            {
                return;
            }

            Directing = directing;
            DirectingChanged?.Invoke(directing);
        }

        public Vector3 TargetPivot =>
            Plan.HasSubjectAt(_playback.Tick)
                ? _route.PointAt(Plan.SubjectAt(_playback.Tick), 0f)
                : _rig.FramedPivot;

        public float TargetDistance =>
            Plan.HasSubjectAt(_playback.Tick)
                ? _rig.FramedDistance * SceneFraming.CameraDirectedCloser
                : _rig.FramedDistance;

        public static Vector3 ShakeOf(WatchPlan plan, int tick, float alpha, float distance)
        {
            float strength = plan.ShakeAt(tick, alpha);

            if (strength <= 0f)
            {
                return Vector3.zero;
            }

            float age = plan.TicksSinceLeak(tick, alpha);
            float size = SceneFraming.CameraShakeShare * distance * strength;

            return new Vector3(Mathf.Sin(age * 2.9f) * size, Mathf.Sin((age * 2.3f) + 1.3f) * size, 0f);
        }

        public void Follow(float seconds)
        {
            if (Directing)
            {
                _rig.Glide(TargetPivot, TargetDistance, seconds);
                _moved = true;
            }

            _rig.Shake = Shakes ? ShakeOf(Plan, _playback.Tick, _playback.Alpha, _rig.Distance) : Vector3.zero;
        }

        private void Yield() => Direct(false);

        private void LateUpdate() => Follow(Time.unscaledDeltaTime);

        private void OnEnable()
        {
            if (_rig != null)
            {
                _rig.Steered += Yield;
            }
        }

        private void OnDisable()
        {
            if (_rig == null)
            {
                return;
            }

            _rig.Steered -= Yield;
            _rig.Shake = Vector3.zero;

            if (_moved && Directing)
            {
                _rig.ResetView();
            }
        }
    }
}
