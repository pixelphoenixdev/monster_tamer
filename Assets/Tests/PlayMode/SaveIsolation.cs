using System;
using System.IO;
using CreatureGame.Core;
using NUnit.Framework;

namespace CreatureGame.Tests
{
    /// <summary>
    /// Keeps every PlayMode test away from the player's real saves for the whole run, not just
    /// inside the scene tests. A session can outlive the test that made it (an async scene load
    /// finishing after teardown), and it would otherwise autosave into the real save folder
    /// during later tests. Tests that point saves somewhere of their own put them back here, not to null.
    /// </summary>
    [SetUpFixture]
    public class SaveIsolation
    {
        /// <summary>The run-wide throwaway save folder.</summary>
        public static string Directory { get; private set; }

        [OneTimeSetUp]
        public void Isolate()
        {
            Directory = Path.Combine(Path.GetTempPath(), $"creature-tests-{Guid.NewGuid():N}");
            SaveService.DirectoryOverride = Directory;
        }

        [OneTimeTearDown]
        public void Restore()
        {
            // No session may carry on into play with the override gone.
            if (GameSession.Instance != null)
                UnityEngine.Object.DestroyImmediate(GameSession.Instance.gameObject);
            SaveService.DirectoryOverride = null;
            if (System.IO.Directory.Exists(Directory))
                System.IO.Directory.Delete(Directory, recursive: true);
        }
    }
}
