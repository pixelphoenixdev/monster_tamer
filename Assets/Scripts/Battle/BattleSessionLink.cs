using System.Collections;
using CreatureGame.Core;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace CreatureGame.Battle
{
    /// <summary>
    /// Connects the arena to the <see cref="GameSession"/>. It brings in the raised creature
    /// (stats with food buffs and its condition, HP carried over, Fatigue-capped Stamina, known commands) and pauses
    /// the clock. On leaving it hands the results back to the care loop and returns to the base.
    /// </summary>
    public class BattleSessionLink : MonoBehaviour
    {
        [SerializeField] BattleCommander commander;
        [SerializeField] ArenaDirector director;
        [SerializeField] Key leaveKey = Key.Escape;
        [SerializeField, Min(0f)] float knockoutDelay = 1.5f;

        [SerializeField, Tooltip("Sparring at home stops the clock. Out in the world it keeps running.")]
        bool pauseClockWhileHere = true;

        [SerializeField, Tooltip("Off where travel time is already charged, as on an expedition.")]
        bool chargeBattleTime = true;

        GameSession session;
        bool leaving;

        public bool IsLinked => session != null;

        /// <summary>Whether the clock stops for this fight. Set before Start (a world fight keeps it running).</summary>
        public bool PauseClockWhileHere { get => pauseClockWhileHere; set => pauseClockWhileHere = value; }

        /// <summary>Whether the fight's hours are charged on leaving. Off when the clock ran live through it.</summary>
        public bool ChargeBattleTime { get => chargeBattleTime; set => chargeBattleTime = value; }

        /// <summary>Extra hours charged on the way out, e.g. the walk home from an expedition.</summary>
        public System.Func<float> ExtraHoursOnLeave { get; set; }

        /// <summary>
        /// Where to go once the fight's results are in, given whether the creature was knocked
        /// out. Unset, it's home to the base (sparring, expeditions).
        /// </summary>
        public System.Action<bool> LeaveTo { get; set; }

        /// <summary>Raised once as the fight is left, before results are saved, with whether the creature was knocked out.</summary>
        public event System.Action<bool> Leaving;

        /// <summary>Why the last trip ended. Survives the scene change, for debugging.</summary>
        public static string LastLeaveReason { get; private set; }

        void Start()
        {
            session = GameSession.Instance;
            if (session == null)
                return;

            if (pauseClockWhileHere)
                session.Clock.Pause();
            ApplyCreature();
            if (director != null)
                director.RespawnCreature = false;
            commander.Creature.Died += OnKnockedOut;
        }

        void OnDestroy()
        {
            if (session != null && commander != null && commander.Creature != null)
                commander.Creature.Died -= OnKnockedOut;
        }

        void Update()
        {
            var keyboard = Keyboard.current;
            if (session != null && keyboard != null && keyboard[leaveKey].wasPressedThisFrame)
            {
                LastLeaveReason = $"{leaveKey} pressed";
                Leave(knockedOut: false);
            }
        }

        /// <summary>Copies the session creature onto the arena's fighter.</summary>
        public void ApplyCreature()
        {
            var state = session.Creature;
            var fighter = commander.Creature;

            fighter.Stats.CopyFrom(session.Care.BuildBattleStats());
            fighter.StaminaCapFraction = session.Care.StaminaCapFraction;
            fighter.StaminaRegenMultiplier = session.Care.WellnessMultiplier(Creatures.WellnessStat.StaminaRegen);
            fighter.RefillStamina();
            fighter.SetHpFraction(state.HpFraction);
            commander.SetAvailableCommands(state.KnownCommands);

            // The form it has evolved into decides its look, element and skills (GDD §5.2, §6.5).
            if (state.Species != null)
            {
                fighter.SetAppearance(state.Species.Sprite, state.Species.Color);
                if (state.Species.Affinity != null)
                    fighter.Affinity = state.Species.Affinity;
            }
            if (state.EquippedSkills.Count > 0)
                fighter.SetLoadout(fighter.BasicAttack, state.EquippedSkills);
        }

        public void Leave(bool knockedOut)
        {
            if (leaving)
                return;
            leaving = true;
            LastLeaveReason = $"{(knockedOut ? "knocked out" : "walked out")} of {gameObject.scene.name} at {Time.time:0.0}s";

            Leaving?.Invoke(knockedOut);

            var fighter = commander.Creature;
            if (ExtraHoursOnLeave != null)
                session.Clock.AdvanceHours(ExtraHoursOnLeave());
            session.Care.ApplyBattleResult(fighter.Stats, fighter.HpFraction, knockedOut, chargeBattleTime, commander.ObedienceChange);
            session.RecordBattle();
            if (pauseClockWhileHere)
                session.Clock.Resume();
            if (LeaveTo != null)
                LeaveTo(knockedOut);
            else
                SceneManager.LoadScene(SceneNames.Base);
        }

        void OnKnockedOut(Combatant _) => StartCoroutine(LeaveAfterKnockout());

        IEnumerator LeaveAfterKnockout()
        {
            yield return new WaitForSeconds(knockoutDelay);
            Leave(knockedOut: true);
        }
    }
}
