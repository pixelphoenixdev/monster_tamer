using System.Collections.Generic;
using CreatureGame.Care;
using CreatureGame.Core;
using UnityEngine;

namespace CreatureGame.Overworld
{
    /// <summary>
    /// What the trainer needs to see out in the world: where they are, the time, how the
    /// creature is doing (HP, Sleepiness, and badges like Sleepy or Injured), the purse, and the
    /// latest things that happened.
    /// </summary>
    public class WorldHud : MonoBehaviour
    {
        const int NoticesShown = 3;

        readonly List<string> notices = new();
        GameSession session;
        GUIStyle rich;

        void OnEnable()
        {
            session = GameSession.Instance;
            if (session != null)
                session.Care.Notice += OnNotice;
        }

        void OnDisable()
        {
            if (session != null)
                session.Care.Notice -= OnNotice;
        }

        void OnNotice(string message)
        {
            notices.Add(message);
            if (notices.Count > NoticesShown)
                notices.RemoveAt(0);
            Toast.Show(message);
        }

        /// <summary>The creature's conditions worth flagging, in the order shown.</summary>
        public static List<string> Badges(CareSystem care, float nowHours) =>
            BadgeEntries(care, nowHours).ConvertAll(entry => entry.text);

        /// <summary>The badges, each marked bad (a debuff) or not, so they can be coloured.</summary>
        public static List<(string text, bool bad)> BadgeEntries(CareSystem care, float nowHours)
        {
            var badges = new List<(string, bool)>();
            var creature = care.Creature;
            if (creature.IsAsleep)
                badges.Add(("Asleep", false));
            else if (care.IsSleepy)
                badges.Add(("Sleepy", true));
            if (creature.IsInjured)
                badges.Add(("Injured", true));
            foreach (var effect in creature.Wellness)
                badges.Add(($"{Wellness.DisplayName(effect.kind)} {Mathf.Max(0f, effect.expiresAtHour - nowHours):0.0}h", false));
            foreach (var condition in CareConditions.Active(creature, care.Rules))
                badges.Add((condition.Name, condition.IsDebuff));
            return badges;
        }

        string Percent(CareMeter meter) => $"{CareConditions.GoodValue(session.Creature, meter) * 100f:0}%";

        void OnGUI()
        {
            if (session == null)
                return;
            rich ??= new GUIStyle(GUI.skin.label) { richText = true };

            var clock = session.Clock;
            var creature = session.Creature;
            var world = WorldMapController.Current;
            int hour = Mathf.FloorToInt(clock.Hour);
            int minute = Mathf.FloorToInt((clock.Hour - hour) * 60f);
            string place = world != null && world.Map != null ? world.Map.DisplayName : "The world";
            string night = session.Care.IsNight ? "  <color=#9fb4ff>night</color>" : "";

            var badges = BadgeEntries(session.Care, clock.TotalHours);
            int lines = 5 + (badges.Count > 0 ? 1 : 0) + notices.Count;
            GUILayout.BeginArea(new Rect(10f, 10f, 380f, 12f + lines * 22f), GUI.skin.box);
            GUILayout.Label($"<b>{place}</b>   Day {clock.Day}  {hour:00}:{minute:00}{night}", rich);
            // Full = good, like the bars at the base.
            GUILayout.Label($"{creature.Name}  HP {creature.HpFraction * 100f:0}%   Fullness {Percent(CareMeter.Fullness)}   Energy {Percent(CareMeter.Energy)}", rich);
            GUILayout.Label($"Rest {Percent(CareMeter.Rest)}   Calm {Percent(CareMeter.Calm)}", rich);

            if (badges.Count > 0)
                GUILayout.Label(string.Join("  ·  ", badges.ConvertAll(b => $"<color={(b.bad ? "#ff7d7d" : "#7dff7d")}>{b.text}</color>")), rich);
            GUILayout.Label($"<color=#ffd84d>{session.Base.Coins} coins</color>", rich);

            foreach (var notice in notices)
                GUILayout.Label($"<size=11>{notice}</size>", rich);
            GUILayout.Label("<size=10>WASD move  ·  E use  ·  walk into a sandy gap to travel</size>", rich);
            GUILayout.EndArea();
        }
    }
}
