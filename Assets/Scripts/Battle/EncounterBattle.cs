using System.Collections;
using CreatureGame.Core;
using CreatureGame.Creatures;
using CreatureGame.Overworld;
using UnityEngine;

namespace CreatureGame.Battle
{
    /// <summary>
    /// Turns the arena into a fight with an enemy from the world, when the session has one
    /// pending: the opponent becomes that creature at its strength, it doesn't come back once
    /// beaten, and the clock keeps running as it does out there. When the fight ends it settles
    /// the outcome (<see cref="EncounterOutcome"/>) and sends the trainer on: back to the spot
    /// they were caught after a win, a catch or running away; home after a loss. With nothing
    /// pending the arena is left as the sparring ring it always was.
    /// </summary>
    // Start, not Awake: the fighters must have run their own Awake first (it resets their look and
    // HP). The order puts this Start ahead of the link's, which decides whether the clock stops.
    [DefaultExecutionOrder(-50)]
    public class EncounterBattle : MonoBehaviour
    {
        [SerializeField] ArenaDirector director;
        [SerializeField] BattleSessionLink link;
        [SerializeField] CaptureController capture;
        [SerializeField] BattleDebugOverlay overlay;
        [SerializeField, Min(0f), Tooltip("Seconds to take in a win or a catch before leaving.")]
        float leaveDelay = 1.5f;
        [SerializeField, Min(0f), Tooltip("Seconds the enemy leaves the trainer alone after they run from it.")]
        float fleeGraceSeconds = 2f;

        GameSession session;
        BattleOutcome? decided;

        /// <summary>The world enemy being fought, or null when sparring.</summary>
        public Encounter Encounter { get; private set; }

        public bool IsWorldFight => Encounter != null;

        /// <summary>How the fight ended, once it has.</summary>
        public BattleOutcome? Outcome { get; private set; }

        void Start()
        {
            session = GameSession.Instance;
            Encounter = session != null ? session.PendingEncounter : null;
            if (Encounter == null)
                return;

            var species = session.Content != null ? session.Content.Get<CreatureSpeciesDefinition>(Encounter.speciesId) : null;
            var enemy = director.Enemy;
            if (species == null)
            {
                Debug.LogWarning($"Encounter species '{Encounter.speciesId}' not found; fighting the arena's default opponent.");
            }
            else
            {
                WildCreature.Dress(enemy, species, Encounter.strength * WildCreature.AgeScale(session));
                enemy.Revive(director.EnemySpawnPoint); // full HP and Stamina at the new stats
                if (capture != null)
                    capture.SetTarget(enemy);
                if (overlay != null)
                    overlay.SetEnemy(enemy);
            }

            director.RespawnEnemy = false;
            link.PauseClockWhileHere = false;
            link.ChargeBattleTime = false;
            link.LeaveTo = knockedOut => Settle(knockedOut ? BattleOutcome.Lost : decided ?? BattleOutcome.Fled);

            enemy.Died += OnEnemyDown;
            if (capture != null)
            {
                capture.ReviveAfterCapture = false;
                capture.Captured += OnCaptured;
            }
        }

        void OnDestroy()
        {
            if (director != null && director.Enemy != null)
                director.Enemy.Died -= OnEnemyDown;
            if (capture != null)
                capture.Captured -= OnCaptured;
        }

        void OnEnemyDown(Combatant _) => Decide(BattleOutcome.Won);
        void OnCaptured(Combatant _) => Decide(BattleOutcome.Captured);

        void Decide(BattleOutcome outcome)
        {
            if (decided != null)
                return;
            decided = outcome;
            StartCoroutine(LeaveSoon());
        }

        IEnumerator LeaveSoon()
        {
            yield return new WaitForSeconds(leaveDelay);
            link.Leave(knockedOut: false);
        }

        /// <summary>Applies the outcome and sends the trainer on. Called once, as the link leaves.</summary>
        void Settle(BattleOutcome outcome)
        {
            Outcome = outcome;
            var encounter = Encounter;
            session.PendingEncounter = null;
            string enemyName = director.Enemy != null ? director.Enemy.name : "The wild creature";

            switch (outcome)
            {
                case BattleOutcome.Won:
                {
                    var map = session.Content != null ? session.Content.Get<WorldMapDefinition>(encounter.mapId) : null;
                    var found = EncounterOutcome.ApplyWin(encounter, session.World, map, session.Base.Stock,
                        session.Player, session.LifecycleRules, () => Random.value);
                    Toast.Show(found.Count > 0 ? $"Beat {enemyName}! Took {string.Join(", ", found)}." : $"Beat {enemyName}!");
                    WorldTravel.ReturnTo(encounter.mapId, encounter.returnPosition);
                    break;
                }
                case BattleOutcome.Captured:
                    EncounterOutcome.ApplyCaptured(encounter, session.World);
                    WorldTravel.ReturnTo(encounter.mapId, encounter.returnPosition);
                    break;
                case BattleOutcome.Fled:
                    session.Travel.GraceSeconds = fleeGraceSeconds;
                    Toast.Show("Got away!");
                    WorldTravel.ReturnTo(encounter.mapId, encounter.returnPosition);
                    break;
                default:
                {
                    int lost = EncounterOutcome.ApplyLoss(session.Base, session.Creature, session.Care.Rules);
                    Toast.Show($"{session.Creature.Name} was beaten and limped home injured. Lost {lost} coins.");
                    WorldTravel.GoHome();
                    break;
                }
            }
        }
    }
}
