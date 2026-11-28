using System.Collections.Generic;
using CreatureGame.Base;
using CreatureGame.Core;
using UnityEngine;
using UnityEngine.InputSystem;

namespace CreatureGame.Battle
{
    public static class BattleItems
    {
        /// <summary>
        /// Applies a battle item's effect to the creature it hit, whichever side it's on: a Potion
        /// heals an enemy just as happily. False, with the reason in <paramref name="message"/>,
        /// when it did nothing.
        /// </summary>
        /// <param name="from">Where it was thrown from, for the knockback.</param>
        public static bool TryApply(BattleItemDefinition item, Combatant target, out string message, Vector2? from = null)
        {
            string who = target != null && target.Team == Team.Player ? "your creature" : "the enemy";
            switch (item.Effect)
            {
                case BattleItemEffect.Heal:
                    if (target == null || target.IsDead)
                    {
                        message = $"A {item.DisplayName} can't help it now.";
                        return false;
                    }
                    if (target.CurrentHP >= target.MaxHP)
                    {
                        message = $"The {item.DisplayName} hit {who}, already at full health.";
                        return false;
                    }
                    float healed = target.Heal(target.MaxHP * item.MaxHpFraction);
                    BattleFx.Heal(target.Position);
                    message = $"{item.DisplayName} healed {who} for {healed:0} HP.";
                    return true;

                case BattleItemEffect.Damage:
                    if (target == null || target.IsDead)
                    {
                        message = "There's nothing to hit.";
                        return false;
                    }
                    float before = target.CurrentHP;
                    target.TakeDamage(target.MaxHP * item.MaxHpFraction, from);
                    message = $"{item.DisplayName} hit {who} for {before - target.CurrentHP:0}.";
                    return true;

                default:
                    message = $"{item.DisplayName} can't be used in battle.";
                    return false;
            }
        }

        public static Color ColorOf(ItemDefinition item) => item switch
        {
            CaptureBallDefinition => new Color(0.95f, 0.3f, 0.3f),
            BattleItemDefinition { Effect: BattleItemEffect.Heal } => new Color(1f, 0.5f, 0.8f),
            BattleItemDefinition { Effect: BattleItemEffect.Damage } => new Color(0.55f, 0.5f, 0.45f),
            _ => Color.white,
        };
    }

    /// <summary>
    /// The player's item list in battle: capture balls (when there's a wild creature to catch)
    /// and battle items such as Potion and Rock, drawn from the base's stores. Picking one
    /// starts aiming from the trainer at the screen's left edge; a click throws it at the mouse
    /// and it affects whichever creature it hits. Right-click cancels.
    /// </summary>
    [RequireComponent(typeof(BattleCommander))]
    public class BattleItemMenu : MonoBehaviour
    {
        [SerializeField] Key toggleKey = Key.I;

        const float ReferenceHeight = 720f;
        const float Width = 230f;
        const float MessageSeconds = 4f;

        BattleCommander commander;
        CaptureController capture;
        GameSession session;
        BattleTrainer trainer;
        bool open;
        string lastMessage;
        float messageAt;
        ItemDefinition aiming;
        int aimStartedFrame;
        BattleSessionLink link;
        readonly Dictionary<ItemDefinition, int> missed = new();
        readonly List<ItemDefinition> inFlight = new();
        bool settled;

        public bool IsOpen => open;
        /// <summary>Thrown items that hit nothing: out of the stores for now, picked up again after the fight unless it's lost.</summary>
        public IReadOnlyDictionary<ItemDefinition, int> Missed => missed;
        /// <summary>The item being aimed, or null when not aiming.</summary>
        public ItemDefinition Aiming => aiming;
        public BattleTrainer Trainer => trainer;
        public string LastMessage => lastMessage;

        void Awake()
        {
            commander = GetComponent<BattleCommander>();
            capture = GetComponent<CaptureController>();
        }

        void Start()
        {
            session = GameSession.Instance;
            trainer = BattleTrainer.Create();
            link = GetComponent<BattleSessionLink>();
            if (link == null)
                link = FindFirstObjectByType<BattleSessionLink>();
            if (link != null)
                link.Leaving += SettleMissed;
        }

