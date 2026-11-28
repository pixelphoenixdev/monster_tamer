using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace CreatureGame.Battle
{
    /// <summary>
    /// The player-facing battle HUD. A hotbar along the bottom of the screen shows every command
    /// the creature knows, with its key and cooldown, then Praise and Scold, with the Command
    /// Meter above. A mark over the creature shows how it took the last command: a green check
    /// when it obeyed (praise it), a red cross when it rebelled (scold it), and a grey cross when
    /// it ignored the order (nothing to judge). Shows outcomes only, never odds (GDD §6.7).
    /// Added by <see cref="BattleCommander"/>, so no scene needs one set up.
    /// </summary>
    [RequireComponent(typeof(BattleCommander))]
    public class BattleHud : MonoBehaviour
    {
        const float ReferenceHeight = 720f;
        const float SlotWidth = 78f;
        const float SlotHeight = 58f;
        const float SlotGap = 6f;
        const float GroupGap = 18f;
        const float BottomMargin = 12f;
        const float PressFlashSeconds = 0.35f;
        const float IgnoredMarkSeconds = 0.9f;
        const float FeedbackTextSeconds = 1.1f;
        const float MarkSize = 34f;

        static readonly Color ObeyColor = new(0.30f, 0.85f, 0.40f);
        static readonly Color RebelColor = new(0.95f, 0.30f, 0.28f);
        static readonly Color IgnoredColor = new(0.55f, 0.55f, 0.58f);
        static readonly Color MeterColor = new(1f, 0.85f, 0.30f);
        static readonly Color SlotColor = new(0.10f, 0.11f, 0.14f, 0.88f);

        BattleCommander commander;
        BattleItemMenu items;

        readonly Dictionary<CommandDefinition, (float time, CommandOutcome outcome)> lastPress = new();
        float ignoredAt = -100f;
        float feedbackAt = -100f;
        string feedbackText;
        Color feedbackColor;

        void Awake()
        {
            commander = GetComponent<BattleCommander>();
            items = GetComponent<BattleItemMenu>();
        }

        void OnEnable()
        {
            commander.CommandResolved += OnCommandResolved;
            commander.FeedbackGiven += OnFeedbackGiven;
        }

        void OnDisable()
        {
            commander.CommandResolved -= OnCommandResolved;
            commander.FeedbackGiven -= OnFeedbackGiven;
        }

        void OnCommandResolved(CommandResult result)
        {
            if (result.Command != null)
                lastPress[result.Command] = (result.Time, result.Outcome);
            if (!result.Guaranteed && result.Outcome == CommandOutcome.Ignored)
                ignoredAt = result.Time;
            else
                ignoredAt = -100f;
        }

        void OnFeedbackGiven(Feedback kind, float change)
        {
            feedbackAt = Time.time;
            string verb = kind == Feedback.Praise ? "Praised" : "Scolded";
            if (change > 0f)
            {
                feedbackText = $"{verb}! Obedience up";
                feedbackColor = ObeyColor;
            }
            else if (change < 0f)
            {
                feedbackText = $"{verb}... wrong call";
                feedbackColor = RebelColor;
            }
            else
            {
                feedbackText = $"{verb} (nothing to judge)";
                feedbackColor = IgnoredColor;
            }
        }

        void OnGUI()
        {
            if (commander == null || commander.Creature == null)
                return;

            // The mark and bar follow the creature in real screen space; the hotbar scales with the screen.
            DrawActionBar();
            DrawMark();

            float scale = Screen.height / ReferenceHeight;
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));
            DrawHotbar(Screen.width / scale);
            GUI.matrix = Matrix4x4.identity;
        }

        // --- Action bar -------------------------------------------------------------------------

        static readonly Color PointColor = new(0.35f, 0.75f, 1f);
        static readonly Color CheerColor = new(1f, 0.6f, 0.95f);

        /// <summary>
        /// One section per action point, just under the creature's HP and Stamina bars. A section
        /// that's filling shows how far along it is; the bar glows while a cheer is speeding it up.
        /// </summary>
        void DrawActionBar()
        {
            var creature = commander.Creature;
            if (creature.IsDead || !WorldToGui(creature.transform.position + Vector3.up * 0.85f, out Vector2 point))
                return;

            var points = commander.ActionPoints;
            // Same width as the HP and Stamina bars (BattleDebugOverlay.DrawBars), which end just above this point.
            float uiScale = Screen.height / ReferenceHeight;
            const float width = 60f, height = 6f, gap = 2f;
            var rect = new Rect(point.x - width / 2f, point.y + 4f, width, height);

            bool cheered = points.IsCheered(Time.time);
            var previous = GUI.color;
            GUI.color = cheered ? new Color(CheerColor.r, CheerColor.g, CheerColor.b, 0.5f + 0.3f * Mathf.Sin(Time.time * 10f)) : Color.black;
            GUI.DrawTexture(new Rect(rect.x - 1f, rect.y - 1f, rect.width + 2f, rect.height + 2f), Texture2D.whiteTexture);

            int sections = points.Max;
            float sectionWidth = (rect.width - (sections - 1) * gap) / sections;
            float current = points.Current;
            var fullColor = cheered ? Color.Lerp(PointColor, CheerColor, 0.45f) : PointColor;
            for (int i = 0; i < sections; i++)
            {
                var section = new Rect(rect.x + i * (sectionWidth + gap), rect.y, sectionWidth, rect.height);
                GUI.color = new Color(0.16f, 0.17f, 0.22f);
                GUI.DrawTexture(section, Texture2D.whiteTexture);

                float fill = Mathf.Clamp01(current - i);
                if (fill <= 0f)
                    continue;
                // A whole point is bright; one still filling is dimmer, so it's clear it can't be spent yet.
                GUI.color = fill >= 1f ? fullColor : new Color(fullColor.r, fullColor.g, fullColor.b, 0.45f);
                GUI.DrawTexture(new Rect(section.x, section.y, section.width * fill, section.height), Texture2D.whiteTexture);
            }
            GUI.color = previous;

            if (cheered)
                DrawCaption(new Vector2(point.x, rect.yMax + 10f * uiScale),$"Cheered! {points.CheerRemaining(Time.time):0}s", CheerColor, 1f, uiScale);
        }

        // --- Obey / disobey mark ---------------------------------------------------------------

        void DrawMark()
        {
            var creature = commander.Creature;
            if (!WorldToGui(creature.transform.position + Vector3.up * 1.9f, out Vector2 point))
                return;

            float uiScale = Screen.height / ReferenceHeight;
            float size = MarkSize * uiScale;

            if (commander.CanJudge)
            {
                bool obeyed = commander.JudgeableOutcome == CommandOutcome.Obeyed;
                float left = commander.JudgeWindowLeft;
                // Pops in, then holds; the ring beneath drains as the window runs out.
                float age = 1f - left;
                float pop = age < 0.12f ? Mathf.Lerp(1.35f, 1f, age / 0.12f) : 1f;
                var color = obeyed ? ObeyColor : RebelColor;
                DrawIcon(point, size * pop, obeyed ? BattleIcons.Check : BattleIcons.Cross, color, 1f);
                DrawWindowBar(point, size, left, color, uiScale);

                string hint = obeyed
                    ? $"Praise [{KeyLabel(commander.PraiseKey)}]"
                    : $"Scold [{KeyLabel(commander.ScoldKey)}]";
                DrawCaption(point + new Vector2(0f, size * 0.5f + 12f * uiScale), hint, color, 1f, uiScale);
            }
            else if (Time.time - ignoredAt < IgnoredMarkSeconds && !creature.IsDead)
            {
                float alpha = 1f - (Time.time - ignoredAt) / IgnoredMarkSeconds;
                DrawIcon(point, size * 0.85f, BattleIcons.Cross, IgnoredColor, alpha);
                DrawCaption(point + new Vector2(0f, size * 0.5f + 8f * uiScale), "Ignored", IgnoredColor, alpha, uiScale);
            }

            if (feedbackText != null && Time.time - feedbackAt < FeedbackTextSeconds)
            {
                float age = (Time.time - feedbackAt) / FeedbackTextSeconds;
                DrawCaption(point - new Vector2(0f, size * 0.5f + (10f + age * 18f) * uiScale), feedbackText, feedbackColor, 1f - age, uiScale);
            }
        }

        static void DrawIcon(Vector2 center, float size, Texture2D icon, Color color, float alpha)
        {
            var previous = GUI.color;
            var rect = new Rect(center.x - size / 2f, center.y - size / 2f, size, size);
            GUI.color = new Color(0f, 0f, 0f, 0.45f * alpha);
            GUI.DrawTexture(new Rect(rect.x + 2f, rect.y + 2f, size, size), BattleIcons.Disc);
            GUI.color = new Color(color.r, color.g, color.b, alpha);
            GUI.DrawTexture(rect, BattleIcons.Disc);
            GUI.color = new Color(1f, 1f, 1f, alpha);
            GUI.DrawTexture(rect, icon);
            GUI.color = previous;
        }

        static void DrawWindowBar(Vector2 center, float size, float fraction, Color color, float uiScale)
        {
            float width = size * 1.1f;
            float height = 4f * uiScale;
            var rect = new Rect(center.x - width / 2f, center.y + size / 2f + 3f * uiScale, width, height);
            var previous = GUI.color;
            GUI.color = new Color(0f, 0f, 0f, 0.6f);
            GUI.DrawTexture(rect, Texture2D.whiteTexture);
            GUI.color = color;
            GUI.DrawTexture(new Rect(rect.x, rect.y, rect.width * Mathf.Clamp01(fraction), rect.height), Texture2D.whiteTexture);
            GUI.color = previous;
        }

        static void DrawCaption(Vector2 center, string text, Color color, float alpha, float uiScale)
        {
            var style = Caption;
            style.fontSize = Mathf.RoundToInt(13f * uiScale);
            var rect = new Rect(center.x - 100f * uiScale, center.y - 10f * uiScale, 200f * uiScale, 20f * uiScale);
            var previous = GUI.color;
            GUI.color = new Color(0f, 0f, 0f, 0.8f * alpha);
            GUI.Label(new Rect(rect.x + 1f, rect.y + 1f, rect.width, rect.height), text, style);
            GUI.color = new Color(color.r, color.g, color.b, alpha);
            GUI.Label(rect, text, style);
            GUI.color = previous;
        }

        // --- Hotbar ------------------------------------------------------------------------------

        readonly List<BattleCommander.CommandBinding> shown = new();

        void DrawHotbar(float screenWidth)
        {
            shown.Clear();
            foreach (var binding in commander.Bindings)
                if (binding.command != null && commander.IsAvailable(binding.command))
                    shown.Add(binding);

            // Commands | Cheer! | Praise, Scold
            const int trainerSlots = 3;
            float width = shown.Count * (SlotWidth + SlotGap) - SlotGap
                          + (shown.Count > 0 ? GroupGap : 0f)
                          + trainerSlots * (SlotWidth + SlotGap) - SlotGap + GroupGap - SlotGap;
            float x = (screenWidth - width) / 2f;
            float y = ReferenceHeight - SlotHeight - BottomMargin;

            // Clicking works too, but not while an item is being aimed: that click is the throw.
            bool clickable = items == null || items.Aiming == null;
            bool down = commander.Creature.IsDead;

            DrawMeter(new Rect(x, y - 22f, width, 16f));

            foreach (var binding in shown)
            {
                DrawCommandSlot(new Rect(x, y, SlotWidth, SlotHeight), binding, clickable && !down);
                x += SlotWidth + SlotGap;
            }
            if (shown.Count > 0)
                x += GroupGap - SlotGap;

            DrawCheerSlot(new Rect(x, y, SlotWidth, SlotHeight), clickable && !down);
            x += SlotWidth + GroupGap;

            bool judging = commander.CanJudge;
            bool wantsPraise = judging && commander.JudgeableOutcome == CommandOutcome.Obeyed;
            bool wantsScold = judging && commander.JudgeableOutcome == CommandOutcome.Rebelled;
            if (DrawFeedbackSlot(new Rect(x, y, SlotWidth, SlotHeight), "Praise", commander.PraiseKey, BattleIcons.Check, ObeyColor, wantsPraise, clickable && !down))
                commander.Give(Feedback.Praise);
            x += SlotWidth + SlotGap;
            if (DrawFeedbackSlot(new Rect(x, y, SlotWidth, SlotHeight), "Scold", commander.ScoldKey, BattleIcons.Cross, RebelColor, wantsScold, clickable && !down))
                commander.Give(Feedback.Scold);
        }

        void DrawMeter(Rect rect)
        {
            var meter = commander.Meter;
            var previous = GUI.color;
            GUI.color = SlotColor;
            GUI.DrawTexture(rect, Texture2D.whiteTexture);

            // One segment per command it takes to fill.
            int segments = meter.CommandsToFill;
            float segmentWidth = (rect.width - 4f - (segments - 1) * 2f) / segments;
            for (int i = 0; i < segments; i++)
            {
                var segment = new Rect(rect.x + 2f + i * (segmentWidth + 2f), rect.y + 2f, segmentWidth, rect.height - 4f);
                GUI.color = i < meter.Charge ? MeterColor : new Color(0.25f, 0.25f, 0.28f);
                GUI.DrawTexture(segment, Texture2D.whiteTexture);
            }
            GUI.color = previous;

            string label = meter.IsFull
                ? $"COMMAND METER FULL: hold {KeyLabel(commander.GuaranteedModifier)} + 1-{Mathf.Min(commander.Creature.EquippedSkills.Count, commander.SkillSlotKeys.Count)} for a sure skill"
                : "Command Meter";
            GUI.Label(rect, label, meter.IsFull ? MeterLabelFull : MeterLabel);

            if (meter.IsFull)
                DrawGuaranteedSkills(new Rect(rect.x, rect.y - 22f, rect.width, 18f));
        }

        void DrawGuaranteedSkills(Rect row)
        {
            var creature = commander.Creature;
            var skills = creature.EquippedSkills;
            int count = Mathf.Min(skills.Count, commander.SkillSlotKeys.Count);
            if (count == 0)
                return;

            float chipWidth = Mathf.Min(150f, (row.width - (count - 1) * 4f) / count);
            float x = row.x + (row.width - (count * (chipWidth + 4f) - 4f)) / 2f;
            var previous = GUI.color;
            for (int i = 0; i < count; i++)
            {
                var rect = new Rect(x + i * (chipWidth + 4f), row.y, chipWidth, row.height);
                bool usable = creature.CanUse(skills[i]);
                GUI.color = usable ? new Color(0.35f, 0.28f, 0.05f, 0.92f) : SlotColor;
                GUI.DrawTexture(rect, Texture2D.whiteTexture);
                GUI.color = usable ? Color.white : new Color(1f, 1f, 1f, 0.45f);
                GUI.Label(rect, $"{KeyLabel(commander.GuaranteedModifier)}+{KeyLabel(commander.SkillSlotKeys[i])} {skills[i].DisplayName}", ChipLabel);
            }
            GUI.color = previous;
        }

        void DrawCommandSlot(Rect rect, BattleCommander.CommandBinding binding, bool clickable)
        {
            var command = binding.command;
            float remaining = commander.CooldownRemaining(command);
            bool affordable = commander.CanAfford(command);
            bool ready = remaining <= 0f && affordable && clickable;

            Color border = new(1f, 1f, 1f, 0.15f);
            if (lastPress.TryGetValue(command, out var press) && Time.time - press.time < PressFlashSeconds)
            {
                var flash = press.outcome switch
                {
                    CommandOutcome.Obeyed => ObeyColor,
                    CommandOutcome.Rebelled => RebelColor,
                    _ => IgnoredColor,
                };
                border = Color.Lerp(flash, border, (Time.time - press.time) / PressFlashSeconds);
            }

            DrawSlotBackground(rect, border, 2f);

            var previous = GUI.color;
            GUI.color = ready ? Color.white : new Color(1f, 1f, 1f, 0.5f);
            if (command.Icon != null)
            {
                var iconRect = new Rect(rect.x + (rect.width - 26f) / 2f, rect.y + 6f, 26f, 26f);
                GUI.DrawTexture(iconRect, command.Icon.texture, ScaleMode.ScaleToFit);
                GUI.Label(new Rect(rect.x + 2f, rect.y + 32f, rect.width - 4f, rect.height - 34f), command.DisplayName, SlotNameSmall);
            }
            else
            {
                GUI.Label(new Rect(rect.x + 3f, rect.y + 12f, rect.width - 6f, rect.height - 14f), command.DisplayName, SlotName);
            }
            GUI.Label(new Rect(rect.x + 4f, rect.y + 2f, rect.width - 8f, 14f), KeyLabel(binding.key), KeyBadge);
            GUI.color = previous;
            DrawCost(rect, command.ActionCost, affordable);

            // Cooldown: a dark shutter that lifts as it comes back, with the seconds left.
            if (remaining > 0f)
            {
                float total = Mathf.Max(command.CooldownSeconds, remaining);
                float share = total > 0f ? remaining / total : 1f;
                GUI.color = new Color(0f, 0f, 0f, 0.6f);
                GUI.DrawTexture(new Rect(rect.x + 2f, rect.y + 2f, rect.width - 4f, (rect.height - 4f) * share), Texture2D.whiteTexture);
                GUI.color = Color.white;
                if (remaining >= 0.6f)
                    GUI.Label(rect, $"{remaining:0.0}", CooldownLabel);
                GUI.color = previous;
            }

            if (ready && GUI.Button(rect, GUIContent.none, GUIStyle.none))
                commander.TryIssue(command);
        }

        /// <summary>
        /// The action-point cost in the slot's top-right corner, one pip per point (a half pip for
        /// half a point). Free commands say "free". Red when the bar can't pay for it yet.
        /// </summary>
        void DrawCost(Rect slot, float cost, bool affordable)
        {
            var color = affordable ? PointColor : RebelColor;
            if (cost <= 0f)
            {
                var previousContent = GUI.color;
                GUI.color = affordable ? new Color(1f, 1f, 1f, 0.6f) : RebelColor;
                GUI.Label(new Rect(slot.x + 4f, slot.y + 2f, slot.width - 8f, 14f), "free", CostLabel);
                GUI.color = previousContent;
                return;
            }

            const float pip = 7f, pipGap = 2f;
            int whole = Mathf.CeilToInt(cost - 1e-4f);
            float x = slot.xMax - 5f - whole * (pip + pipGap) + pipGap;
            var previous = GUI.color;
            for (int i = 0; i < whole; i++)
            {
                var rect = new Rect(x + i * (pip + pipGap), slot.y + 5f, pip, pip);
                GUI.color = Color.black;
                GUI.DrawTexture(new Rect(rect.x - 1f, rect.y - 1f, rect.width + 2f, rect.height + 2f), Texture2D.whiteTexture);
                GUI.color = color;
                float share = Mathf.Clamp01(cost - i);
                GUI.DrawTexture(new Rect(rect.x, rect.y, rect.width * share, rect.height), Texture2D.whiteTexture);
            }
            GUI.color = previous;
        }

        /// <summary>Cheer!: costs points, speeds up the bar for a few seconds. Lit while it's running.</summary>
        void DrawCheerSlot(Rect rect, bool clickable)
        {
            var points = commander.ActionPoints;
            bool active = points.IsCheered(Time.time);
            bool ready = commander.CanCheer && clickable;

            var border = active ? new Color(CheerColor.r, CheerColor.g, CheerColor.b, 0.9f) : new Color(1f, 1f, 1f, 0.15f);
            DrawSlotBackground(rect, border, active ? 3f : 2f);

            var previous = GUI.color;
            if (active)
            {
                // Drains as the cheer wears off.
                float share = points.CheerSeconds > 0f ? points.CheerRemaining(Time.time) / points.CheerSeconds : 0f;
                GUI.color = new Color(CheerColor.r, CheerColor.g, CheerColor.b, 0.25f);
                GUI.DrawTexture(new Rect(rect.x + 3f, rect.yMax - 3f - (rect.height - 6f) * share, rect.width - 6f, (rect.height - 6f) * share), Texture2D.whiteTexture);
            }

            GUI.color = ready || active ? Color.white : new Color(1f, 1f, 1f, 0.5f);
            GUI.Label(new Rect(rect.x + 3f, rect.y + 12f, rect.width - 6f, rect.height - 14f), "Cheer!", SlotName);
            GUI.Label(new Rect(rect.x + 4f, rect.y + 2f, rect.width - 8f, 14f), KeyLabel(commander.CheerKey), KeyBadge);
            GUI.color = previous;
            DrawCost(rect, points.CheerCost, commander.CanCheer);

            if (ready && GUI.Button(rect, GUIContent.none, GUIStyle.none))
                commander.TryCheer();
        }

        /// <summary>Draws a Praise or Scold slot, lit up when it's the right call right now. True when clicked.</summary>
        bool DrawFeedbackSlot(Rect rect, string label, Key key, Texture2D icon, Color color, bool wanted, bool clickable)
        {
            float pulse = wanted ? 0.65f + 0.35f * Mathf.Sin(Time.time * 14f) : 0f;
            var border = wanted ? new Color(color.r, color.g, color.b, 0.6f + 0.4f * pulse) : new Color(1f, 1f, 1f, 0.15f);
            DrawSlotBackground(rect, border, wanted ? 3f : 2f);

            var previous = GUI.color;
            if (wanted)
            {
                GUI.color = new Color(color.r, color.g, color.b, 0.22f + 0.12f * pulse);
                GUI.DrawTexture(new Rect(rect.x + 3f, rect.y + 3f, rect.width - 6f, rect.height - 6f), Texture2D.whiteTexture);
            }

            float alpha = wanted ? 1f : 0.7f;
            var iconRect = new Rect(rect.x + (rect.width - 24f) / 2f, rect.y + 8f, 24f, 24f);
            GUI.color = new Color(color.r, color.g, color.b, alpha);
            GUI.DrawTexture(iconRect, BattleIcons.Disc);
            GUI.color = new Color(1f, 1f, 1f, alpha);
            GUI.DrawTexture(iconRect, icon);
            GUI.Label(new Rect(rect.x + 2f, rect.y + 34f, rect.width - 4f, 20f), label, SlotNameSmall);
            GUI.Label(new Rect(rect.x + 4f, rect.y + 2f, rect.width - 8f, 14f), KeyLabel(key), KeyBadge);
            GUI.color = previous;

            return clickable && GUI.Button(rect, GUIContent.none, GUIStyle.none);
        }

        static void DrawSlotBackground(Rect rect, Color border, float thickness)
        {
            var previous = GUI.color;
            GUI.color = border;
            GUI.DrawTexture(rect, Texture2D.whiteTexture);
            GUI.color = SlotColor;
            GUI.DrawTexture(new Rect(rect.x + thickness, rect.y + thickness, rect.width - thickness * 2f, rect.height - thickness * 2f), Texture2D.whiteTexture);
            GUI.color = previous;
        }

        // --- Helpers -----------------------------------------------------------------------------

        static string KeyLabel(Key key) => key switch
        {
            Key.LeftShift or Key.RightShift => "Shift",
            Key.Space => "Space",
            _ => key.ToString().Replace("Digit", "").Replace("Numpad", "Num"),
        };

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

        static GUIStyle caption, slotName, slotNameSmall, keyBadge, cooldownLabel, meterLabel, meterLabelFull, chipLabel, costLabel;

        static GUIStyle CostLabel => costLabel ??= new GUIStyle(GUI.skin.label)
        {
            alignment = TextAnchor.UpperRight, fontSize = 9, padding = new RectOffset(0, 0, 0, 0),
            normal = { textColor = Color.white },
        };

        static GUIStyle Caption => caption ??= new GUIStyle(GUI.skin.label)
        {
            alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold, normal = { textColor = Color.white },
        };

        static GUIStyle SlotName => slotName ??= new GUIStyle(GUI.skin.label)
        {
            alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold, fontSize = 13, wordWrap = true,
            normal = { textColor = Color.white },
        };

        static GUIStyle SlotNameSmall => slotNameSmall ??= new GUIStyle(SlotName) { fontSize = 11, alignment = TextAnchor.UpperCenter };

        static GUIStyle KeyBadge => keyBadge ??= new GUIStyle(GUI.skin.label)
        {
            alignment = TextAnchor.UpperLeft, fontSize = 10, fontStyle = FontStyle.Bold, padding = new RectOffset(0, 0, 0, 0),
            normal = { textColor = new Color(1f, 0.85f, 0.3f) },
        };

        static GUIStyle CooldownLabel => cooldownLabel ??= new GUIStyle(GUI.skin.label)
        {
            alignment = TextAnchor.MiddleCenter, fontSize = 16, fontStyle = FontStyle.Bold, normal = { textColor = Color.white },
        };

        static GUIStyle MeterLabel => meterLabel ??= new GUIStyle(GUI.skin.label)
        {
            alignment = TextAnchor.MiddleCenter, fontSize = 10, padding = new RectOffset(0, 0, 0, 0),
            normal = { textColor = new Color(1f, 1f, 1f, 0.75f) },
        };

        static GUIStyle MeterLabelFull => meterLabelFull ??= new GUIStyle(MeterLabel)
        {
            fontStyle = FontStyle.Bold, normal = { textColor = Color.black },
        };

        static GUIStyle ChipLabel => chipLabel ??= new GUIStyle(GUI.skin.label)
        {
            alignment = TextAnchor.MiddleCenter, fontSize = 10, clipping = TextClipping.Clip, padding = new RectOffset(2, 2, 0, 0),
            normal = { textColor = Color.white },
        };
    }

    /// <summary>
    /// Check, cross and disc icons drawn in code, so they look the same on every machine
    /// whatever fonts it has. White on transparent, tinted with GUI.color.
    /// </summary>
    public static class BattleIcons
    {
        const int Size = 64;

        static Texture2D check, cross, disc;

        public static Texture2D Check => check != null ? check : check = Build(CheckCoverage);
        public static Texture2D Cross => cross != null ? cross : cross = Build(CrossCoverage);
        public static Texture2D Disc => disc != null ? disc : disc = Build(DiscCoverage);

        static Texture2D Build(System.Func<Vector2, float> coverage)
        {
            var texture = new Texture2D(Size, Size, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
                hideFlags = HideFlags.HideAndDontSave,
            };
            var pixels = new Color32[Size * Size];
            for (int y = 0; y < Size; y++)
            for (int x = 0; x < Size; x++)
            {
                // Texture rows run bottom-up; work in top-down 0-1 space like the GUI.
                var p = new Vector2((x + 0.5f) / Size, 1f - (y + 0.5f) / Size);
                byte a = (byte)Mathf.RoundToInt(Mathf.Clamp01(coverage(p)) * 255f);
                pixels[y * Size + x] = new Color32(255, 255, 255, a);
            }
            texture.SetPixels32(pixels);
            texture.Apply();
            return texture;
        }

        const float Feather = 1.5f / Size;

        static float DiscCoverage(Vector2 p) => Edge(0.48f - Vector2.Distance(p, new Vector2(0.5f, 0.5f)));

        static float CheckCoverage(Vector2 p)
        {
            const float half = 0.065f;
            var a = new Vector2(0.27f, 0.52f);
            var b = new Vector2(0.43f, 0.68f);
            var c = new Vector2(0.73f, 0.34f);
            return Mathf.Max(Edge(half - SegmentDistance(p, a, b)), Edge(half - SegmentDistance(p, b, c)));
        }

        static float CrossCoverage(Vector2 p)
        {
            const float half = 0.065f;
            const float lo = 0.31f, hi = 0.69f;
            return Mathf.Max(
                Edge(half - SegmentDistance(p, new Vector2(lo, lo), new Vector2(hi, hi))),
                Edge(half - SegmentDistance(p, new Vector2(hi, lo), new Vector2(lo, hi))));
        }

        static float Edge(float signedDistance) => Mathf.Clamp01(signedDistance / Feather + 0.5f);

        static float SegmentDistance(Vector2 p, Vector2 a, Vector2 b)
        {
            var ab = b - a;
            float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude);
            return Vector2.Distance(p, a + ab * t);
        }
    }
}
