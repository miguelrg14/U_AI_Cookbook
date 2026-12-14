// Miguel Rodríguez Gallego
using UnityEngine;

namespace AICookbook.Shared
{
    /// <summary>
    ///     Billboard: keeps this object (an icon, a world-space canvas) turned towards the camera, so it reads the same
    ///     from any angle and however its agent is rotated.
    /// </summary>
    public class FaceCamera : MonoBehaviour
    {
        [Tooltip("Moves the object this far towards the camera, so a nearby wall does not cut it")]
        public float pullTowardsCamera = 1f;

        Camera cam;
        Vector3 localPosition;

        void Awake() => localPosition = transform.localPosition;

        void LateUpdate()
        {
            if (cam == null || !cam.isActiveAndEnabled) cam = Camera.main;
            if (cam == null) return;

            transform.rotation = cam.transform.rotation;
            if (transform.parent != null)
                transform.position = transform.parent.TransformPoint(localPosition) - cam.transform.forward * pullTowardsCamera;
        }
    }
}
