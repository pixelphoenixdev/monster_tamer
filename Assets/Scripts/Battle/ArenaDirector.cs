using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;

namespace CreatureGame.Battle
{
    /// <summary>
    /// Keeps the prototype arena running: respawns whoever goes down and resets the fight on demand.
    /// </summary>
    public class ArenaDirector : MonoBehaviour
    {
        [SerializeField] BattleCommander commander;
        [SerializeField] Combatant enemy;
        [SerializeField] Transform creatureSpawn;
        [SerializeField] Transform enemySpawn;
        [SerializeField, Min(0f)] float respawnDelay = 2.5f;
        [SerializeField] Key resetKey = Key.R;

        Combatant Creature => commander.Creature;

        /// <summary>Off when the fight belongs to a session: a knocked-out creature goes home instead.</summary>
        public bool RespawnCreature { get; set; } = true;

        /// <summary>Off for a fight with an enemy from the world: beaten, it stays beaten.</summary>
        public bool RespawnEnemy { get; set; } = true;

        public Combatant Enemy => enemy;
        public Vector2 EnemySpawnPoint => enemySpawn.position;

        void OnEnable()
        {
            Creature.Died += OnDied;
            enemy.Died += OnDied;
        }

        void OnDisable()
        {
            Creature.Died -= OnDied;
            enemy.Died -= OnDied;
        }

        void Update()
        {
            var keyboard = Keyboard.current;
            if (keyboard != null && keyboard[resetKey].wasPressedThisFrame)
                ResetArena();
        }

        public void ResetArena()
        {
            StopAllCoroutines();
            Respawn(Creature);
            Respawn(enemy);
            commander.ResetBattleState();
        }

        void OnDied(Combatant combatant)
        {
            if (combatant == Creature && !RespawnCreature)
                return;
            if (combatant == enemy && !RespawnEnemy)
                return;
            StartCoroutine(RespawnAfterDelay(combatant));
        }

        IEnumerator RespawnAfterDelay(Combatant combatant)
        {
            yield return new WaitForSeconds(respawnDelay);
            Respawn(combatant);
        }

        void Respawn(Combatant combatant)
        {
            var spawn = combatant == enemy ? enemySpawn : creatureSpawn;
            combatant.Revive(spawn.position);
            if (combatant.TryGetComponent(out CombatBrain brain))
                brain.ClearOrder();
        }
    }
}
