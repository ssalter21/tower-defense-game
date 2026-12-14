using UnityEngine;

namespace View
{
    [RequireComponent(typeof(AudioListener))]
    public sealed class ListeningCamera : MonoBehaviour
    {
        public static ListeningCamera Current { get; private set; }

        public Camera Camera { get; private set; }

        private void OnEnable()
        {
            Camera = GetComponent<Camera>();
            Current = this;
            SoundDirector.Heard();
        }

        private void OnDisable()
        {
            if (Current == this)
            {
                Current = null;
            }

            SoundDirector.Heard();
        }
    }
}
