using System.Collections.Generic;
using CreatureGame.Base;
using CreatureGame.Core;
using CreatureGame.Creatures;
using UnityEngine;

namespace CreatureGame.Battle
{
    public static class CaptureCalculator
    {
        /// <summary>0-1: how far past a threshold a meter has fallen. 0 while it's still above it.</summary>
        static float Below(float fraction, float threshold) =>
            fraction > threshold ? 0f : threshold > 0f ? 1f - fraction / threshold : 1f;

        /// <summary>
        /// How catchable a target is right now, 0-1 (GDD §7). Two ways to get there: beat it down,
        /// or run it out of Stamina — a creature that has spent everything swinging at you is
        /// catchable even without a scratch on it, which makes a long defensive fight a real tactic.
        /// Exhaustion counts for a little less than injury, so it's the slower road, not a free one.
        /// </summary>
        public static float Openness(float hpFraction, float staminaFraction, BaseRules rules) => Mathf.Max(
            Below(hpFraction, rules.captureHpThreshold),
            rules.captureTiredWeight * Below(staminaFraction, rules.captureStaminaThreshold));

        /// <summary>True once either meter has fallen far enough for a throw to be worth anything.</summary>
        public static bool IsOpen(float hpFraction, float staminaFraction, BaseRules rules) =>
            hpFraction <= rules.captureHpThreshold || staminaFraction <= rules.captureStaminaThreshold;

        /// <summary>
        /// Capture chance against a target in this state, with this species' stubbornness and this
        /// ball. Zero until the creature is hurt or flagging, then rising steeply.
        /// </summary>
        /// <param name="speciesRate">The target species' <see cref="CreatureSpeciesDefinition.CaptureRate"/>.</param>
        /// <param name="ballMultiplier">The thrown ball's <see cref="CaptureBallDefinition.CaptureMultiplier"/>.</param>
        public static float Chance(float hpFraction, float staminaFraction, BaseRules rules,
            float speciesRate = 1f, float ballMultiplier = 1f)
        {
            if (!IsOpen(hpFraction, staminaFraction, rules))
                return 0f;

            float chance = rules.captureBaseChance
                + rules.captureWeakenedBonus * Openness(hpFraction, staminaFraction, rules);
            return Mathf.Clamp01(chance * speciesRate * ballMultiplier);
        }
    }

    /// <summary>
    /// The first half of capturing (GDD §7): weaken a wild creature in battle, then try to take
    /// it home. The taming half happens at the base, through ordinary care. Balls are thrown from
    /// the battle item menu (<see cref="BattleItemMenu"/>).
    /// </summary>
    public class CaptureController : MonoBehaviour
    {
        [SerializeField] Combatant target;
        [SerializeField, Tooltip("Ring drawn around a creature as it's caught.")] Sprite flashSprite;

        GameSession session;
        CaptureBallDefinition selectedBall;

        public Combatant Target => target;
        public bool CanAttempt => session != null && target != null && !target.IsDead && target.Species != null && ChanceNow > 0f;

        /// <summary>The odds with the ball currently selected.</summary>
        public float ChanceNow => ChanceWith(SelectedBall);

        /// <summary>Every kind of ball in the game, plainest first, whether or not any are in stock.</summary>
        public IReadOnlyList<CaptureBallDefinition> BallKinds => session != null
            ? (IReadOnlyList<CaptureBallDefinition>)session.BaseRules.captureBalls
            : System.Array.Empty<CaptureBallDefinition>();

        /// <summary>
        /// The ball that will be thrown. Defaults to the plainest one still in stock, so the good
        /// ones are spent deliberately rather than by forgetting to change it back.
        /// </summary>
        public CaptureBallDefinition SelectedBall
        {
            get
            {
                if (selectedBall != null && CountOf(selectedBall) > 0)
                    return selectedBall;

                foreach (var ball in BallKinds)
                    if (CountOf(ball) > 0)
                        return ball;
                return selectedBall;
            }
            set => selectedBall = value;
        }

        /// <summary>Set when the last attempt succeeded or failed, for the overlay.</summary>
        public string LastResult { get; private set; }

