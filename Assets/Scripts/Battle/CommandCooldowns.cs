using System.Collections.Generic;
using UnityEngine;

namespace CreatureGame.Battle
{
    /// <summary>
    /// Per-command cooldowns plus a short shared lockout after any command, so commands can't be
    /// mashed back to back. Times are passed in so this can be tested without a running game.
    /// </summary>
    public class CommandCooldowns
    {
        readonly Dictionary<string, float> readyAt = new();
        float globalReadyAt;

        /// <summary>Seconds every command is blocked after any command is issued. 0 disables it.</summary>
        public float GlobalLockout { get; set; }

        public bool IsReady(string commandId, float now) => Remaining(commandId, now) <= 0f;

        public float Remaining(string commandId, float now)
        {
            readyAt.TryGetValue(commandId, out float commandReadyAt);
            return Mathf.Max(0f, Mathf.Max(globalReadyAt, commandReadyAt) - now);
        }

        public bool IsGlobalReady(float now) => now >= globalReadyAt;

        public void Trigger(string commandId, float cooldownSeconds, float now)
        {
            readyAt[commandId] = now + cooldownSeconds;
            TriggerGlobal(now);
        }

        /// <summary>Starts only the shared lockout, for actions that aren't a regular command.</summary>
        public void TriggerGlobal(float now) => globalReadyAt = now + GlobalLockout;

        public void Clear()
        {
            readyAt.Clear();
            globalReadyAt = 0f;
        }
    }
}