        void OnDestroy()
        {
            if (link != null)
                link.Leaving -= SettleMissed;
            // Left some other way (e.g. quitting to the menu): nothing was lost, so give them back.
            SettleMissed(knockedOut: false);
            if (trainer != null)
                Destroy(trainer.gameObject);
        }

        /// <summary>
        /// Missed throws are gathered up after the fight, unless the creature was beaten: then
        /// the trainer leaves in a hurry and they stay where they fell.
        /// </summary>
        public void SettleMissed(bool knockedOut)
        {
            if (settled)
                return;
            settled = true;

            // Anything still in the air when the fight ends counts as a miss.
            foreach (var item in inFlight)
                AddMissed(item);
            inFlight.Clear();

            if (!knockedOut && session != null)
                foreach (var pair in missed)
                    session.Base.Stock.Add(pair.Key, pair.Value);
            missed.Clear();
        }

        void AddMissed(ItemDefinition item)
        {
            missed.TryGetValue(item, out int count);
            missed[item] = count + 1;
        }

        void Update()
        {
            var keyboard = Keyboard.current;
            if (keyboard != null && keyboard[toggleKey].wasPressedThisFrame)
            {
                if (aiming != null)
                    CancelAim();
                else
                    open = !open;
            }

            if (aiming == null)
                return;

            var mouse = Mouse.current;
            var camera = Camera.main;
            if (mouse == null || camera == null)
                return;

            Vector2 target = camera.ScreenToWorldPoint(mouse.position.ReadValue());
            trainer.ShowAim(target);

            // Skip the frame the item was picked, so the click that picked it isn't also the throw.
            if (Time.frameCount <= aimStartedFrame)
                return;
            if (mouse.rightButton.wasPressedThisFrame)
                CancelAim();
            else if (mouse.leftButton.wasPressedThisFrame)
                ThrowAt(target);
        }

        int CountOf(ItemDefinition item) => session != null && item != null ? session.Base.Stock.Count(item) : 0;

        void Say(string message)
        {
            lastMessage = message;
            messageAt = Time.time;
        }

        /// <summary>
        /// Picks an item to throw and starts aiming it. False, with a message, when there are none
        /// left or (for a capture ball) when there's nothing here to catch. A ball can be aimed
        /// before the target is weak enough; if it lands too early it bounces off and is picked up
        /// after the fight like a miss.
        /// </summary>
        public bool BeginAim(ItemDefinition item)
        {
            if (session == null || item == null || CountOf(item) <= 0)
            {
                Say(item is CaptureBallDefinition ball ? CaptureController.NoneLeftMessage(ball)
                    : $"No {item?.DisplayName.ToLowerInvariant()}s left.");
                return false;
            }

            if (item is CaptureBallDefinition && (capture == null || !capture.HasCatchableTarget))
            {
                Say("There's nothing here to catch.");
                return false;
            }

            aiming = item;
            aimStartedFrame = Time.frameCount;
            open = false;
            return true;
        }

        public void CancelAim()
        {
            aiming = null;
            if (trainer != null)
                trainer.HideAim();
        }

        /// <summary>
        /// Throws the aimed item toward a world position. It leaves the stores now: used up if it
        /// hits a creature, held in <see cref="Missed"/> until the fight ends if it doesn't.
        /// </summary>
        public ThrownItem ThrowAt(Vector2 target)
        {
            var item = aiming;
            CancelAim();
            if (settled || item == null || CountOf(item) <= 0 || !session.Base.Stock.TryConsume(item))
                return null;
            inFlight.Add(item);

            Vector2 from = trainer.HandPosition;
            Vector2 direction = target - from;
            if (direction.sqrMagnitude < 1e-4f)
                direction = Vector2.right;
            trainer.PlayThrow(direction);
            Say($"Threw a {item.DisplayName.ToLowerInvariant()}.");

            return ThrownItem.Launch(from, direction, BattleItems.ColorOf(item),
                hit => Landed(item, hit, from),
                () => FlewWide(item));
        }

        void FlewWide(ItemDefinition item)
        {
            if (settled || !inFlight.Remove(item))
                return;
            AddMissed(item);
            Say($"The {item.DisplayName.ToLowerInvariant()} missed. You'll pick it up after the fight, if you don't lose.");
        }

