using System.Collections.Generic;
using System.Text;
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
        [SerializeField] private string holdPrompt = "[Mantené E] {0}";
        [SerializeField, Tooltip("Added after the main prompt when the lighter can be used.")]
        private string ignitePrompt = "[F] Encender";

        [Header("Workshop: actions")]
        [SerializeField] private string placeCardboardLabel = "Poner el cartón";
        [SerializeField] private string rollLabel = "Enrollar";
        [SerializeField] private string addDoseLabel = "Agregar 1 dosis";
        [SerializeField] private string sealLabel = "Cerrar el tubito";
        [SerializeField] private string attachFuseLabel = "Colocar la mecha";
        [SerializeField] private string discardLabel = "Descartar y empezar de cero";
        [SerializeField] private string recipeBookLabel = "Abrir o cerrar las recetas";

        [Header("Workshop: hints when the held item does not fit the step")]
        [SerializeField] private string needsCardboardHint = "Primero poné un cartón";
        [SerializeField] private string needsRollingHint = "Enrollá el cartón con la mano vacía";
        [SerializeField] private string needsSealingHint = "Cerrá el tubito con la mano vacía";
        [SerializeField] private string needsFuseHint = "Falta la mecha";
        [SerializeField] private string tubeFullHint = "No entra más pólvora";

        [Header("Workshop: names and labels")]
        [SerializeField, Tooltip("{0} = powder")] private string jarName = "frasco de {0}";
        [SerializeField, Tooltip("{0} = product")] private string untestedProduct = "{0} (sin probar)";
        [SerializeField, Tooltip("{0} = product")] private string approvedProduct = "{0} (aprobado)";
        [SerializeField] private string discardTrayLabel = "Descarte";
        [SerializeField] private string notebookLabel = "Recetas";
        [SerializeField, Tooltip("{0} = loaded, {1} = safe maximum")] private string loadReadout = "Carga: {0}/{1}";
        [SerializeField, Tooltip("{0} = powder, {1} = measures")] private string loadReadoutDose = " · {0} x{1}";

        [Header("Test yard")]
        [SerializeField] private string igniteInYardNotice = "Probalo en el patio: apoyalo en el piso y encendelo ahí";
        [SerializeField, Tooltip("{0} = product, {1} = research points")] private string approvalNotice =
            "¡{0} aprobado para la venta! +{1} IP";
        [SerializeField] private string emptyNotice = "No tenía pólvora: apenas largó humo";
        [SerializeField, Tooltip("{0} = loaded, {1} = safe maximum")] private string overloadNotice =
            "Sobrecargado: {0} dosis y aguanta {1}. Reventó antes de tiempo";

        [Header("Day and night")]
        [SerializeField] private string skipToNightLabel = "Adelantar a la noche";
        [SerializeField] private string sleepLabel = "Dormir hasta la mañana";
        [SerializeField, Tooltip("{0} = day number, {1} = hour, {2} = minutes")] private string dayClock =
            "Día {0}  ·  {1:00}:{2:00}  ·  De día";
        [SerializeField, Tooltip("Same numbers, shown at night.")] private string nightClock =
            "Día {0}  ·  {1:00}:{2:00}  ·  De noche";

        [Header("Stand")]
        [SerializeField] private string customerAlert = "¡Hay gente en el puesto!";
        [SerializeField] private string sellLabel = "Vender";
        [SerializeField] private string needsFireworkHint = "Traé un fosforito aprobado para vender";
        [SerializeField] private string notApprovedNotice = "Primero probalo y aprobalo en el patio";

        [Header("Supplies ({0} = material)")]
        [SerializeField, Tooltip("{1} = units left, {2} = capacity")] private string supplyName = "{0} ({1}/{2})";
        [SerializeField] private string outOfStockHint = "Sin {0}: pedí en la PC";
        [SerializeField] private string refillLabel = "Recargar";
        [SerializeField] private string alreadyFullHint = "Ya está lleno";
        [SerializeField] private string wrongSupplyNotice = "Acá no va: esta caja trae {0}";
        [SerializeField, Tooltip("{1} = units")] private string boxName = "caja de {0} (x{1})";
        [SerializeField, Tooltip("{1} = units")] private string boxLabel = "{0}\nx{1}";

        [Header("Online shop")]
        [SerializeField] private string openShopLabel = "Usar la PC";
        [SerializeField] private string shopTitle = "Insumos online";
        [SerializeField, Tooltip("{0} = money")] private string shopBalance = "Tenés ${0}";
        [SerializeField, Tooltip("{0} = pack, {1} = units")] private string packName = "{0}  ·  x{1}";
        [SerializeField, Tooltip("{0} = price")] private string buyLabel = "Comprar  ${0}";
        [SerializeField] private string emergencyLabel = "Te quedaste sin nada: pedir pack de emergencia (gratis)";
        [SerializeField] private string closeLabel = "Cerrar  [Esc]";
        [SerializeField] private string notEnoughMoneyNotice = "No te alcanza la plata";
        [SerializeField] private string orderDeliveredNotice = "¡Llegó tu pedido! Está afuera, al lado de la puerta";

        [Header("Pause and saving")]
        [SerializeField] private string pauseTitle = "Pausa";
        [SerializeField] private string continueLabel = "Seguir  [Esc]";
        [SerializeField] private string saveLabel = "Guardar  [F5]";
        [SerializeField] private string newGameLabel = "Empezar de cero";
        [SerializeField, Tooltip("Shown after the first press, so nobody loses their game by accident.")]
        private string confirmNewGameLabel = "¿Seguro? Se borra lo guardado";
        [SerializeField] private string gameSavedNotice = "Partida guardada";
        [SerializeField] private string saveFailedNotice = "No se pudo guardar la partida";

        [Header("HUD")]
        [SerializeField, Tooltip("{0} = money, {1} = research points")] private string walletReadout = "${0}  ·  {1} IP";

        [Header("Recipe book")]
        [SerializeField] private string bookTitle = "Libro de recetas";
        [SerializeField] private string guidesHeader = "Guías";
        [SerializeField] private string approvedHeader = "Aprobadas";
        [SerializeField] private string noApprovedRecipes = "Todavía no aprobaste ninguna.";
        [SerializeField, Tooltip("{0} = product")] private string guideName = "{0} clásico";
        [SerializeField, Tooltip("{0} = measures, {1} = powder")] private string recipeDose = "{0} dosis de {1}";
        [SerializeField, TextArea, Tooltip("{0} = safe maximum")] private string overloadNote =
            "Carga segura: hasta {0} dosis. Entran más, pero queda sobrecargado.";

        [Header("Story")]
        [SerializeField, TextArea] private string resignationLetter =
            "Renuncio.\n\nMe voy a hacer\nfuegos artificiales.";

        public string IgnitePrompt => ignitePrompt;
        public string PlaceCardboardLabel => placeCardboardLabel;
        public string RollLabel => rollLabel;
        public string AddDoseLabel => addDoseLabel;
        public string SealLabel => sealLabel;
        public string AttachFuseLabel => attachFuseLabel;
        public string DiscardLabel => discardLabel;
        public string RecipeBookLabel => recipeBookLabel;
        public string NeedsCardboardHint => needsCardboardHint;
        public string NeedsRollingHint => needsRollingHint;
        public string NeedsSealingHint => needsSealingHint;
        public string NeedsFuseHint => needsFuseHint;
        public string TubeFullHint => tubeFullHint;
        public string DiscardTrayLabel => discardTrayLabel;
        public string NotebookLabel => notebookLabel;
        public string IgniteInYardNotice => igniteInYardNotice;
        public string EmptyNotice => emptyNotice;
        public string SkipToNightLabel => skipToNightLabel;
        public string SleepLabel => sleepLabel;
        public string CustomerAlert => customerAlert;
        public string SellLabel => sellLabel;
        public string NeedsFireworkHint => needsFireworkHint;
        public string NotApprovedNotice => notApprovedNotice;
        public string RefillLabel => refillLabel;
        public string AlreadyFullHint => alreadyFullHint;
        public string OpenShopLabel => openShopLabel;
        public string ShopTitle => shopTitle;
        public string EmergencyLabel => emergencyLabel;
        public string CloseLabel => closeLabel;
        public string NotEnoughMoneyNotice => notEnoughMoneyNotice;
        public string OrderDeliveredNotice => orderDeliveredNotice;
        public string PauseTitle => pauseTitle;
        public string ContinueLabel => continueLabel;
        public string SaveLabel => saveLabel;
        public string NewGameLabel => newGameLabel;
        public string ConfirmNewGameLabel => confirmNewGameLabel;
        public string GameSavedNotice => gameSavedNotice;
        public string SaveFailedNotice => saveFailedNotice;
        public string BookTitle => bookTitle;
        public string GuidesHeader => guidesHeader;
        public string ApprovedHeader => approvedHeader;
        public string NoApprovedRecipes => noApprovedRecipes;
        public string ResignationLetter => resignationLetter;

        public string FormatGrab(string itemName) => string.Format(grabPrompt, itemName);
        public string FormatPlace(string itemName) => string.Format(placePrompt, itemName);
        public string FormatDrop(string itemName) => string.Format(dropPrompt, itemName);
        public string FormatInteract(string label) => string.Format(interactPrompt, label);
        public string FormatHold(string label) => string.Format(holdPrompt, label);
        public string FormatJar(string chemicalName) => string.Format(jarName, chemicalName);
        public string FormatSupply(string supply, int units, int capacity) => string.Format(supplyName, supply, units, capacity);
        public string FormatOutOfStock(string material) => string.Format(outOfStockHint, material);
        public string FormatWrongSupply(string material) => string.Format(wrongSupplyNotice, material);
        public string FormatBoxName(string material, int units) => string.Format(boxName, material, units);
        public string FormatBoxLabel(string material, int units) => string.Format(boxLabel, Capitalize(material), units);
        public string FormatShopBalance(int money) => string.Format(shopBalance, money);
        public string FormatPack(string pack, int units) => string.Format(packName, pack, units);
        public string FormatBuy(int price) => string.Format(buyLabel, price);
        public string FormatUntested(string productName) => string.Format(untestedProduct, productName);
        public string FormatApproved(string productName) => string.Format(approvedProduct, productName);
        public string FormatApproval(string productName, int points) =>
            string.Format(approvalNotice, Capitalize(productName), points);
        public string FormatOverload(int doses, int maxDoses) => string.Format(overloadNotice, doses, maxDoses);
        public string FormatWallet(int money, int researchPoints) => string.Format(walletReadout, money, researchPoints);
        /// <summary>For TMP's SetText, which fills in the numbers without building a string every minute.</summary>
        public string ClockFormat(bool isDay) => isDay ? dayClock : nightClock;
        public string FormatGuideName(string productName) => Capitalize(string.Format(guideName, productName));
        public string FormatOverloadNote(int maxDoses) => string.Format(overloadNote, maxDoses);

        /// <summary>For example "Carga: 2/3 · Pólvora negra x2".</summary>
        public string FormatLoad(IReadOnlyList<ChemicalDose> doses, int total, int maxDoses)
        {
            var text = new StringBuilder().AppendFormat(loadReadout, total, maxDoses);
            foreach (var dose in doses)
                text.AppendFormat(loadReadoutDose, Capitalize(dose.Chemical.DisplayName), dose.Count);
            return text.ToString();
        }

        /// <summary>For example "Cartón chico + 1 dosis de pólvora negra + mecha corta".</summary>
        public string FormatRecipe(FireworkRecipe recipe)
        {
            var text = new StringBuilder(Capitalize(recipe.Shell.DisplayName));
            foreach (var dose in recipe.Doses)
                text.Append(" + ").AppendFormat(recipeDose, dose.Count, dose.Chemical.DisplayName);
            return text.Append(" + ").Append(recipe.Fuse.DisplayName).ToString();
        }

        public static string Capitalize(string text) =>
            string.IsNullOrEmpty(text) ? text : char.ToUpperInvariant(text[0]) + text.Substring(1);
    }
}
