using UnityEngine;

namespace VerdantRelics
{
    /// <summary>
    /// Moves a layer with the camera by a fraction: factor 1 = glued to camera (sky), 0 = world-locked,
    /// negative = foreground that slides past faster than the world.
    /// </summary>
    [DefaultExecutionOrder(10000)] // after CinemachineBrain moves the camera, so layers never lag a frame
    public class Parallax : MonoBehaviour
    {
        public Transform cam;
        public Vector2 factor = new(0.5f, 0.5f);
        public Vector2 basePosition;

        void LateUpdate()
        {
            if (cam == null) return;
            var c = cam.position;
            transform.position = new Vector3(basePosition.x + c.x * factor.x, basePosition.y + c.y * factor.y, transform.position.z);
        }
    }
}
