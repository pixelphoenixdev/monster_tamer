using System;
using UnityEngine;

namespace CreatureGame.Overworld
{
    /// <summary>
    /// A wild creature roaming a map, driven by an <see cref="EnemyBrain"/>. Its position is
    /// written back to the world state as it moves, so it's where it was when the trainer comes
    /// back from a fight. Touching the trainer raises <see cref="Touched"/> once.
    /// </summary>
    public class OverworldEnemy : MonoBehaviour
    {
        EnemyBrain brain;
        bool touched;

        public EnemyState State { get; private set; }
        public EnemyBrain Brain => brain;

        /// <summary>No chasing before this time (unscaled seconds): a grace period on arrival or after fleeing a fight.</summary>
        public float IgnoreTrainerUntil { get; set; }

        /// <summary>Stops every enemy chasing, for tests that aren't about enemies. Off in play.</summary>
        public static bool FreezeAll { get; set; }

        /// <summary>
        /// Wild creatures only pick a fight with a trainer who has a creature to fight with: not
        /// an egg (it stays home) and not one asleep.
        /// </summary>
        public static bool CreatureCanFight(Creatures.CreatureState creature) =>
            creature.IsAlive && creature.Stage != Creatures.LifeStage.Egg && !creature.IsAsleep;

        /// <summary>Raised the first time it touches the trainer.</summary>
        public event Action<OverworldEnemy> Touched;

        public void Setup(EnemyState state, Rect bounds, System.Random rng)
        {
            State = state;
            brain = new EnemyBrain(state.Position, bounds, rng);
            transform.position = state.Position;
        }

        void Update()
        {
            if (brain == null || FreezeAll)
                return;

            var trainer = PlayerCharacter.Current;
            var session = Core.GameSession.Instance;
            bool canChase = trainer != null && trainer.InputEnabled && Time.unscaledTime >= IgnoreTrainerUntil
                && (session == null || CreatureCanFight(session.Creature));
            brain.Tick(Time.deltaTime, canChase ? trainer.Position : null);

            transform.position = new Vector3(brain.Position.x, brain.Position.y, transform.position.z);
            State.Position = brain.Position;

            if (brain.Touching && !touched)
            {
                touched = true;
                Touched?.Invoke(this);
            }
        }

        void OnGUI()
        {
            var camera = Camera.main;
            if (brain == null || brain.Mode != EnemyMode.Charge || camera == null)
                return;
            Vector3 screen = camera.WorldToScreenPoint(transform.position + new Vector3(0f, 0.6f));
            var style = new GUIStyle(GUI.skin.label) { fontSize = 20, fontStyle = FontStyle.Bold, normal = { textColor = new Color(1f, 0.35f, 0.25f) } };
            GUI.Label(new Rect(screen.x - 5f, Screen.height - screen.y - 24f, 20f, 26f), "!", style);
        }
    }
}
