using System;
using UnityEngine;

namespace CreatureGame.Battle
{
    /// <summary>
    /// The creature's action bar: a few points that refill over time and pay for commands, so the
    /// player can't fire orders back to back. A command can only be issued once the bar holds its
    /// cost, and never with less than one full point, even a free one. Obeying spends the full
    /// cost, rebelling half of it, ignoring nothing. Cheering makes the bar refill faster for a
    /// while. Times are passed in so this can be tested without a running game.
    /// </summary>
    [Serializable]
    public class ActionPoints
    {
        [SerializeField, Min(1), Tooltip("Sections on the bar.")]
        int max = 5;

        [SerializeField, Min(0f), Tooltip("Points the bar holds when the fight starts.")]
        float startPoints = 2f;

        [SerializeField, Min(0f), Tooltip("Points refilled per second.")]
        float refillPerSecond = 0.4f;

        [SerializeField, Min(0f), Tooltip("Cheer!: share faster the bar refills while it lasts (0.25 = 25% faster).")]
        float cheerBoost = 0.25f;

        [SerializeField, Min(0f), Tooltip("Cheer!: how long the faster refill lasts, in seconds.")]
        float cheerSeconds = 5f;

        [SerializeField, Min(0f), Tooltip("Cheer!: points it costs.")]
        float cheerCost = 1f;

        /// <summary>Even a free command needs this much on the bar for the creature to listen.</summary>
        public const float MinimumToCommand = 1f;

        [NonSerialized] float points = -1f;
        [NonSerialized] float cheerUntil = float.NegativeInfinity;

        public int Max => max;
        public float Current => points < 0f ? Mathf.Min(startPoints, max) : points;
        public float Fill => Current / max;
        public float CheerCost => cheerCost;
        public float CheerSeconds => cheerSeconds;

        public bool IsCheered(float now) => now < cheerUntil;
        public float CheerRemaining(float now) => Mathf.Max(0f, cheerUntil - now);

        /// <summary>Points refilled per second right now, with any cheer.</summary>
        public float RefillRate(float now) => refillPerSecond * (IsCheered(now) ? 1f + cheerBoost : 1f);

        /// <summary>Points the bar must hold to issue this command: its cost, but never under one.</summary>
        public static float Required(CommandDefinition command) => Mathf.Max(command.ActionCost, MinimumToCommand);

        public bool CanAfford(CommandDefinition command) => Current >= Required(command) - 1e-4f;

        public bool CanCheer(float now) => Current >= Mathf.Max(cheerCost, MinimumToCommand) - 1e-4f;

        /// <summary>What a command costs once the creature has answered it.</summary>
        public static float CostFor(CommandDefinition command, CommandOutcome outcome) => outcome switch
        {
            CommandOutcome.Obeyed => command.ActionCost,
            CommandOutcome.Rebelled => command.ActionCost * 0.5f,
            _ => 0f,
        };

        public void Tick(float deltaSeconds, float now)
        {
            if (deltaSeconds > 0f)
                points = Mathf.Min(max, Current + RefillRate(now) * deltaSeconds);
        }

        public void Spend(float amount)
        {
            if (amount > 0f)
                points = Mathf.Max(0f, Current - amount);
        }

        /// <summary>Spends the cheer's cost and starts (or restarts) the faster refill. False if the bar is too low.</summary>
        public bool TryCheer(float now)
        {
            if (!CanCheer(now))
                return false;
            Spend(cheerCost);
            cheerUntil = now + cheerSeconds;
            return true;
        }

        public void Reset()
        {
            points = Mathf.Min(startPoints, max);
            cheerUntil = float.NegativeInfinity;
        }

        public void Set(float value) => points = Mathf.Clamp(value, 0f, max);
    }
}
