using UnityEngine;
using UnityEngine.InputSystem;

namespace ReturnToEarth
{
    internal sealed class FirstPersonView : MonoBehaviour
    {
        [SerializeField] private Transform eyes;
        [SerializeField] private GameObject reticle;
        [SerializeField] private float sensitivity = .13f;

        private float pitch;
        public bool Captured => Cursor.lockState == CursorLockMode.Locked;
        public Ray Aim => new Ray(eyes.position, eyes.forward);

        private void Awake() => pitch = Mathf.DeltaAngle(0, eyes.localEulerAngles.x);

        public void Capture(bool capture)
        {
            Cursor.lockState = capture ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !capture;
            if (reticle) reticle.SetActive(capture);
        }

        public Vector3 ReadWalk()
        {
            if (!Captured || !Application.isFocused) return Vector3.zero;

            if (Mouse.current != null)
            {
                Vector2 look = Mouse.current.delta.ReadValue() * sensitivity;
                transform.Rotate(0, look.x, 0);
                pitch = Mathf.Clamp(pitch - look.y, -80, 82);
                eyes.localRotation = Quaternion.Euler(pitch, 0, 0);
            }

            Keyboard keys = Keyboard.current;
            if (keys == null) return Vector3.zero;
            var move = new Vector3(keys.dKey.ReadValue() - keys.aKey.ReadValue(), 0,
                keys.wKey.ReadValue() - keys.sKey.ReadValue());
            return transform.TransformDirection(Vector3.ClampMagnitude(move, 1));
        }

        private void OnDisable() => Capture(false);
    }
}