        void Landed(ItemDefinition item, Combatant hit, Vector2 from)
        {
            if (settled || !inFlight.Remove(item))
                return;

            switch (item)
            {
                case BattleItemDefinition battleItem:
                    BattleItems.TryApply(battleItem, hit, out string message, from);
                    Say(message);
                    break;

                case CaptureBallDefinition ball:
                    BattleFx.Hit(hit.Position, (hit.Position - from).normalized, BattleItems.ColorOf(ball), 1f, false);
                    if (hit.Team == Team.Player)
                        Say($"The {ball.DisplayName.ToLowerInvariant()} bounced off your creature. Balls do nothing to your own.");
                    else if (capture == null || hit != capture.Target)
                        Say($"The {ball.DisplayName.ToLowerInvariant()} bounced off. That one can't be caught.");
                    else if (capture.ChanceWith(ball) <= 0f)
                    {
                        // Not spent: it bounced off whole and is picked up after the fight.
                        AddMissed(ball);
                        Say($"Too strong still: it shrugged the {ball.DisplayName.ToLowerInvariant()} off. Wear it down, or run it out of stamina.");
                    }
                    else
                    {
                        capture.TryCaptureLanded(ball);
                        Say(capture.LastResult);
                    }
                    break;
            }
        }

        void OnGUI()
        {
            if (session == null)
                return;

            float scale = Screen.height / ReferenceHeight;
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));
            float screenWidth = Screen.width / scale;
            float x = screenWidth - Width - 10f;

            if (aiming != null)
            {
                GUI.Label(new Rect(x, ReferenceHeight - 60f, Width, 50f),
                    $"<b>Throwing {aiming.DisplayName}</b>\nClick to throw, right-click to cancel", Box);
                GUI.matrix = Matrix4x4.identity;
                return;
            }

            if (!open)
            {
                if (!string.IsNullOrEmpty(lastMessage) && Time.time - messageAt < MessageSeconds)
                    GUI.Label(new Rect(x, ReferenceHeight - 90f, Width, 46f), lastMessage, Box);
                if (GUI.Button(new Rect(x, ReferenceHeight - 40f, Width, 30f), $"Items [{toggleKey}]"))
                    open = true;
                GUI.matrix = Matrix4x4.identity;
                return;
            }

            float height = 60f + 26f * RowCount() + (string.IsNullOrEmpty(lastMessage) ? 0f : 44f);
            GUILayout.BeginArea(new Rect(x, ReferenceHeight - height - 10f, Width, height), GUI.skin.box);
            GUILayout.BeginHorizontal();
            GUILayout.Label("<b>Items</b>", Rich);
            if (GUILayout.Button("Close", GUILayout.Width(60f)))
                open = false;
            GUILayout.EndHorizontal();

            if (capture != null && capture.HasCatchableTarget)
                foreach (var ball in capture.BallKinds)
                    if (ball != null && Row(ball.DisplayName, CountOf(ball)))
                        BeginAim(ball);

            foreach (var item in session.BaseRules.battleItems)
                if (item != null && Row(item.DisplayName, CountOf(item)))
                    BeginAim(item);

            if (!string.IsNullOrEmpty(lastMessage))
                GUILayout.Label(lastMessage, Wrapped);
            GUILayout.EndArea();

            GUI.matrix = Matrix4x4.identity;
        }

        int RowCount()
        {
            int rows = session.BaseRules.battleItems.Length;
            if (capture != null && capture.HasCatchableTarget)
                rows += capture.BallKinds.Count;
            return rows;
        }

        static bool Row(string name, int count)
        {
            GUI.enabled = count > 0;
            bool pressed = GUILayout.Button($"{name}  x{count}", LeftButton);
            GUI.enabled = true;
            return pressed;
        }

        static GUIStyle rich;
        static GUIStyle Rich => rich ??= new GUIStyle(GUI.skin.label) { richText = true };

        static GUIStyle box;
        static GUIStyle Box => box ??= new GUIStyle(GUI.skin.box) { richText = true, wordWrap = true, alignment = TextAnchor.MiddleCenter };

        static GUIStyle wrapped;
        static GUIStyle Wrapped => wrapped ??= new GUIStyle(GUI.skin.label) { wordWrap = true };

        static GUIStyle leftButton;
        static GUIStyle LeftButton => leftButton ??= new GUIStyle(GUI.skin.button) { alignment = TextAnchor.MiddleLeft };
    }
}
