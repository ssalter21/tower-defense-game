using UnityEngine;

namespace View
{
    [DisallowMultipleComponent]
    public sealed class AmbientClock : MonoBehaviour
    {
        public const string TimeProperty = "_AmbientTime";

        private static readonly int TimeId = Shader.PropertyToID(TimeProperty);

        public static bool IsPinned { get; private set; }

        public static float Seconds => Shader.GetGlobalFloat(TimeId);

        public static void Pin(float seconds)
        {
            IsPinned = true;
            Shader.SetGlobalFloat(TimeId, seconds);
        }

        public static void Release()
        {
            IsPinned = false;
        }

        public static void Write(float seconds)
        {
            if (!IsPinned)
            {
                Shader.SetGlobalFloat(TimeId, seconds);
            }
        }

        private float _started;

        private void OnEnable()
        {
            _started = Time.realtimeSinceStartup;
            Write(0f);
        }

        private void Update()
        {
            Write(Time.realtimeSinceStartup - _started);
        }
    }
}
