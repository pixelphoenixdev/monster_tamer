using UnityEngine;
using UnityEngine.InputSystem;

namespace CreatureGame.Battle
{
    /// <summary>
    /// The player's trainer during a battle, with the aiming arrow used to throw items. Starts at
    /// the middle of the screen's left edge and walks the border with WASD / arrow keys: up and
    /// down the sides, along the top and bottom. Built in code so no scene needs wiring.
    /// </summary>
    public class BattleTrainer : MonoBehaviour
    {
        const float ScreenX = 0.05f;
        const float ArrowHeadLength = 0.45f;
        const float ArrowWidth = 0.12f;
        const float ThrowLungeSeconds = 0.15f;
        static readonly Color BodyColor = new(0.85f, 0.62f, 0.35f);
        static readonly Color HeadColor = new(0.98f, 0.86f, 0.72f);
        static readonly Color ArrowColor = new(1f, 0.9f, 0.3f, 0.85f);

        const float WalkSpeed = 6f;
        // Keeps the whole figure on screen at the top and bottom edges.
        const float EdgeMargin = 0.75f;
        const float OnEdge = 1e-3f;

        Transform figure;
        SpriteRenderer shaft;
        SpriteRenderer head;
        float thrownAt = float.NegativeInfinity;
        Vector2 thrownDirection;
        // Where on the border track the trainer stands, relative to the camera's centre.
        Vector2 offset = new(float.NegativeInfinity, 0f);

        /// <summary>The trainer in the current battle, if there is one. Come! runs back to them.</summary>
        public static BattleTrainer Current { get; private set; }

        void OnEnable() => Current = this;

        void OnDisable()
        {
            if (Current == this)
                Current = null;
        }

        /// <summary>Where on the screen's border the trainer stands, relative to the camera's centre.</summary>
        public Vector2 TrackOffset => offset;

        /// <summary>Where thrown items leave from: the hand on the side facing the arena.</summary>
        public Vector2 HandPosition => (Vector2)transform.position
            + new Vector2(offset.x > OnEdge ? -0.35f : 0.35f, 0.25f);

        /// <summary>
        /// Half the size of the rectangle the trainer walks around: the screen's side margins
        /// left and right, just inside the top and bottom edges.
        /// </summary>
        static Vector2 TrackHalfExtents(Camera camera)
        {
            float halfHeight = Mathf.Max(0f, camera.orthographicSize - EdgeMargin);
            float halfWidth = camera.orthographicSize * camera.aspect * (1f - 2f * ScreenX);
            return new Vector2(halfWidth, halfHeight);
        }

        public static BattleTrainer Create()
        {
            var go = new GameObject("BattleTrainer");
            var trainer = go.AddComponent<BattleTrainer>();

            trainer.figure = new GameObject("Figure").transform;
            trainer.figure.SetParent(go.transform, false);
            Part(trainer.figure, "Body", BattleFx.Square, BodyColor, new Vector2(0f, -0.15f), new Vector2(0.55f, 0.8f), 9);
            Part(trainer.figure, "Head", BattleFx.Dot, HeadColor, new Vector2(0f, 0.5f), new Vector2(0.45f, 0.45f), 10);

            trainer.shaft = Part(go.transform, "ArrowShaft", BattleFx.Square, ArrowColor, Vector2.zero, Vector2.one, BattleFx.SortingOrder + 2);
            trainer.head = Part(go.transform, "ArrowHead", BattleFx.Triangle, ArrowColor, Vector2.zero, Vector2.one, BattleFx.SortingOrder + 2);
            trainer.HideAim();
            trainer.LateUpdate();
            return trainer;
        }

        static SpriteRenderer Part(Transform parent, string name, Sprite sprite, Color color, Vector2 position, Vector2 scale, int order)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = position;
            go.transform.localScale = new Vector3(scale.x, scale.y, 1f);
            var renderer = go.AddComponent<SpriteRenderer>();
            renderer.sprite = sprite;
            renderer.color = color;
            renderer.sortingOrder = order;
            return renderer;
        }

