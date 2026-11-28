using System.Collections.Generic;
using CreatureGame.Care;
using CreatureGame.Core;
using CreatureGame.Creatures;

namespace CreatureGame.Overworld
{
    /// <summary>
    /// A bed, at the base or out in the world. Using it opens the bed menu with only the ways to
    /// sleep that make sense right now (see <see cref="CareSystem.BedOptions"/>), plus Cancel.
    /// </summary>
    public class Bed : Interactable
    {
        /// <summary>Whose sleep this bed manages. The session's by default; tests supply their own.</summary>
        public CareSystem Care { get; set; }

        CareSystem ActiveCare => Care ?? (GameSession.Instance != null ? GameSession.Instance.Care : null);

        public override string Prompt => "Bed";

        public override bool CanInteract => ActiveCare != null;

        public override void Interact(PlayerCharacter trainer)
        {
            var care = ActiveCare;
            var options = care.BedOptions();
            if (options.Count == 0)
            {
                Toast.Show(care.Creature.IsAsleep ? $"{care.Creature.Name} is already asleep." : $"{care.Creature.Name} can't sleep right now.");
                return;
            }

            var labels = new List<string>();
            foreach (var option in options)
                labels.Add(LabelFor(option, care));

            string title = care.IsSleepy ? $"{care.Creature.Name} is sleepy." : $"Put {care.Creature.Name} to bed?";
            ChoicePrompt.Show(title, labels, index =>
            {
                if (index < 0)
                    return;
                Toast.Show(care.Sleep(options[index]).Message);
            });
        }

        /// <summary>How a bed option reads in a menu, with how long it will take.</summary>
        public static string LabelFor(BedOption option, CareSystem care) => option switch
        {
            BedOption.UntilMorning => $"Sleep until morning ({care.Rules.wakeHour:00}:00)",
            BedOption.UntilRefreshed => $"Sleep until refreshed ({care.HoursOf(option):0.#}h)",
            _ => $"Nap ({care.Rules.napHours:0}h)",
        };
    }
}
