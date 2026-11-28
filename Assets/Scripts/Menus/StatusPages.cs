using System.Collections.Generic;
using CreatureGame.Base;
using CreatureGame.Battle;
using CreatureGame.Care;
using CreatureGame.Core;
using CreatureGame.Creatures;
using CreatureGame.Overworld;
using UnityEngine;

namespace CreatureGame.Menus
{
    /// <summary>
    /// The pause menu's pages: Character (level, coins), Creature (care bars, stats, commands,
    /// skills), Care (feeding and care actions) and Teach (commands and skill practice). Debug
    /// quality, like the rest of the prototype UI; drawn inside a GUILayout area.
    /// </summary>
    public static class StatusPages
    {
        public enum Page { None, Character, Creature, Care, Teach, Companion }

        /// <summary>What the last Care or Teach button did, shown at the top of the page.</summary>
        static (string text, bool ok)? lastResult;

        /// <summary>Forgets the last result, for a freshly opened page.</summary>
        public static void ClearResult() => lastResult = null;

        static void Report(CareResult result)
        {
            lastResult = (result.Message, result.Success);
            Toast.Show(result.Message);
        }

        static void DrawLastResult()
        {
            if (lastResult is not { } result)
                return;
            GUILayout.Label(result.ok ? result.text : $"<color=#ff9d7d>{result.text}</color>", Rich);
            GUILayout.Space(4);
        }

        static readonly StatId[] CombatStats = { StatId.MaxHP, StatId.Stamina, StatId.Attack, StatId.Defense, StatId.Speed };
        static readonly StatId[] BondStats = { StatId.Obedience, StatId.Discipline, StatId.Intelligence, StatId.Loyalty };
        static readonly Nutrient[] Nutrients = { Nutrient.Protein, Nutrient.Carbs, Nutrient.Fat, Nutrient.Fiber };

        // --- Character ---------------------------------------------------------------------

        public static void DrawCharacter(GameSession session)
        {
            var player = session.Player;
            int xpPerLevel = session.LifecycleRules.xpPerLevel;

            GUILayout.Label($"<b>Trainer level {player.Level}</b>", Rich);
            Meter("XP", xpPerLevel > 0 ? (float)player.Xp / xpPerLevel : 0f, new Color(0.75f, 0.55f, 1f));
            GUILayout.Label($"<size=11>{player.Xp}/{xpPerLevel} xp. Each level reads more of the Evolution Chart and unlocks a base upgrade.</size>", Rich);

            GUILayout.Space(6);
            GUILayout.Label($"<color=#ffd84d><b>{session.Base.Coins} coins</b></color>", Rich);
        }

        // --- Creature ----------------------------------------------------------------------