        void Update()
        {
            var keyboard = Keyboard.current;
            if (keyboard == null)
                return;

            var input = Vector2.zero;
            if (keyboard.wKey.isPressed || keyboard.upArrowKey.isPressed) input.y += 1f;
            if (keyboard.sKey.isPressed || keyboard.downArrowKey.isPressed) input.y -= 1f;
            if (keyboard.dKey.isPressed || keyboard.rightArrowKey.isPressed) input.x += 1f;
            if (keyboard.aKey.isPressed || keyboard.leftArrowKey.isPressed) input.x -= 1f;
            Walk(input, Time.deltaTime);
        }

        /// <summary>
        /// Walks along the border: up and down the sides, left and right along the top and
        /// bottom. At a corner either way works; one axis is taken at a time so a diagonal
        /// can't cut into the arena.
        /// </summary>
        public void Walk(Vector2 input, float deltaTime)
        {
            var camera = Camera.main;
            if (camera == null)
                return;
            Vector2 half = TrackHalfExtents(camera);
            offset = SnapToTrack(offset, half);
            float step = WalkSpeed * deltaTime;

            if (input.y != 0f && half.x - Mathf.Abs(offset.x) <= OnEdge)
                offset.y = Mathf.Clamp(offset.y + Mathf.Sign(input.y) * step, -half.y, half.y);
            if (input.x != 0f && half.y - Mathf.Abs(offset.y) <= OnEdge)
                offset.x = Mathf.Clamp(offset.x + Mathf.Sign(input.x) * step, -half.x, half.x);
        }

        /// <summary>Moves a point onto the nearest edge of the track.</summary>
        static Vector2 SnapToTrack(Vector2 point, Vector2 half)
        {
            point = new Vector2(Mathf.Clamp(point.x, -half.x, half.x), Mathf.Clamp(point.y, -half.y, half.y));
            float toSide = half.x - Mathf.Abs(point.x);
            float toTopOrBottom = half.y - Mathf.Abs(point.y);
            if (toSide <= toTopOrBottom)
                point.x = point.x < 0f ? -half.x : half.x;
            else
                point.y = point.y < 0f ? -half.y : half.y;
            return point;
        }

        void LateUpdate()
        {
            // Follows the camera, so the track stays on the screen's edges even if it moves.
            var camera = Camera.main;
            if (camera != null)
            {
                offset = SnapToTrack(offset, TrackHalfExtents(camera));
                Vector2 center = camera.transform.position;
                transform.position = new Vector3(center.x + offset.x, center.y + offset.y, 0f);
            }

            // A small lean into each throw.
            float since = Time.time - thrownAt;
            figure.localPosition = since < ThrowLungeSeconds
                ? (Vector3)(thrownDirection * (0.2f * (1f - since / ThrowLungeSeconds)))
                : Vector3.zero;
        }

        /// <summary>Points the arrow from the trainer's hand to a world position.</summary>
        public void ShowAim(Vector2 target)
        {
            Vector2 origin = HandPosition;
            Vector2 toTarget = target - origin;
            float length = Mathf.Max(toTarget.magnitude, ArrowHeadLength + 0.3f);
            Vector2 direction = toTarget.sqrMagnitude > 1e-4f ? toTarget.normalized : Vector2.right;
            var rotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg - 90f);

            float shaftLength = length - ArrowHeadLength;
            shaft.transform.SetPositionAndRotation(origin + direction * (shaftLength / 2f), rotation);
            shaft.transform.localScale = new Vector3(ArrowWidth, shaftLength, 1f);
            head.transform.SetPositionAndRotation(origin + direction * shaftLength, rotation);
            head.transform.localScale = new Vector3(ArrowHeadLength * 0.9f, ArrowHeadLength, 1f);

            shaft.enabled = head.enabled = true;
        }

        public void HideAim() => shaft.enabled = head.enabled = false;

        public void PlayThrow(Vector2 direction)
        {
            thrownAt = Time.time;
            thrownDirection = direction.normalized;
        }
    }
}