        /// <summary>Raised with the creature just caught.</summary>
        public event System.Action<Combatant> Captured;

        /// <summary>
        /// Sparring brings a fresh opponent back after a catch. Off for a world fight, where
        /// catching the enemy ends the fight.
        /// </summary>
        public bool ReviveAfterCapture { get; set; } = true;

        void Start() => session = GameSession.Instance;

        /// <summary>Points at whatever wild creature is in front of us now.</summary>
        public void SetTarget(Combatant newTarget)
        {
            target = newTarget;
            LastResult = null;
        }

        public int CountOf(CaptureBallDefinition ball) =>
            session != null && ball != null ? session.Base.CaptureBallCount(ball) : 0;

        /// <summary>The odds against the current target with a particular ball.</summary>
        public float ChanceWith(CaptureBallDefinition ball)
        {
            if (session == null || target == null || target.Species == null)
                return 0f;

            return CaptureCalculator.Chance(target.HpFraction, target.StaminaFraction, session.BaseRules,
                target.Species.CaptureRate, ball != null ? ball.CaptureMultiplier : 1f);
        }

        /// <summary>Capture balls left in the stores, of every kind.</summary>
        public int BallsLeft => session != null ? session.Base.CaptureBalls : 0;

        /// <summary>True when there's a wild creature here that could be caught at all.</summary>
        public bool HasCatchableTarget => session != null && target != null && !target.IsDead && target.Species != null;

        /// <summary>Throws the selected ball.</summary>
        public bool TryCapture() => TryCapture(SelectedBall);

        /// <summary>Throws this particular ball.</summary>
        public bool TryCapture(CaptureBallDefinition ball)
        {
            if (!HasCatchableTarget)
            {
                LastResult = "There's nothing here to catch.";
                return false;
            }

            float chance = ChanceWith(ball);
            if (chance <= 0f)
            {
                LastResult = "Too strong still. Wear it down, or run it out of stamina.";
                return false;
            }

            // A ball is spent whether or not it holds, so a throw is a real decision.
            if (!session.Base.TryUseCaptureBall(ball))
            {
                LastResult = NoneLeftMessage(ball);
                return false;
            }

            return Roll(ball, chance);
        }

        public static string NoneLeftMessage(CaptureBallDefinition ball) => ball != null
            ? $"No {ball.DisplayName.ToLowerInvariant()}s left. Craft some from capture crystals (the shop sells them)."
            : "No capture balls left. Craft some from capture crystals (the shop sells them).";

        /// <summary>
        /// A ball that was already paid for (thrown by hand) has just hit the target. Rolls the
        /// capture at the target's state now.
        /// </summary>
        public bool TryCaptureLanded(CaptureBallDefinition ball)
        {
            if (!HasCatchableTarget)
            {
                LastResult = "The ball bounced off. There's nothing here to catch.";
                return false;
            }
            float chance = ChanceWith(ball);
            if (chance <= 0f)
            {
                LastResult = $"Too strong still: it shrugged the {ball.DisplayName.ToLowerInvariant()} off. Wear it down first.";
                return false;
            }
            return Roll(ball, chance);
        }

        bool Roll(CaptureBallDefinition ball, float chance)
        {
            if (Random.value >= chance)
            {
                LastResult = $"It shook loose, and the {ball.DisplayName.ToLowerInvariant()}'s gone. ({chance:P0}, {CountOf(ball)} left)";
                return false;
            }

            var captured = session.Base.AddCaptured(target.Species, target.Species.DisplayName);
            LastResult = $"Caught {captured.Name}! It'll need looking after before it works properly.";

            var color = target.Species.Color;
            CaptureFlash.Play(target.transform.position, flashSprite, new Color(color.r, color.g, color.b, 0.9f), $"Caught {captured.Name}!");

            Captured?.Invoke(target);
            if (ReviveAfterCapture)
                target.Revive(target.Position);
            else
                target.gameObject.SetActive(false); // taken home: gone from the fight
            return true;
        }
    }
}