        public static void DrawCreature(GameSession session)
        {
            var clock = session.Clock;
            var creature = session.Creature;
            var stats = creature.Stats;

            string state = creature.IsAsleep ? "  <color=#9fb4ff>(asleep)</color>" : "";
            if (!creature.IsAsleep && session.Care.IsSleepy)
                state += "  <color=#9fb4ff>Sleepy</color>";
            if (creature.IsInjured)
                state += "  <color=#ff7d7d>Injured</color>";
            string form = creature.Species != null ? creature.Species.DisplayName : "unhatched egg";
            GUILayout.Label($"<b>{creature.Name}</b> — {form}{state}", Rich);
            GUILayout.Label($"Generation {creature.Generation}  |  {creature.Stage}, day {creature.DayOfStage} of {session.Lifecycle.StageLength(creature.Stage)}  |  age {creature.AgeDays}d");
            GUILayout.Label($"Talent x{creature.Talent:0.00}  |  battles {creature.BattlesFought}");
            if (creature.Stage == LifeStage.Elder)
                GUILayout.Label($"<color=#ffb35c>Getting on in years: about {session.Lifecycle.DaysLeftInStage} day(s) left.</color>", Rich);

            if (creature.Stage == LifeStage.Egg)
            {
                GUILayout.Label("<color=#9fb4ff>An egg sits in the nest. It just needs time.</color>", Rich);
                return;
            }

            // Every bar reads full = good: Energy, Rest and Calm are Fatigue, Sleepiness and Stress turned round.
            GUILayout.Space(4);
            Meter("Fullness", CareConditions.GoodValue(creature, CareMeter.Fullness), new Color(0.9f, 0.6f, 0.3f));
            Meter("Energy", CareConditions.GoodValue(creature, CareMeter.Energy), new Color(0.6f, 0.6f, 0.95f));
            Meter("Rest", CareConditions.GoodValue(creature, CareMeter.Rest), new Color(0.55f, 0.45f, 0.85f));
            Meter("Calm", CareConditions.GoodValue(creature, CareMeter.Calm), new Color(0.4f, 0.8f, 0.8f));
            Meter("HP", creature.HpFraction, new Color(0.4f, 0.85f, 0.4f));

            var conditions = new List<string>();
            foreach (var condition in CareConditions.Active(creature, session.Care.Rules))
            {
                var moved = CareConditions.Stats(condition.Meter);
                string affects = string.Join("/", System.Array.ConvertAll(moved, s => s.ToString()));
                // Bond stats move by points, combat stats by a share.
                string amount = CreatureStats.IsBehavioral(moved[0])
                    ? $"{Mathf.RoundToInt(condition.Tier * session.Care.Rules.careTierPoints):+0;-0}"
                    : $"{Mathf.RoundToInt(condition.Tier * session.Care.Rules.careTierPercent * 100f):+0;-0}%";
                string color = condition.IsDebuff ? "#ff7d7d" : "#7dff7d";
                conditions.Add($"<color={color}>{condition.Name}</color> <size=10>({affects} {amount})</size>");
            }
            if (conditions.Count > 0)
                GUILayout.Label(string.Join("   ", conditions), Rich);

            GUILayout.Space(6);
            GUILayout.Label("<b>Stats</b>", Rich);
            foreach (var id in CombatStats)
                StatLine(creature, id);
            GUILayout.Space(2);
            foreach (var id in BondStats)
                StatLine(creature, id);

            GUILayout.Space(4);
            var nutrients = new List<string>();
            foreach (var nutrient in Nutrients)
                nutrients.Add($"{nutrient} {creature.GetNutrient(nutrient):0}");
            GUILayout.Label("Banked: " + string.Join("  ", nutrients));

            foreach (var buff in creature.Buffs)
                GUILayout.Label($"<color=#7dff7d>{buff.stat} +{buff.amount:0.#}</color> from {buff.source} ({buff.expiresAtHour - clock.TotalHours:0.0}h left)", Rich);
            foreach (var effect in creature.Wellness)
                GUILayout.Label($"<color=#7dd8ff>{Wellness.DisplayName(effect.kind)}</color> ({effect.expiresAtHour - clock.TotalHours:0.0}h left)", Rich);

            GUILayout.Space(4);
            GUILayout.Label($"Battle stamina cap {session.Care.StaminaCapFraction:P0}   training x{session.Care.TrainingMultiplier * session.Base.UpgradeMultiplier * session.Base.TrainingStationMultiplier:0.00}   exertions since rest {creature.TrainingsSinceRest}");

            GUILayout.Space(6);
            GUILayout.Label("<b>Commands</b> (mastery)", Rich);
            var known = new List<string>();
            foreach (var command in creature.KnownCommands)
                known.Add($"{command.DisplayName} ({stats.GetMastery(command.Id):0})");
            GUILayout.Label(known.Count > 0 ? string.Join(", ", known) : "None yet. Teach some at the base.");

            GUILayout.Space(6);
            GUILayout.Label($"<b>Work skills</b>  {WorkSkills.Describe(creature.Species)}", Rich);
            GUILayout.Label("<size=10>Out in the world these let you gather from trees, boulders, scrap piles and berry bushes. New forms bring new work skills.</size>", Rich);

            DrawSkills(creature);
        }

        static void DrawSkills(CreatureState creature)
        {
            GUILayout.Space(6);
            GUILayout.Label($"<b>Skills</b>  equipped {creature.EquippedSkills.Count}/{Combatant.MaxEquippedSkills}. New forms teach new skills.", Rich);
            if (creature.KnownSkills.Count == 0)
            {
                GUILayout.Label("No skills learned yet.");
                return;
            }

            GUILayout.Label("<size=10>Click a skill to equip or unequip it. Practise it under Teach.</size>", Rich);
            foreach (var skill in creature.KnownSkills)
            {
                string mark = creature.IsEquipped(skill) ? "<color=#7dff7d>[equipped]</color>" : "[  ]";
                if (GUILayout.Button($"{mark} {skill.DisplayName}\n<size=10>pow {skill.Power:0}, cost {skill.StaminaCost:0}, cast {skill.CastTime:0.0}s</size>", RichButton))
                    if (!creature.ToggleEquipped(skill))
                        Toast.Show("All skill slots are full. Unequip one first.");
                Meter("   mastery", creature.Stats.GetMastery(skill.Id) / CreatureStats.MasteryMax, new Color(0.7f, 0.6f, 0.95f));
            }
        }

