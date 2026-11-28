using CreatureGame.Core;
using CreatureGame.Overworld;
using UnityEngine;
using UnityEngine.InputSystem;

namespace CreatureGame.Menus
{
    /// <summary>
    /// Escape at the base or out in the world: resume, look over the trainer or the creature,
    /// feed and care for it, teach it, save, or save and go back to the main menu. The game clock stands still while it's open.
    /// (In battle Escape means running away, so the arena has no pause menu.)
    /// </summary>
    public class PauseMenu : MonoBehaviour
    {
        [SerializeField] Key openKey = Key.Escape;

        public const string Resume = "Resume";
        public const string Character = "Character";
        public const string Creature = "Creature";
        public const string CarePage = "Care";
        public const string Teach = "Teach";
        public const string CompanionPage = "Companion";
        public const string SaveGame = "Save";
        public const string ToMainMenu = "Save and return to main menu";

        static readonly string[] Options = { Resume, Character, Creature, CarePage, Teach, CompanionPage, SaveGame, ToMainMenu };

        const float ReferenceHeight = 720f;
        const int PageWindowId = 0x5A11;

        bool pausedClock;
        StatusPages.Page page;
        Vector2 pageScroll;

        public static bool IsOpen { get; private set; }

        /// <summary>The Character or Creature page on show, or None.</summary>
        public static StatusPages.Page OpenPage { get; private set; }

        void Update()
        {
            var keyboard = Keyboard.current;
            if (keyboard == null || !keyboard[openKey].wasPressedThisFrame)
                return;
            if (page != StatusPages.Page.None)
            {
                ShowMenu(); // Escape on a page goes back to the menu
                return;
            }
            // The same press may have just closed another menu; don't open this one on top of it.
            if (ChoicePrompt.IsOpen || ChoicePrompt.LastClosedFrame == Time.frameCount)
                return;
            if (Base.StationWindow.AnyOpen || Base.StationWindow.LastClosedFrame == Time.frameCount)
                return;
            Open();
        }

        public void Open()
        {
            var session = GameSession.Instance;
            if (session == null || ChoicePrompt.IsOpen)
                return;

            pausedClock = !session.Clock.IsPaused;
            session.Clock.Pause();
            IsOpen = true;
            ShowMenu();
        }

        void ShowMenu()
        {
            SetPage(StatusPages.Page.None);
            ChoicePrompt.Show($"Paused — slot {GameSession.Instance.Slot}", Options, OnChosen);
        }

        void SetPage(StatusPages.Page value)
        {
            page = value;
            OpenPage = value;
            pageScroll = Vector2.zero;
            StatusPages.ClearResult();
            // The prompt hands the trainer back their legs when it closes; a page keeps them still.
            if (value != StatusPages.Page.None && PlayerCharacter.Current != null)
                PlayerCharacter.Current.InputEnabled = false;
        }

        void OnChosen(int choice)
        {
            var session = GameSession.Instance;
            string picked = choice >= 0 ? Options[choice] : Resume;

            var pageFor = PageFor(picked);
            if (session != null && pageFor != StatusPages.Page.None)
            {
                SetPage(pageFor);
                return; // still paused
            }

            IsOpen = false;
            if (session == null)
                return;
            if (pausedClock)
                session.Clock.Resume();
            pausedClock = false;

            switch (picked)
            {
                case SaveGame:
                    session.Save();
                    Toast.Show($"Saved to slot {session.Slot}.");
                    break;
                case ToMainMenu:
                    session.ReturnToMainMenu();
                    break;
            }
        }

        static StatusPages.Page PageFor(string option) => option switch
        {
            Character => StatusPages.Page.Character,
            Creature => StatusPages.Page.Creature,
            CarePage => StatusPages.Page.Care,
            Teach => StatusPages.Page.Teach,
            CompanionPage => StatusPages.Page.Companion,
            _ => StatusPages.Page.None,
        };

        /// <summary>Leaves a page (Character, Creature, Care, Teach) for the pause menu.</summary>
        public void BackToMenu()
        {
            if (page != StatusPages.Page.None)
                ShowMenu();
        }

        void OnGUI()
        {
            var session = GameSession.Instance;
            if (page == StatusPages.Page.None || session == null || session.Clock == null)
                return;

            float scale = Screen.height / ReferenceHeight;
            float width = Screen.width / scale;
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));

            const float pageWidth = 460f;
            var rect = new Rect((width - pageWidth) / 2f, 30f, pageWidth, ReferenceHeight - 60f);
            string title = page.ToString();
            // Modal, so the debug panels underneath don't take the clicks.
            GUI.ModalWindow(PageWindowId, rect, _ => DrawPage(session), title);

            GUI.matrix = Matrix4x4.identity;
        }

        void DrawPage(GameSession session)
        {
            pageScroll = GUILayout.BeginScrollView(pageScroll);
            switch (page)
            {
                case StatusPages.Page.Character: StatusPages.DrawCharacter(session); break;
                case StatusPages.Page.Creature: StatusPages.DrawCreature(session); break;
                case StatusPages.Page.Care: StatusPages.DrawCare(session); break;
                case StatusPages.Page.Teach: StatusPages.DrawTeach(session); break;
                case StatusPages.Page.Companion: StatusPages.DrawCompanion(session); break;
            }
            GUILayout.EndScrollView();

            GUILayout.Space(4);
            if (GUILayout.Button("Back  (Esc)", GUILayout.Height(28f)))
                BackToMenu();
        }

        void OnDisable()
        {
            // Left mid-pause (a scene change): don't leave the clock stopped.
            if (IsOpen && pausedClock && GameSession.Instance != null)
                GameSession.Instance.Clock.Resume();
            IsOpen = false;
            page = StatusPages.Page.None;
            OpenPage = StatusPages.Page.None;
        }
    }
}
