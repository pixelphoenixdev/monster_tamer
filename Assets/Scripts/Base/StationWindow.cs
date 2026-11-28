using CreatureGame.Core;
using CreatureGame.Overworld;
using UnityEngine;
using UnityEngine.InputSystem;

namespace CreatureGame.Base
{
    /// <summary>
    /// Something in the yard that opens its own window when used, like the training post or the
    /// farm. Only one window is up at a time; while it is, the trainer stands still, and Escape
    /// or Leave closes it.
    /// </summary>
    public abstract class StationWindow : Interactable
    {
        const float ReferenceHeight = 720f;
        const float WindowWidth = 460f;

        static StationWindow open;

        Vector2 scroll;
        int openedFrame = -1;

        /// <summary>True while any station's window is up.</summary>
        public static bool AnyOpen => open != null;

        /// <summary>The frame a station window last closed on, so the Escape that closed it doesn't also pause.</summary>
        public static int LastClosedFrame { get; private set; } = -1;

        /// <summary>The station whose window is up, or null.</summary>
        protected static StationWindow Open => open;

        public bool IsWindowOpen => open == this;

        protected abstract string WindowTitle { get; }

        /// <summary>A GUI window id no other window uses.</summary>
        protected abstract int WindowId { get; }

        /// <summary>The window's contents, inside a scroll view.</summary>
        protected abstract void DrawContents(GameSession session);

        protected virtual void OnWindowOpened() { }

        public override bool CanInteract => GameSession.Instance != null && !AnyOpen;

        protected void OpenWindow()
        {
            if (open != null)
                return;
            open = this;
            openedFrame = Time.frameCount;
            scroll = Vector2.zero;
            OnWindowOpened();
            if (PlayerCharacter.Current != null)
                PlayerCharacter.Current.InputEnabled = false;
        }

        protected void CloseWindow()
        {
            if (open != this)
                return;
            open = null;
            LastClosedFrame = Time.frameCount;
            if (PlayerCharacter.Current != null)
                PlayerCharacter.Current.InputEnabled = true;
        }

        protected virtual void Update()
        {
            var keyboard = Keyboard.current;
            if (open == this && keyboard != null && openedFrame != Time.frameCount && keyboard.escapeKey.wasPressedThisFrame)
                CloseWindow();
        }

        void OnGUI()
        {
            var session = GameSession.Instance;
            if (open != this || session == null || session.Clock == null)
                return;

            float scale = Screen.height / ReferenceHeight;
            float width = Screen.width / scale;
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));

            var rect = new Rect((width - WindowWidth) / 2f, 30f, WindowWidth, ReferenceHeight - 60f);
            // Modal, so the debug panels underneath don't take the clicks.
            GUI.ModalWindow(WindowId, rect, _ => DrawWindow(session), WindowTitle);

            GUI.matrix = Matrix4x4.identity;
        }

        void DrawWindow(GameSession session)
        {
            scroll = GUILayout.BeginScrollView(scroll);
            DrawContents(session);
            GUILayout.EndScrollView();

            GUILayout.Space(4);
            if (GUILayout.Button("Leave  (Esc)", GUILayout.Height(28f)))
                CloseWindow();
        }

        protected override void OnDisable()
        {
            CloseWindow();
            base.OnDisable();
        }
    }
}