        // --- Care --------------------------------------------------------------------------

        public static void DrawCare(GameSession session)
        {
            DrawLastResult();
            var creature = session.Creature;
            GUILayout.Label($"<b>{creature.Name}</b>  Fullness {CareConditions.GoodValue(creature, CareMeter.Fullness) * 100f:0}%   HP {creature.HpFraction * 100f:0}%", Rich);
            if (creature.FeedbackPending)
                GUILayout.Label("<color=#ffd84d>Just back from battle: Praise or Correct?</color>", Rich);

            GUILayout.Space(4);
            GUILayout.Label("<b>Feed</b>", Rich);
            foreach (var food in session.Content.Foods)
            {
                if (food == null)
                    continue;
                var parts = new List<string> { $"+{food.Fullness:0} full" };
                foreach (var n in food.Nutrients)
                    parts.Add($"{n.nutrient} {n.amount:0}");
                parts.Add($"crew: {DescribeCrewEffect(food)}");
                if (food.HasBuff)
                    parts.Add($"{food.TemporaryBuff.stat} +{food.TemporaryBuff.amount:0.#} for {food.TemporaryBuff.durationHours:0}h");
                foreach (var c in food.StatChanges)
                    parts.Add($"{c.stat} {c.amount:+0;-0}");

                int inStock = session.Base.Stock.Count(food);
                GUI.enabled = inStock > 0;
                if (GUILayout.Button($"{food.DisplayName} x{inStock}\n<size=10>{string.Join(", ", parts)}</size>", RichButton))
                    Report(session.Care.Feed(food));
                GUI.enabled = true;
            }

            GUILayout.Space(6);
            GUILayout.Label("<b>Care</b>", Rich);
            foreach (var action in session.Content.CareActions)
            {
                if (action == null)
                    continue;
                var parts = new List<string>();
                foreach (var c in action.StatChanges)
                    parts.Add($"{c.stat} {c.amount:+0;-0}");
                if (action.HpRestore > 0f)
                    parts.Add($"heals {action.HpRestore:P0}");
                if (action.RequiresBattleFeedback)
                    parts.Add("after battle only");
                parts.Add($"{action.TimeCostHours:0.#}h");

                if (GUILayout.Button($"{action.DisplayName}\n<size=10>{string.Join(", ", parts)}</size>", RichButton))
                    Report(session.Care.Perform(action));
            }
        }

        /// <summary>What a meal does for a worker, in plain terms.</summary>
        static string DescribeCrewEffect(FoodItemDefinition food)
        {
            var effect = food.ForCrew;
            var parts = new List<string>();
            if (effect.stamina > 0f)
                parts.Add($"+{effect.stamina:0} stamina");
            if (effect.stressRelief > 0f)
                parts.Add($"-{effect.stressRelief:0} stress");
            if (effect.speedBoost > 1f && effect.boostHours > 0f)
                parts.Add($"{effect.speedBoost:0.0}x speed for {effect.boostHours:0.#}h");
            return parts.Count > 0 ? string.Join(", ", parts) : "just a meal";
        }

        // --- Teach -------------------------------------------------------------------------

