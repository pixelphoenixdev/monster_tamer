using UnityEngine;
using UnityEngine.InputSystem;

namespace CreatureGame.Overworld
{
    /// <summary>Lets the trainer use whatever <see cref="Interactable"/> is nearest, with a hint over it.</summary>
    [RequireComponent(typeof(PlayerCharacter))]
    public class PlayerInteractor : MonoBehaviour
    {
        [SerializeField] Key interactKey = Key.E;

        PlayerCharacter trainer;

        /// <summary>What the trainer would use right now, if anything.</summary>
        public Interactable Target { get; private set; }

        void Awake() => trainer = GetComponent<PlayerCharacter>();

        void Update()
        {
            Target = ChoicePrompt.IsOpen ? null : Interactable.NearestTo(trainer.Position);
            var keyboard = Keyboard.current;
            if (keyboard != null && trainer.InputEnabled && keyboard[interactKey].wasPressedThisFrame)
                TryInteract();
        }

        /// <summary>Uses the nearest thing in reach. Returns false when there's nothing to use or a menu is open.</summary>
        public bool TryInteract()
        {
            if (ChoicePrompt.IsOpen)
                return false;
            var target = Interactable.NearestTo(trainer.Position);
            if (target == null)
                return false;
            target.Interact(trainer);
            return true;
        }

        void OnGUI()
        {
            var camera = Camera.main;
            if (Target == null || camera == null || string.IsNullOrEmpty(Target.Prompt))
                return;

            Vector3 screen = camera.WorldToScreenPoint(Target.Position + new Vector2(0f, 0.8f));
            var style = new GUIStyle(GUI.skin.box) { alignment = TextAnchor.MiddleCenter, richText = true };
            string text = $"[{interactKey}] {Target.Prompt}";
            var size = style.CalcSize(new GUIContent(text));
            GUI.Box(new Rect(screen.x - size.x / 2f, Screen.height - screen.y - size.y, size.x, size.y), text, style);
        }
    }
}
