namespace CreatureGame.Core
{
    /// <summary>
    /// How the next <see cref="GameSession"/> should begin: a new game in some slot, or carrying on
    /// the game saved there. Set by the main menu just before it loads the base; taken (and so
    /// cleared) by the session as it wakes. With no request, a session behaves as it always did:
    /// slot 1, loaded if there's a save, which is what playing a scene straight from the editor wants.
    /// </summary>
    public static class SessionStart
    {
        public class Request
        {
            public int slot = 1;
            public bool newGame;
        }

        static Request pending;

        public static bool HasRequest => pending != null;

        public static void NewGame(int slot) => pending = new Request { slot = slot, newGame = true };

        public static void Continue(int slot) => pending = new Request { slot = slot, newGame = false };

        /// <summary>The pending request, or null; either way nothing is pending afterwards.</summary>
        public static Request Take()
        {
            var request = pending;
            pending = null;
            return request;
        }
    }
}