        public static void DrawTeach(GameSession session)
        {
            DrawLastResult();
            var creature = session.Creature;
            var rules = session.Care.Rules;

            GUILayout.Label("<b>Commands</b>", Rich);
            GUILayout.Label($"<size=11>Teaching takes {rules.teachHours:0.#}h and adds Stress +{rules.teachStress:0}. Intelligence: {creature.Stats.Get(StatId.Intelligence):0}</size>", Rich);
            foreach (var command in session.Content.Commands)
            {
                if (command == null)
                    continue;
                if (creature.Knows(command))
                {
                    GUILayout.Label($"<color=#7dff7d>✓ {command.DisplayName}</color>  <size=10>mastery {creature.Stats.GetMastery(command.Id):0}</size>", Rich);
                    continue;
                }

                bool teachable = session.Care.CanTeach(command, out string reason);
                GUI.enabled = teachable;
                string label = teachable ? $"Teach {command.DisplayName}" : $"{command.DisplayName}  ({reason})";
                if (GUILayout.Button(label))
                    Report(session.Care.Teach(command));
                GUI.enabled = true;
            }

            GUILayout.Space(6);
            GUILayout.Label("<b>Skills</b>", Rich);
            GUILayout.Label($"<size=11>Practising a skill makes the creature likelier to reach for it and hit harder with it, and earns a little obedience. {rules.skillPracticeHours:0.#}h a session. Equip skills on the Creature page.</size>", Rich);
            if (creature.KnownSkills.Count == 0)
                GUILayout.Label("No skills learned yet. New forms teach new skills.");

            foreach (var skill in creature.KnownSkills)
            {
                string mark = creature.IsEquipped(skill) ? "  <color=#7dff7d>[equipped]</color>" : "";
                if (GUILayout.Button($"Practise {skill.DisplayName}{mark}\n<size=10>{rules.skillPracticeHours:0.#}h</size>", RichButton))
                    Report(session.Care.PracticeSkill(skill));
                Meter("   mastery", creature.Stats.GetMastery(skill.Id) / CreatureStats.MasteryMax, new Color(0.7f, 0.6f, 0.95f));
            }
        }

        // --- Companion -----------------------------------------------------------------------

        /// <summary>
        /// Pick a captured creature to take along. The party's work skills (the raised creature's
        /// and the companion's) decide which trees, boulders, scrap piles and bushes can be used.
        /// </summary>
        public static void DrawCompanion(GameSession session)
        {
            DrawLastResult();
            var home = session.Base;
            var creature = session.Creature;

            GUILayout.Label("<size=11>A companion comes out into the world with you. Between it and your creature, the party's work skills decide what you can gather: " +
                            "trees need <b>Lumbering</b>, boulders <b>Mining</b>, scrap piles <b>Scavenging</b> and berry bushes <b>Foraging</b>. " +
                            "A companion doesn't work at the base while it's with you.</size>", Rich);

            GUILayout.Space(6);
            GUILayout.Label("<b>The party can</b>", Rich);
            foreach (var kind in WorkSkills.FieldSkills)
            {
                var (rank, who) = PartySkills.Best(session, kind);
                GUILayout.Label(rank > 0
                    ? $"<color=#7dff7d>{WorkSkills.Name(kind)} {new string('★', rank)}</color>  <size=10>({who})</size>"
                    : $"<color=#888888>{WorkSkills.Name(kind)}: nobody</color>", Rich);
            }

            GUILayout.Space(6);
            string mine = creature.Stage == LifeStage.Egg ? "still an egg" : WorkSkills.Describe(creature.Species);
            GUILayout.Label($"<b>{creature.Name}</b> (always with you): <size=11>{mine}</size>", Rich);

            GUILayout.Space(6);
            GUILayout.Label("<b>Captured creatures</b>", Rich);
            if (home.Crew.Count == 0)
            {
                GUILayout.Label("None yet. Capture one in battle to take it along.");
                return;
            }

            BaseCreature picked = null;
            bool leave = false;
            foreach (var worker in home.Crew)
            {
                string species = worker.Species != null ? worker.Species.DisplayName : "?";
                string skills = WorkSkills.Describe(worker.Species);
                if (worker == home.Companion)
                {
                    if (GUILayout.Button($"<color=#7dff7d>✓ {worker.Name}</color> ({species}) — your companion\n<size=10>{skills}. Click to leave it at the base.</size>", RichButton))
                        leave = true;
                }
                else
                {
                    string job = worker.Job != null ? $" Works {worker.Job.DisplayName}; taking it along stops that." : "";
                    if (GUILayout.Button($"{worker.Name} ({species})\n<size=10>{skills}.{job}</size>", RichButton))
                        picked = worker;
                }
            }

            // Changed after the loop, so the roster isn't changed while it's being drawn.
            if (leave || picked != null)
            {
                bool ok = home.TrySetCompanion(picked, out string message);
                lastResult = (message, ok);
                Toast.Show(message);
            }
        }

