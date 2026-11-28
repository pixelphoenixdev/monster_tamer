using System.Collections.Generic;
using CreatureGame.Core;
using CreatureGame.Creatures;
using UnityEngine;
using UnityEngine.InputSystem;

namespace CreatureGame.Battle
{
    /// <summary>
    /// Internal tuning overlay: live stat sliders, compliance odds, interpretation results,
    /// skills, Stamina, the Command Meter and damage numbers. Never shown to real players
    /// (GDD §6.7 keeps causes hidden).
    /// </summary>
    public class BattleDebugOverlay : MonoBehaviour
    {
        [SerializeField] BattleCommander commander;
        [SerializeField] Combatant enemy;
        [SerializeField] CaptureController capture;
        [SerializeField] Key toggleKey = Key.F1;
        [SerializeField, Min(1)] int logLength = 8;

        struct Tally
        {
            public int Issued, Obeyed, Rebelled, Interpreted, Matched;
        }

        struct Popup
        {
            public Vector3 Position;
            public string Text;
            public Color Color;
            public float Time;
        }

        static readonly StatId[] SliderStats =
            { StatId.Obedience, StatId.Intelligence, StatId.Loyalty, StatId.Stress };

        const float ReferenceHeight = 720f;
        const float PopupSeconds = 0.9f;

        readonly List<CommandResult> log = new();
        readonly Dictionary<CommandDefinition, Tally> tallies = new();
        readonly List<Popup> popups = new();
        bool visible = true;
        string lastFeedback = "-";

        void OnEnable()
        {
            commander.CommandResolved += Record;
            commander.FeedbackGiven += RecordFeedback;
            commander.Creature.Damaged += ShowDamage;
            if (enemy != null)
                enemy.Damaged += ShowDamage;
        }

        void OnDisable()
        {
            commander.CommandResolved -= Record;
            commander.FeedbackGiven -= RecordFeedback;
            commander.Creature.Damaged -= ShowDamage;
            if (enemy != null)
                enemy.Damaged -= ShowDamage;
        }

        /// <summary>Follows whichever creature we're fighting now, out in a zone.</summary>
        public void SetEnemy(Combatant newEnemy)
        {
            if (enemy != null)
                enemy.Damaged -= ShowDamage;
            enemy = newEnemy;
            if (enemy != null)
                enemy.Damaged += ShowDamage;
        }

        void Update()
        {
            var keyboard = Keyboard.current;
            if (keyboard != null && keyboard[toggleKey].wasPressedThisFrame)
                visible = !visible;

            popups.RemoveAll(p => Time.time - p.Time > PopupSeconds);
        }

        void Record(CommandResult result)
        {
            log.Insert(0, result);
            if (log.Count > logLength)
                log.RemoveAt(log.Count - 1);

            // Guaranteed moves skip the roll, so they'd skew the observed rates.
            if (result.Guaranteed || result.Command == null)
                return;

            tallies.TryGetValue(result.Command, out var tally);
            tally.Issued++;
            if (result.Rebelled)
                tally.Rebelled++;
            if (result.Obeyed)
            {
                tally.Obeyed++;
                if (result.Command.Kind == CommandKind.Attack && !result.Choice.IsFallback)
                {
                    tally.Interpreted++;
                    if (result.Choice.Matched)
                        tally.Matched++;
                }
            }
            tallies[result.Command] = tally;
        }

        void RecordFeedback(Feedback kind, float change)
        {
            string effect = change > 0f ? $"<color=#7dff7d>Obedience +{change:0.#}</color>"
                : change < 0f ? $"<color=#ff7d7d>Obedience {change:0.#}</color>"
                : "<color=#888888>no effect</color>";
            lastFeedback = $"{Time.time:0.0}s {kind}: {effect}   (fight total {commander.ObedienceChange:+0.#;-0.#;0})";
        }

        void ShowDamage(Combatant victim, HitInfo hit)
        {
            string text = $"{hit.Damage:0}";
            var color = Color.white;
            if (hit.Effectiveness > 1f)
            {
                text += " effective!";
                color = new Color(1f, 0.85f, 0.3f);
            }
            else if (hit.Effectiveness < 1f)
            {
                text += " resisted";
                color = new Color(0.6f, 0.6f, 0.6f);
            }
            popups.Add(new Popup { Position = victim.transform.position, Text = text, Color = color, Time = Time.time });
        }

        void OnGUI()
        {
            DrawBars(commander.Creature, new Color(0.3f, 0.7f, 1f));
            DrawBars(enemy, new Color(1f, 0.35f, 0.3f));
            DrawPopups();

            if (!visible)
                return;

            float scale = Screen.height / ReferenceHeight;
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));

            GUILayout.BeginArea(new Rect(10, 10, 470, ReferenceHeight - 20), GUI.skin.box);
            GUILayout.Label($"<b>DEBUG</b> (hidden from players, {toggleKey} to toggle, R to reset, Esc back to base)", RichLabel);
            DrawCreature();
            GUILayout.Space(4);
            DrawCommands();
            GUILayout.Space(4);
            DrawSkills();
            GUILayout.Space(4);
            DrawCapture();
            GUILayout.Space(4);
            DrawLog();
            GUILayout.EndArea();

