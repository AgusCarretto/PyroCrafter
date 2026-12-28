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

        [Header("Workshop")]
        [SerializeField] private string placePieceLabel = "Colocar pieza";
        [SerializeField] private string shellSlotLabel = "Tubito";
        [SerializeField] private string chemicalSlotLabel = "Pólvora";
        [SerializeField] private string fuseSlotLabel = "Mecha";
        [SerializeField, Tooltip("{0} = product")] private string untestedProduct = "{0} (sin probar)";

        [Header("Story")]
        [SerializeField, TextArea] private string resignationLetter =
            "Renuncio.\n\nMe voy a hacer\nfuegos artificiales.";

        public string PlacePieceLabel => placePieceLabel;
        public string ShellSlotLabel => shellSlotLabel;
        public string ChemicalSlotLabel => chemicalSlotLabel;
        public string FuseSlotLabel => fuseSlotLabel;
        public string ResignationLetter => resignationLetter;

        public string FormatGrab(string itemName) => string.Format(grabPrompt, itemName);
        public string FormatPlace(string itemName) => string.Format(placePrompt, itemName);
        public string FormatDrop(string itemName) => string.Format(dropPrompt, itemName);
        public string FormatInteract(string label) => string.Format(interactPrompt, label);
        public string FormatUntested(string productName) => string.Format(untestedProduct, productName);
    }
}