        // --- Train (opened from the training station in the yard) ---------------------------

        public static void DrawTrain(GameSession session)
        {
            DrawLastResult();
            var home = session.Base;
            GUILayout.Label($"<b>Training station level {home.TrainingStationLevel}</b>  —  training gains x{session.Care.TrainingMultiplier * home.UpgradeMultiplier * home.TrainingStationMultiplier:0.00}", Rich);

            // The creature's banked macros: what the drills below burn.
            GUILayout.Space(4);
            GUILayout.Label("<b>Macros banked</b>", Rich);
            GUILayout.BeginHorizontal();
            foreach (var nutrient in Nutrients)
                GUILayout.Label($"{nutrient}\n<b>{session.Creature.GetNutrient(nutrient):0}</b>", MacroCell);
            GUILayout.EndHorizontal();

            GUILayout.Space(4);
            GUILayout.Label("<size=10><color=#7dff7d>Green</color>: enough macros banked for the drill's full effect. Feed the creature (Esc → Care) to bank more.</size>", Rich);
            foreach (var drill in session.Content.Drills)
            {
                if (drill == null)
                    continue;

                bool full = session.Care.HasFullFuel(drill);
                string fuel;
                if (drill.Nutrient == Nutrient.None)
                    fuel = "burns no macros";
                else
                {
                    float have = session.Creature.GetNutrient(drill.Nutrient);
                    fuel = full
                        ? $"burns {drill.NutrientUse:0} {drill.Nutrient} (have {have:0})"
                        : $"burns {drill.NutrientUse:0} {drill.Nutrient} (have {have:0}, <color=#ffb35c>{drill.NutrientUse - have:0} short: reduced effect</color>)";
                }
                string name = full
                    ? $"<color=#7dff7d><b>{drill.DisplayName} → {drill.Stat}</b>  ✓ full effect</color>"
                    : $"{drill.DisplayName} → {drill.Stat}";

                var previous = GUI.backgroundColor;
                if (full)
                    GUI.backgroundColor = new Color(0.2f, 0.9f, 0.2f);
                if (GUILayout.Button($"{name}\n<size=10>{fuel}, {drill.TimeCostHours:0.#}h, Fatigue +{drill.FatigueChange:0}</size>", RichButton))
                    Report(session.Care.Train(drill));
                GUI.backgroundColor = previous;
            }
        }

        // --- Shared bits -------------------------------------------------------------------

        static void StatLine(CreatureState creature, StatId id)
        {
            float buff = creature.BuffTotal(id);
            string bonus = buff != 0f ? $" <color=#7dff7d>+{buff:0.#}</color>" : "";
            GUILayout.Label($"{id,-13} {creature.Stats.Get(id):0.0}{bonus}", Rich);
        }

        /// <summary>A labelled bar, full = good. Also used by the base's debug panel.</summary>
        public static void Meter(string label, float fraction, Color color)
        {
            GUILayout.BeginHorizontal();
            GUILayout.Label(label, GUILayout.Width(60));
            var rect = GUILayoutUtility.GetRect(180, 14, GUILayout.ExpandWidth(true));
            var previous = GUI.color;
            GUI.color = Color.black;
            GUI.DrawTexture(rect, Texture2D.whiteTexture);
            GUI.color = color;
            GUI.DrawTexture(new Rect(rect.x + 1, rect.y + 1, (rect.width - 2) * Mathf.Clamp01(fraction), rect.height - 2), Texture2D.whiteTexture);
            GUI.color = previous;
            GUILayout.Label($"{fraction * 100f:0}", GUILayout.Width(30));
            GUILayout.EndHorizontal();
        }

        static GUIStyle rich;
        static GUIStyle Rich => rich ??= new GUIStyle(GUI.skin.label) { richText = true, wordWrap = true };

        static GUIStyle macroCell;
        static GUIStyle MacroCell => macroCell ??= new GUIStyle(GUI.skin.box) { richText = true, alignment = TextAnchor.MiddleCenter, stretchWidth = true };

        static GUIStyle richButton;
        static GUIStyle RichButton => richButton ??= new GUIStyle(GUI.skin.button) { richText = true, alignment = TextAnchor.MiddleLeft };
    }
}
