using UnityEngine;

namespace PyroCrafter.Data
{
    /// <summary>All player-facing text, in one place so it can be edited or localized without touching code.</summary>
    [CreateAssetMenu(menuName = "PyroCrafter/Game Text", fileName = "GameText")]
    public sealed class GameTextSO : ScriptableObject
    {
        [Header("Interaction prompts ({0} = item or action)")]
        [SerializeField] private string grabPrompt = "[E] Agarrar {0}";
        [SerializeField] private string placePrompt = "[E] Apoyar {0}";
        [SerializeField] private string dropPrompt = "[E] Soltar {0}";
        [SerializeField] private string interactPrompt = "[E] {0}";

        [Header("Story")]
        [SerializeField, TextArea] private string resignationLetter =
            "Renuncio.\n\nMe voy a hacer\nfuegos artificiales.";

        public string ResignationLetter => resignationLetter;

        public string FormatGrab(string itemName) => string.Format(grabPrompt, itemName);
        public string FormatPlace(string itemName) => string.Format(placePrompt, itemName);
        public string FormatDrop(string itemName) => string.Format(dropPrompt, itemName);
        public string FormatInteract(string label) => string.Format(interactPrompt, label);
    }
}
