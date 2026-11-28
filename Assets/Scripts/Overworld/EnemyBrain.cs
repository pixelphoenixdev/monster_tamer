using UnityEngine;

namespace CreatureGame.Overworld
{
    public enum EnemyMode { Roam, Charge }

    /// <summary>
    /// How a wild creature behaves on a map: it ambles about near where it was found, and once
    /// the trainer comes close it charges straight at them, giving up only if they get well
    /// away. Plain logic with its own random source, so it can be tested frame by frame.
    /// </summary>
    public class EnemyBrain
    {
        public float AggroRadius = 3.5f;
        public float LeashRadius = 6.5f;
        public float RoamRadius = 2.5f;
        public float RoamSpeed = 1.2f;
        /// <summary>A little faster than the trainer walks, so running only works with a head start.</summary>
        public float ChargeSpeed = 4.6f;
        public float ContactRadius = 0.6f;

        readonly Vector2 home;
        readonly Rect bounds;
        readonly System.Random rng;
        Vector2 roamTarget;
        float pause;

        public EnemyBrain(Vector2 start, Rect bounds, System.Random rng)
        {
            home = start;
            this.bounds = bounds;
            this.rng = rng;
            Position = start;
            roamTarget = start;
        }

        public Vector2 Position { get; private set; }
        public EnemyMode Mode { get; private set; } = EnemyMode.Roam;
        /// <summary>Close enough to the trainer to count as touching them this tick.</summary>
        public bool Touching { get; private set; }

        /// <summary>
        /// One step of behaviour. <paramref name="trainer"/> is null when the trainer can't be
        /// chased (not on the map, busy in a menu, or just back from a fight).
        /// </summary>
        public void Tick(float deltaTime, Vector2? trainer)
        {
            float distance = trainer.HasValue ? Vector2.Distance(Position, trainer.Value) : float.MaxValue;

            if (Mode == EnemyMode.Roam && distance <= AggroRadius)
                Mode = EnemyMode.Charge;
            else if (Mode == EnemyMode.Charge && distance > LeashRadius)
            {
                Mode = EnemyMode.Roam;
                roamTarget = Position;
            }

            if (Mode == EnemyMode.Charge)
                Position = Clamp(Vector2.MoveTowards(Position, trainer.Value, ChargeSpeed * deltaTime));
            else
                Roam(deltaTime);

            Touching = trainer.HasValue && Vector2.Distance(Position, trainer.Value) <= ContactRadius;
        }

        void Roam(float deltaTime)
        {
            if (Vector2.Distance(Position, roamTarget) > 0.01f)
            {
                Position = Vector2.MoveTowards(Position, roamTarget, RoamSpeed * deltaTime);
                return;
            }

            // Linger a moment at each spot, then wander somewhere else near home.
            if (pause > 0f)
            {
                pause -= deltaTime;
                return;
            }
            pause = 0.5f + (float)rng.NextDouble() * 1.5f;
            float angle = (float)rng.NextDouble() * Mathf.PI * 2f;
            float reach = (float)rng.NextDouble() * RoamRadius;
            roamTarget = Clamp(home + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * reach);
        }

        Vector2 Clamp(Vector2 point) => PlayerCharacter.Clamp(point, bounds);
    }
}
