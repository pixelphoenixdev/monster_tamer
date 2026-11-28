using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace CreatureGame.Overworld
{
    /// <summary>
    /// A small on-screen menu: a question, a list of choices and Cancel. Number keys pick a
    /// choice, Escape cancels. The trainer stands still while it's open. Created on first use,
    /// so no scene needs one set up.
    /// </summary>
    public class ChoicePrompt : MonoBehaviour
    {
        public const string CancelLabel = "Cancel";

        static ChoicePrompt instance;

        string title;
        readonly List<string> choices = new();
        Action<int> onChosen;
        int shownFrame = -1;

        /// <summary>
        /// The frame a menu last closed on. A key that closed one (Escape) shouldn't also open
        /// another in the same frame, so other key handlers check this.
        /// </summary>
        public static int LastClosedFrame { get; private set; } = -1;

        public static bool IsOpen => instance != null && instance.onChosen != null;
        public static string Title => IsOpen ? instance.title : null;
        /// <summary>The choices on show, Cancel last. Empty when closed.</summary>
        public static IReadOnlyList<string> Choices => IsOpen ? instance.choices : Array.Empty<string>();

        /// <summary>
        /// Opens the menu. <paramref name="chosen"/> gets the index of the picked choice, or -1 for
        /// Cancel. A Cancel entry (or <paramref name="cancelLabel"/>, e.g. "Leave") is added after the choices.
        /// </summary>
        public static void Show(string title, IReadOnlyList<string> options, Action<int> chosen, string cancelLabel = CancelLabel)
        {
            if (instance == null)
                instance = new GameObject(nameof(ChoicePrompt)).AddComponent<ChoicePrompt>();

            instance.title = title;
            instance.choices.Clear();
            instance.choices.AddRange(options);
            instance.choices.Add(string.IsNullOrEmpty(cancelLabel) ? CancelLabel : cancelLabel);
            instance.onChosen = chosen;
            instance.shownFrame = Time.frameCount;
            SetTrainerInput(false);
        }

        /// <summary>Picks a choice by its index in <see cref="Choices"/>. Picking Cancel's index cancels.</summary>
        public static void Choose(int index)
        {
            if (!IsOpen || index < 0 || index >= instance.choices.Count)
                return;
            Close(index == instance.choices.Count - 1 ? -1 : index);
        }

        public static void Cancel()
        {
            if (IsOpen)
                Close(-1);
        }

        static void Close(int result)
        {
            var callback = instance.onChosen;
            instance.onChosen = null;
            instance.choices.Clear();
            LastClosedFrame = Time.frameCount;
            SetTrainerInput(true);
            callback(result);
        }

        static void SetTrainerInput(bool enabled)
        {
            if (PlayerCharacter.Current != null)
                PlayerCharacter.Current.InputEnabled = enabled;
        }

        void Update()
        {
            var keyboard = Keyboard.current;
            // Not in the frame it opened: the key that opened it (e.g. Escape for the pause menu) would close it again.
            if (!IsOpen || keyboard == null || shownFrame == Time.frameCount)
                return;

            if (keyboard.escapeKey.wasPressedThisFrame)
            {
                Cancel();
                return;
            }
            for (int i = 0; i < choices.Count && i < 9; i++)
                if (keyboard[Key.Digit1 + i].wasPressedThisFrame)
                {
                    Choose(i);
                    return;
                }
        }

        void OnGUI()
        {
            if (!IsOpen)
                return;

            const float width = 300f;
            float height = 40f + choices.Count * 34f;
            var area = new Rect((Screen.width - width) / 2f, (Screen.height - height) / 2f, width, height);
            GUI.Box(area, "");
            GUILayout.BeginArea(new Rect(area.x + 10f, area.y + 8f, width - 20f, height - 16f));
            GUILayout.Label($"<b>{title}</b>", new GUIStyle(GUI.skin.label) { richText = true });
            for (int i = 0; i < choices.Count; i++)
                if (GUILayout.Button($"{i + 1}. {choices[i]}", GUILayout.Height(28f)))
                {
                    Choose(i);
                    break;
                }
            GUILayout.EndArea();
        }

        void OnDestroy()
        {
            if (instance == this)
                instance = null;
        }
    }
}
