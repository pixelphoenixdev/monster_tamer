using UnityEngine;
using UnityEngine.InputSystem;

namespace CreatureGame.Overworld
{
    /// <summary>
    /// The trainer: the person the player walks around the base and the world as. Moves by
    /// transform, kept inside the area's bounds, with no physics body, so enemies, exits, chests and
    /// beds can all work by plain distance checks.
    /// </summary>
    public class PlayerCharacter : MonoBehaviour
    {
        [SerializeField, Min(0f)] float moveSpeed = 4f;
        [SerializeField, Tooltip("Centre of the walkable area, in world space.")]
        Vector2 boundsCenter;
        [SerializeField, Tooltip("Half size of the walkable area.")]
        Vector2 boundsHalfExtents = new(7.5f, 4.5f);

        /// <summary>The trainer in the loaded scene, if there is one.</summary>
        public static PlayerCharacter Current { get; private set; }

        /// <summary>Off while a menu is open or a scene change is under way.</summary>
        public bool InputEnabled { get; set; } = true;

        public Vector2 Position => transform.position;
        public float MoveSpeed => moveSpeed;
        /// <summary>The way the trainer last walked; down until they move.</summary>
        public Vector2 Facing { get; private set; } = Vector2.down;
        public Rect Bounds => new(boundsCenter - boundsHalfExtents, boundsHalfExtents * 2f);

        void OnEnable() => Current = this;

        void OnDisable()
        {
            if (Current == this)
                Current = null;
        }

        void Update()
        {
            if (!InputEnabled)
                return;
            var keyboard = Keyboard.current;
            if (keyboard == null)
                return;

            var direction = Vector2.zero;
            if (keyboard.wKey.isPressed || keyboard.upArrowKey.isPressed) direction.y += 1f;
            if (keyboard.sKey.isPressed || keyboard.downArrowKey.isPressed) direction.y -= 1f;
            if (keyboard.dKey.isPressed || keyboard.rightArrowKey.isPressed) direction.x += 1f;
            if (keyboard.aKey.isPressed || keyboard.leftArrowKey.isPressed) direction.x -= 1f;
            Move(direction, Time.deltaTime);
        }

        public void SetBounds(Vector2 center, Vector2 halfExtents)
        {
            boundsCenter = center;
            boundsHalfExtents = halfExtents;
            PlaceAt(Position);
        }

        /// <summary>Walks for <paramref name="deltaTime"/> seconds. Diagonals are no faster than straight lines.</summary>
        public void Move(Vector2 direction, float deltaTime)
        {
            if (direction == Vector2.zero)
                return;
            if (direction.sqrMagnitude > 1f)
                direction.Normalize();

            Facing = direction.normalized;
            PlaceAt(Position + direction * moveSpeed * deltaTime);
        }

        /// <summary>Puts the trainer somewhere directly, e.g. at a map's entrance, still inside the bounds.</summary>
        public void PlaceAt(Vector2 position)
        {
            var clamped = Clamp(position, Bounds);
            transform.position = new Vector3(clamped.x, clamped.y, transform.position.z);
        }

        public static Vector2 Clamp(Vector2 position, Rect bounds) => new(
            Mathf.Clamp(position.x, bounds.xMin, bounds.xMax),
            Mathf.Clamp(position.y, bounds.yMin, bounds.yMax));
    }
}
