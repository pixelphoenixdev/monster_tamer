using UnityEngine;

namespace CreatureGame.Overworld
{
    /// <summary>
    /// Keeps an orthographic camera on the trainer without showing past the edge of the area.
    /// An area smaller than the view on some axis is simply centred on that axis.
    /// </summary>
    [RequireComponent(typeof(Camera))]
    public class CameraFollow : MonoBehaviour
    {
        [SerializeField] Transform target;
        [SerializeField, Tooltip("The area the view must stay inside, in world space.")]
        Rect area = new(-8f, -5f, 16f, 10f);

        Camera view;

        public Transform Target { get => target; set => target = value; }
        public Rect Area { get => area; set => area = value; }

        void Awake() => view = GetComponent<Camera>();

        void LateUpdate()
        {
            if (target == null)
                return;
            var at = Frame(target.position, area, view.orthographicSize, view.aspect);
            transform.position = new Vector3(at.x, at.y, transform.position.z);
        }

        /// <summary>Where the camera should sit to show <paramref name="focus"/> without leaving the area.</summary>
        public static Vector2 Frame(Vector2 focus, Rect area, float orthographicSize, float aspect)
        {
            float halfHeight = orthographicSize;
            float halfWidth = orthographicSize * aspect;
            return new Vector2(
                Axis(focus.x, area.xMin, area.xMax, halfWidth),
                Axis(focus.y, area.yMin, area.yMax, halfHeight));
        }

        static float Axis(float focus, float min, float max, float halfView) =>
            max - min <= halfView * 2f ? (min + max) * 0.5f : Mathf.Clamp(focus, min + halfView, max - halfView);
    }
}
