using System;
using UnityEngine;

namespace CreatureGame.Battle
{
    /// <summary>
    /// Fills one step per command issued (obeyed or not). When full it can be spent on one
    /// command that is guaranteed to be obeyed (GDD §6).
    /// </summary>
    [Serializable]
    public class CommandMeter
    {
        [SerializeField, Min(1), Tooltip("Commands needed to fill the meter.")]
        int commandsToFill = 5;

        [NonSerialized]
        int charge;

        public int CommandsToFill => commandsToFill;
        public int Charge => charge;
        public float Fill => (float)charge / commandsToFill;
        public bool IsFull => charge >= commandsToFill;

        public void RegisterCommand() => charge = Mathf.Min(charge + 1, commandsToFill);

        public bool TrySpend()
        {
            if (!IsFull)
                return false;

            charge = 0;
            return true;
        }

        public void Reset() => charge = 0;
    }
}