            GUI.matrix = Matrix4x4.identity;
        }

        void DrawCreature()
        {
            var creature = commander.Creature;
            var brain = commander.Brain;

            GUILayout.Label($"Creature HP {creature.CurrentHP:0}/{creature.MaxHP:0}  ST {creature.CurrentStamina:0}/{creature.MaxStamina:0}   " +
                            $"Enemy HP {enemy.CurrentHP:0}/{enemy.MaxHP:0}  ST {enemy.CurrentStamina:0}");
            string order = brain.OrderIsHeld ? "  [until next command]"
                : brain.HasOrder ? $"  [{brain.OrderTimeRemaining:0.0}s left]" : "";
            GUILayout.Label($"Doing: {brain.Activity}{order}   Enemy: {enemy.GetComponent<CombatBrain>().Activity}");

            foreach (var id in SliderStats)
                creature.Stats.Set(id, Mathf.Round(Slider(id.ToString(), creature.Stats.Get(id), 0f, CreatureStats.BehavioralMax, "0")));

            var interpretation = brain.Interpretation;
            interpretation.noiseMultiplier = Slider("Interp. noise", interpretation.noiseMultiplier, 0f, 3f, "0.00");
        }

        static float Slider(string label, float value, float min, float max, string format)
        {
            GUILayout.BeginHorizontal();
            GUILayout.Label(label, GUILayout.Width(95));
            value = GUILayout.HorizontalSlider(value, min, max);
            GUILayout.Label(value.ToString(format), GUILayout.Width(35));
            GUILayout.EndHorizontal();
            return value;
        }

        void DrawCommands()
        {
            var meter = commander.Meter;
            string meterText = meter.IsFull
                ? $"<color=#ffd84d>FULL: hold {KeyLabel(commander.GuaranteedModifier)} + skill slot key</color>"
                : $"{meter.Charge}/{meter.CommandsToFill}";
            GUILayout.Label($"Command Meter: {meterText}", RichLabel);
            var points = commander.ActionPoints;
            string cheer = points.IsCheered(Time.time) ? $"  <color=#ff99f2>cheered {points.CheerRemaining(Time.time):0.0}s</color>" : "";
            GUILayout.Label($"Action points: {points.Current:0.00}/{points.Max}  (+{points.RefillRate(Time.time):0.00}/s){cheer}", RichLabel);
            GUILayout.Label($"[{KeyLabel(commander.PraiseKey)}] Praise  [{KeyLabel(commander.ScoldKey)}] Scold   last: {lastFeedback}", RichLabel);

            foreach (var binding in commander.Bindings)
            {
                var command = binding.command;
                if (command == null)
                    continue;

                if (!commander.IsAvailable(command))
                {
                    GUILayout.Label($"<color=#777777>[{KeyLabel(binding.key)}] {command.DisplayName}  (not learned)</color>", RichLabel);
                    continue;
                }

                tallies.TryGetValue(command, out var tally);
                float cooldown = commander.CooldownRemaining(command);
                string ready = cooldown > 0f ? $"cd {cooldown:0.0}s" : "ready";
                string obeyed = tally.Issued > 0 ? $"{tally.Obeyed}/{tally.Issued}" : "-";
                string line = $"[{KeyLabel(binding.key)}] {command.DisplayName} ({command.ActionCost:0.#}ap)  p={commander.ChanceFor(command):P0}  {ready}  obeyed {obeyed}";
                if (tally.Rebelled > 0)
                    line += $"  rebelled {tally.Rebelled}";

                if (command.Kind == CommandKind.Attack)
                {
                    string matched = tally.Interpreted > 0 ? $"{tally.Matched}/{tally.Interpreted}" : "-";
                    line += $"  matched {matched}  precision {commander.Brain.PrecisionFor(command):P0}";
                }

                line += $"  mastery {commander.Creature.Stats.GetMastery(command.Id):0}";
                GUILayout.Label(line);
            }
        }

        void DrawSkills()
        {
            var creature = commander.Creature;
            GUILayout.Label("Equipped skills:");

            var skills = creature.EquippedSkills;
            for (int i = 0; i < skills.Count; i++)
            {
                var skill = skills[i];
                string key = i < commander.SkillSlotKeys.Count ? $"{KeyLabel(commander.GuaranteedModifier)}+{KeyLabel(commander.SkillSlotKeys[i])}" : "-";
                float cooldown = creature.SkillCooldownRemaining(skill);
                string state = cooldown > 0f ? $"cd {cooldown:0.0}s" : creature.CanUse(skill) ? "ready" : "no stamina";
                string colorTag = creature.CanUse(skill) ? "#ffffff" : "#888888";
                GUILayout.Label($"<color={colorTag}>[{key}] {skill.DisplayName} ({ElementName(skill.Element)})  pow {skill.Power:0}  " +
                                $"cost {skill.StaminaCost:0}  cast {skill.CastTime:0.0}s  range {skill.Range:0.0}  {state}</color>", RichLabel);
            }

            if (creature.BasicAttack != null)
                GUILayout.Label($"Basic: {creature.BasicAttack.DisplayName}  pow {creature.BasicAttack.Power:0}  free");
        }

        void DrawCapture()
        {
            if (capture == null || capture.Target == null)
                return;

            // Balls are thrown from the item menu; this just shows the odds it keeps hidden.
            if (capture.ChanceNow > 0f)
            {
                string odds = "";
                foreach (var ball in capture.BallKinds)
                    if (ball != null)
                        odds += $"  {ball.DisplayName} {capture.ChanceWith(ball):P0}";
                GUILayout.Label($"<color=#ffd84d>capture {capture.Target.name}:{odds}</color>", RichLabel);
            }
            else
            {
                var rules = GameSession.Instance != null ? GameSession.Instance.BaseRules : null;
                float hp = rules != null ? rules.captureHpThreshold : 0.35f;
                float stamina = rules != null ? rules.captureStaminaThreshold : 0.35f;
                GUILayout.Label($"<color=#888888>capture: needs it under {hp:P0} HP, or run down under {stamina:P0} stamina</color>", RichLabel);
            }
        }

        void DrawLog()
        {
            GUILayout.Label("Last commands:");
            foreach (var result in log)
                GUILayout.Label($"{result.Time,6:0.0}s  {Describe(result)}", RichLabel);
        }

        static string Describe(CommandResult result)
        {
            if (result.Guaranteed)
                return $"<color=#ffd84d>GUARANTEED {result.Choice.Chosen.DisplayName}</color>";

            string header = $"{result.Command.DisplayName} p={result.Chance:P0} roll={result.Roll:0.00}";
            if (result.Rebelled)
                return $"{header}  <color=#ff4dff>REBELLED → {result.Performed.DisplayName}</color>";
            if (!result.Obeyed)
                return $"{header}  <color=#ff7d7d>ignored</color>";
            if (result.Command.Kind == CommandKind.Tactical)
                return $"{header}  <color=#7dff7d>obeyed</color>";

            var choice = result.Choice;
            if (choice.IsFallback)
                return $"{header}  → {choice.Chosen.DisplayName} <color=#cccccc>(nothing usable, basic)</color>";
            if (choice.Matched)
                return $"{header}  → <color=#7dff7d>{choice.Chosen.DisplayName} (best match)</color>";
            return $"{header}  → <color=#ffb35c>{choice.Chosen.DisplayName} (loose, best was {choice.Best.DisplayName})</color>";
        }

        static string ElementName(ElementDefinition element) => element != null ? element.DisplayName : "Neutral";

        static string KeyLabel(Key key) => key.ToString().Replace("Digit", "").Replace("Left", "L-");

        static void DrawBars(Combatant combatant, Color color)
        {
            if (combatant == null || !WorldToGui(combatant.transform.position + Vector3.up * 0.85f, out Vector2 point))
                return;

            const float width = 60f;
            DrawBar(new Rect(point.x - width / 2f, point.y - 10f, width, 7f), combatant.HpFraction, color);
            DrawBar(new Rect(point.x - width / 2f, point.y - 3f, width, 4f), combatant.StaminaFraction, new Color(0.9f, 0.85f, 0.3f));
        }

        static void DrawBar(Rect rect, float fraction, Color color)
        {
            var previous = GUI.color;
            GUI.color = Color.black;
            GUI.DrawTexture(rect, Texture2D.whiteTexture);
            GUI.color = color;
            GUI.DrawTexture(new Rect(rect.x + 1, rect.y + 1, (rect.width - 2) * Mathf.Clamp01(fraction), rect.height - 2), Texture2D.whiteTexture);
            GUI.color = previous;
        }

        void DrawPopups()
        {
            var previous = GUI.color;
            foreach (var popup in popups)
            {
                float age = (Time.time - popup.Time) / PopupSeconds;
                if (!WorldToGui(popup.Position + Vector3.up * (1.1f + age * 0.6f), out Vector2 point))
                    continue;

                GUI.color = new Color(popup.Color.r, popup.Color.g, popup.Color.b, 1f - age);
                GUI.Label(new Rect(point.x - 60f, point.y - 12f, 120f, 24f), popup.Text, PopupLabel);
            }
            GUI.color = previous;
        }

        static bool WorldToGui(Vector3 world, out Vector2 point)
        {
            point = default;
            var camera = Camera.main;
            if (camera == null)
                return false;

            Vector3 screen = camera.WorldToScreenPoint(world);
            if (screen.z < 0f)
                return false;

            point = new Vector2(screen.x, Screen.height - screen.y);
            return true;
        }

        static GUIStyle richLabel;
        static GUIStyle RichLabel => richLabel ??= new GUIStyle(GUI.skin.label) { richText = true };


        static GUIStyle popupLabel;
        static GUIStyle PopupLabel => popupLabel ??= new GUIStyle(GUI.skin.label)
        {
            alignment = TextAnchor.MiddleCenter,
            fontStyle = FontStyle.Bold,
            fontSize = 14,
        };
    }
}
