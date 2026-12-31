using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using Unity.Scripting.LifecycleManagement;
using PyroCrafter.Core;
using UnityEngine;

namespace PyroCrafter.Data
{
    /// <summary>All player-facing text, in one place so it can be edited or localized without touching code.</summary>
    [CreateAssetMenu(menuName = "PyroCrafter/Game Text", fileName = "GameText")]
    [NoAutoStaticsCleanup] // Its only static is a number format that never changes.
    public sealed class GameTextSO : ScriptableObject
    {
        /// <summary>Also added to the tips of whoever has them from before.</summary>
        public const string ChainTip = "Reacción en cadena: lo que explota en el patio enciende lo que esté apoyado cerca.";

        /// <summary>What the steps of a station are called, which depends on the casing it works with.</summary>
        [Serializable]
        public struct StepTexts
        {
            public string place, open, seal;
            [Tooltip("When what is in hand does not fit the step.")] public string needsCasing, needsOpening, needsSealing, full;
        }

        [Header("Interaction prompts ({0} = item or action)")]
        [SerializeField] private string grabPrompt = "[E / Clic] Agarrar {0}";
        [SerializeField] private string placePrompt = "[E / Clic] Apoyar {0}";
        [SerializeField] private string dropPrompt = "[E / Clic] Soltar {0}";
        [SerializeField] private string interactPrompt = "[E / Clic] {0}";
        [SerializeField] private string holdPrompt = "[Mantené E / Clic] {0}";
        [SerializeField, Tooltip("Added after the main prompt when the lighter can be used.")]
        private string ignitePrompt = "[F] Encender";
        [SerializeField, Tooltip("Added after the main prompt when the held item can be thrown.")]
        private string throwPrompt = "[Clic der.] Lanzar";
        [SerializeField, Tooltip("Added after the main prompt when that one does something else.")] private string dropShortcutPrompt = "[G] Soltar";
        [SerializeField, Tooltip("{0} = held, {1} = how many fit")] private string handReadout = "En mano: {0}/{1}";

        [Header("Workshop: actions")]
        [SerializeField] private string placeCardboardLabel = "Poner el cartón";
        [SerializeField] private string rollLabel = "Enrollar";
        [SerializeField] private string addDoseLabel = "Agregar 1 dosis";
        [SerializeField] private string placeSeparatorLabel = "Colocar el separador";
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
        [SerializeField] private string noMoreChambersHint = "No entran más cámaras";

        [Header("Workshop: capsules")]
        [SerializeField] private StepTexts capsuleSteps = new()
        {
            place = "Poner la cápsula", open = "Abrir la cápsula", seal = "Cerrar la cápsula",
            needsCasing = "Primero poné una cápsula", needsOpening = "Abrí la cápsula con la mano vacía",
            needsSealing = "Cerrá la cápsula con la mano vacía", full = "No entra más en la cápsula"
        };
        [SerializeField] private string noColorHint = "El color va en los bancos del garage";
        [SerializeField] private string secondBenchSign = "Banco 2";

        [Header("Workshop: rockets")]
        [SerializeField] private StepTexts rocketSteps = new()
        {
            place = "Poner el tubo de vuelo", open = "Abrir el tubo", seal = "Cerrar el tubo",
            needsCasing = "Primero poné un tubo de vuelo", needsOpening = "Abrí el tubo con la mano vacía",
            needsSealing = "Cerrá el tubo con la mano vacía", full = "No entra más en el tubo"
        };
        [SerializeField] private string attachStickLabel = "Colocar la varilla guía";
        [SerializeField] private string needsStickHint = "Falta la varilla guía";
        [SerializeField] private string rocketOnlyHint = "Eso es para las cañitas, en el Banco 3";
        [SerializeField, Tooltip("When a second measure would do nothing.")] private string alreadyWhistlesHint = "Con una dosis ya silba";
        [SerializeField, Tooltip("Plain, with whistle and with rain. {0} = product")] private string[] rocketVersions =
            { "{0} tranqui", "{0} silbadora", "{0} de lluvia" };
        [SerializeField] private string thirdBenchSign = "Banco 3";

        [Header("Workshop: fountains")]
        [SerializeField] private StepTexts fountainSteps = new()
        {
            place = "Poner el cono", open = "Armar el cono", seal = "Cerrar el cono",
            needsCasing = "Primero poné un cono", needsOpening = "Armá el cono con la mano vacía",
            needsSealing = "Cerrá el cono con la mano vacía", full = "No entra más en el cono"
        };
        [SerializeField, Tooltip("With only powder, and with pigments. {0} = product")] private string[] fountainVersions = { "{0}", "{0} de color" };
        [SerializeField] private string fourthBenchSign = "Banco 4";

        [Header("Workshop: names and labels")]
        [SerializeField, Tooltip("{0} = powder")] private string jarName = "frasco de {0}";
        [SerializeField, Tooltip("{0} = product. One entry per number of chambers.")] private string[] productByChambers =
            { "{0}", "{0} doble", "{0} triple" };
        [SerializeField, Tooltip("{0} = product")] private string untestedProduct = "{0} (sin probar)";
        [SerializeField, Tooltip("{0} = product")] private string approvedProduct = "{0} (aprobado)";
        [SerializeField, Tooltip("Same, for feminine names. {0} = product")] private string approvedFeminineProduct = "{0} (aprobada)";
        [SerializeField] private string discardTrayLabel = "Descarte";
        [SerializeField] private string notebookLabel = "Recetas";
        [SerializeField, Tooltip("Before the load, once there can be more than one chamber. {0} = chamber, {1} = maximum")]
        private string chamberReadout = "Cámara {0}/{1} · ";
        [SerializeField, Tooltip("{0} = loaded, {1} = safe maximum")] private string loadReadout = "Carga: {0}/{1}";
        [SerializeField, Tooltip("{0} = powder, {1} = measures")] private string loadReadoutDose = " · {0} x{1}";

        [Header("Test yard")]
        [SerializeField] private string onlyInYardNotice = "Solo se enciende en el patio";
        [SerializeField, Tooltip("For rockets: held, or lying on the ground.")] private string needsStandNotice =
            "En la mano no: ponela en el soporte o parada en el piso del patio";
        [SerializeField, Tooltip("Same, for fountains.")] private string needsGroundNotice = "En la mano no: apoyalo en el piso del patio y encendelo con [F]";
        [SerializeField] private string placeOnStandLabel = "Colocar en el soporte";
        [SerializeField] private string standTakenHint = "Ya hay una cañita en el soporte";
        [SerializeField] private string burstInHandNotice = "¡Te reventó en la mano! Así no cuenta: lanzalo antes";
        [SerializeField] private string burstOutsideNotice = "Reventó fuera del patio: así no cuenta";
        [SerializeField, Tooltip("Before the reason, when there are several chambers. {0} = chamber")]
        private string failedChamber = "Cámara {0}: ";
        [SerializeField] private string emptyNotice = "No tenía pólvora: apenas largó humo";
        [SerializeField, Tooltip("{0} = loaded, {1} = safe maximum")] private string overloadNotice =
            "Sobrecargado: {0} dosis y aguanta {1}. Reventó antes de tiempo";

        [Header("Progress ({0} = XP, {1} = money)")]
        [SerializeField] private string approvalReward = "¡Receta aprobada! +{0} XP · +{1}";
        [SerializeField] private string repeatReward = "+{0} XP · +{1}";
        [SerializeField, Tooltip("{0} = level")] private string levelUp = "¡Nivel {0}! +1 punto de habilidad";
        [SerializeField, Tooltip("When a level gives several. {0} = level, {1} = skill points")] private string levelUpMany =
            "¡Nivel {0}! +{1} puntos de habilidad";
        [SerializeField, Tooltip("{0} = level")] private string levelReadout = "Nivel {0}";
        [SerializeField, Tooltip("{0} = XP, {1} = XP for the next level")] private string xpReadout = "{0}/{1} XP";
        [SerializeField, Tooltip("{0} = skill points")] private string skillPointsReadout = "Puntos de habilidad: {0}  [Tab]";

        [Header("Skill tree")]
        [SerializeField] private string skillTreeTitle = "Árbol de habilidades";
        [SerializeField, Tooltip("{0} = skill points")] private string skillPointsBalance = "Puntos disponibles: {0}";
        [SerializeField] private string skillTreeRoot = "Tu emprendimiento";
        [SerializeField, Tooltip("Products, shop and staff, in that order.")] private string[] branchNames =
            { "Productos / Taller", "Eficiencia / Tienda", "Empleados" };
        [SerializeField, Tooltip("While no skill is being pointed at.")] private string skillDetailHint =
            "Pasá el mouse por una habilidad para ver qué hace y cuánto cuesta";
        [SerializeField, Tooltip("{0} = price, {1} = what is missing")] private string skillCost = "Cuesta {0}  ·  {1}";
        [SerializeField] private string closeSkillTreeLabel = "Cerrar  [Tab]";
        [SerializeField] private string skillUnlocked = "Desbloqueado";
        [SerializeField] private string skillComingSoon = "Próximamente";
        [SerializeField, Tooltip("{0} = skill it needs")] private string skillNeedsParent = "Necesita: {0}";
        [SerializeField, Tooltip("{0} = price")] private string skillPrice = "Desbloquear por {0}";
        [SerializeField, Tooltip("{0} = price")] private string skillTooExpensive = "Cuesta {0}";
        [SerializeField] private string onePoint = "1 punto";
        [SerializeField, Tooltip("{0} = points")] private string manyPoints = "{0} puntos";
        [SerializeField, Tooltip("{0} = skill")] private string skillUnlockedNotice = "¡Desbloqueaste {0}!";
        [SerializeField, Tooltip("{0} = skill it needs")] private string lockedSupplyHint = "Se desbloquea con {0}  [Tab]";
        [SerializeField, Tooltip("{0} = pack")] private string lockedPackName = "{0}  ·  bloqueado";

        [Header("Day and night")]
        [SerializeField] private string skipToNightLabel = "Adelantar a la noche";
        [SerializeField] private string sleepLabel = "Dormir hasta la mañana";
        [SerializeField, Tooltip("{0} = day number, {1} = hour, {2} = minutes")] private string dayClock =
            "Día {0}  ·  {1:00}:{2:00}  ·  De día";
        [SerializeField, Tooltip("Same numbers, shown at night.")] private string nightClock =
            "Día {0}  ·  {1:00}:{2:00}  ·  De noche";

        [Header("Stand")]
        [SerializeField] private string customerAlert = "¡Hay gente en el puesto!";
        [SerializeField, Tooltip("{0} = money")] private string saleToast = "¡Vendido!  +{0}";
        [SerializeField] private string sellLabel = "Vender";
        [SerializeField] private string chargeLabel = "Cobrar lo del estante";
        [SerializeField] private string displayLabel = "Exhibir en el estante";
        [SerializeField] private string shelfFullHint = "El estante está lleno";
        [SerializeField] private string shelfHint = "Para exhibir productos aprobados";
        [SerializeField] private string needsFireworkHint = "Traé un producto aprobado para vender";
        [SerializeField] private string notApprovedNotice = "Primero probalo y aprobalo en el patio";

        [Header("Staff")]
        [SerializeField, Tooltip("{0} = product, {1} = its measures, {2} = how it is going")] private string makerStatus = "Armador:  {0} ({1})  ·  {2}";
        [SerializeField, Tooltip("{0} = how it is going")] private string logisticsStatus = "Logístico:  {0}";
        [SerializeField] private string makingStatus = "Fabricando";
        [SerializeField, Tooltip("{0} = material")] private string noStockStatus = "Sin stock de {0}";
        [SerializeField] private string trayFullStatus = "Bandeja llena";
        [SerializeField] private string pausedStatus = "Pausado";
        [SerializeField] private string idleStatus = "Esperando trabajo";
        [SerializeField, Tooltip("{0} = item")] private string fetchingStatus = "Va a buscar {0}";
        [SerializeField, Tooltip("{0} = item")] private string carryingStatus = "Lleva {0}";
        [SerializeField] private string makerNeedsRecipeHint = "Armador:  primero aprobá un fosforito en el patio";
        [SerializeField] private string nextRecipeLabel = "Cambiar receta";
        [SerializeField] private string pauseLabel = "Pausar";
        [SerializeField] private string resumeLabel = "Reanudar";
        [SerializeField] private string trayHint = "Acá el Armador deja lo que termina";
        [SerializeField] private string trayLabel = "Listos";

        [Header("Signs")]
        [SerializeField, TextArea] private string standSign = "Pirotecnia";
        [SerializeField] private string launchStandSign = "Cañitas";
        [SerializeField] private string garageSign = "Garage";
        [SerializeField, TextArea, Tooltip("On what covers a bench that is not used yet. {0} = what is made there")] private string coveredBench =
            "{0}\n<size=50%>Se desbloquea en el árbol</size>";

        [Header("Garage door")]
        [SerializeField] private string openDoorLabel = "Abrir la puerta";
        [SerializeField] private string closeDoorLabel = "Cerrar la puerta";
        [SerializeField, Tooltip("{0} = skill it needs")] private string garageLockedNotice = "Garage con candado: se abre con {0}  [Tab]";
        [SerializeField, TextArea] private string yardSign = "Zona de prueba\n<size=60%>Acá sí se enciende</size>";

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
        [SerializeField, Tooltip("{0} = money")] private string shopMoney = "Tenés {0}";
        [SerializeField, Tooltip("{0} = pack, {1} = units")] private string packName = "{0}  ·  x{1}";
        [SerializeField, Tooltip("{0} = price")] private string buyFor = "Comprar  {0}";
        [SerializeField] private string emergencyLabel = "Te quedaste sin nada: pedir pack de emergencia (gratis)";
        [SerializeField] private string closeLabel = "Cerrar  [Esc]";
        [SerializeField] private string notEnoughMoneyNotice = "No te alcanza la plata";
        [SerializeField] private string orderDeliveredNotice = "¡Llegó tu pedido! Está afuera, al lado de la puerta";

        [Header("Pause and saving")]
        [SerializeField] private string pauseTitle = "Pausa";
        [SerializeField] private string continueLabel = "Seguir  [Esc]";
        [SerializeField] private string saveLabel = "Guardar  [F5]";
        [SerializeField] private string masterVolumeLabel = "General";
        [SerializeField] private string effectsVolumeLabel = "Efectos";
        [SerializeField] private string ambienceVolumeLabel = "Ambiente";
        [SerializeField] private string qualityLabel = "Calidad";
        [SerializeField] private string highQualityName = "Alta (PC)";
        [SerializeField] private string lightQualityName = "Liviana (Integrated)";
        [SerializeField, Tooltip("{0}: from 0 to 100.")] private string percentFormat = "{0} %";
        [SerializeField] private string newGameLabel = "Empezar de cero";
        [SerializeField, Tooltip("Shown after the first press, so nobody loses their game by accident.")]
        private string confirmNewGameLabel = "¿Seguro? Se borra lo guardado";
        [SerializeField] private string gameSavedNotice = "Partida guardada";
        [SerializeField] private string saveFailedNotice = "No se pudo guardar la partida";

        [Header("Recipe book")]
        [SerializeField] private string bookTitle = "Libro de recetas";
        [SerializeField] private string guidesHeader = "Guías";
        [SerializeField] private string approvedHeader = "Aprobadas";
        [SerializeField] private string noApprovedRecipes = "Todavía no aprobaste ninguna.";
        [SerializeField, Tooltip("{0} = product")] private string guideName = "{0} clásico";
        [SerializeField, Tooltip("Same, for feminine names. {0} = product")] private string feminineGuideName = "{0} clásica";
        [SerializeField, Tooltip("Group of approved recipes. {0} = product, {1} = chambers, {2} = powder")]
        private string approvedGroup = "{0} ({1})  ·  dosis de {2}";
        [SerializeField, Tooltip("Same, for recipes that mix powders. {0} = product, {1} = chambers")]
        private string approvedMixedGroup = "{0} ({1})";
        [SerializeField, Tooltip("Same, for what takes pigments: each one goes by its letter. {0} = product, {1} = chambers")]
        private string approvedColorGroup = "{0} ({1})  ·  pólvora y colores";
        [SerializeField, Tooltip("When a group goes on in the next page. {0} = product")] private string continuedGroup = "{0}  (sigue)";
        [SerializeField, Tooltip("{0} = its key")] private string previousPage = "[{0}] Anterior";
        [SerializeField, Tooltip("{0} = its key")] private string nextPage = "Siguiente [{0}]";
        [SerializeField, Tooltip("{0} = page, {1} = how many there are")] private string pageNumber = "{0}/{1}";
        [SerializeField] private string oneChamber = "1 cámara";
        [SerializeField, Tooltip("{0} = chambers")] private string manyChambers = "{0} cámaras";
        [SerializeField, TextArea(4, 10)] private string bookTips =
            "<size=130%><b><color=#FFB638>Probar y progresar</color></b></size>\n[F] enciende, solo en el patio: apoyado en el piso o en la mano. " +
            "Si lo prendés en la mano, lanzalo con clic derecho antes de que reviente.\n" +
            "Cada tiro bueno en el patio da XP y la mitad de su precio. La primera vez que aprobás una receta, 5 veces más XP. " +
            "Vender también suma un poco.\n" + ChainTip + "\nCada nivel da 1 punto de habilidad: gastalo con [Tab].";
        [SerializeField, Tooltip("{0} = measures, {1} = powder")] private string recipeDose = "{0} dosis de {1}";
        [SerializeField, TextArea, Tooltip("{0} = safe maximum")] private string overloadNote =
            "Carga segura: hasta {0} dosis. Entran más, pero queda sobrecargado.";

        [Header("Story")]
        [SerializeField, TextArea] private string resignationLetter =
            "Renuncio.\n\nMe voy a hacer\nfuegos artificiales.";

        public string IgnitePrompt => ignitePrompt;
        public string ThrowPrompt => throwPrompt;
        public string DropShortcutPrompt => dropShortcutPrompt;
        public string AddDoseLabel => addDoseLabel;
        public string PlaceSeparatorLabel => placeSeparatorLabel;
        public string AttachFuseLabel => attachFuseLabel;
        public string DiscardLabel => discardLabel;
        public string RecipeBookLabel => recipeBookLabel;
        public string SecondBenchSign => secondBenchSign;
        public string ThirdBenchSign => thirdBenchSign;
        public string AttachStickLabel => attachStickLabel;
        public string NeedsStickHint => needsStickHint;
        public string AlreadyWhistlesHint => alreadyWhistlesHint;
        public string FourthBenchSign => fourthBenchSign;
        public string PlaceOnStandLabel => placeOnStandLabel;
        public string StandTakenHint => standTakenHint;
        public string LaunchStandSign => launchStandSign;
        public string GarageSign => garageSign;
        public string OpenDoorLabel => openDoorLabel;
        public string CloseDoorLabel => closeDoorLabel;
        public string NeedsFuseHint => needsFuseHint;
        public string NoMoreChambersHint => noMoreChambersHint;
        public string DiscardTrayLabel => discardTrayLabel;
        public string NotebookLabel => notebookLabel;
        public string OnlyInYardNotice => onlyInYardNotice;
        public string BurstInHandNotice => burstInHandNotice;
        public string BurstOutsideNotice => burstOutsideNotice;
        public string SkillTreeTitle => skillTreeTitle;
        public string SkillTreeRoot => skillTreeRoot;
        public string CloseSkillTreeLabel => closeSkillTreeLabel;
        public string SkillDetailHint => skillDetailHint;
        public string BookTips => bookTips;
        public string SkipToNightLabel => skipToNightLabel;
        public string SleepLabel => sleepLabel;
        public string CustomerAlert => customerAlert;
        public string SellLabel => sellLabel;
        public string ChargeLabel => chargeLabel;
        public string DisplayLabel => displayLabel;
        public string ShelfFullHint => shelfFullHint;
        public string ShelfHint => shelfHint;
        public string NeedsFireworkHint => needsFireworkHint;
        public string NotApprovedNotice => notApprovedNotice;
        public string MakingStatus => makingStatus;
        public string TrayFullStatus => trayFullStatus;
        public string PausedStatus => pausedStatus;
        public string IdleStatus => idleStatus;
        public string MakerNeedsRecipeHint => makerNeedsRecipeHint;
        public string NextRecipeLabel => nextRecipeLabel;
        public string PauseLabel => pauseLabel;
        public string ResumeLabel => resumeLabel;
        public string TrayHint => trayHint;
        public string TrayLabel => trayLabel;
        public string StandSign => standSign;
        public string YardSign => yardSign;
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

        public string VolumeLabelOf(VolumeChannel channel) => channel switch
        {
            VolumeChannel.Master => masterVolumeLabel,
            VolumeChannel.Effects => effectsVolumeLabel,
            _ => ambienceVolumeLabel
        };

        public string QualityLabel => qualityLabel;

        public string QualityNameOf(GraphicsLevel level) => level == GraphicsLevel.Light ? lightQualityName : highQualityName;

        /// <param name="share">From 0 to 1.</param>
        public string FormatPercent(float share) => string.Format(percentFormat, Mathf.RoundToInt(share * 100f));
        public string NewGameLabel => newGameLabel;
        public string ConfirmNewGameLabel => confirmNewGameLabel;
        public string GameSavedNotice => gameSavedNotice;
        public string SaveFailedNotice => saveFailedNotice;
        public string BookTitle => bookTitle;
        public string GuidesHeader => guidesHeader;
        public string ApprovedHeader => approvedHeader;
        public string NoApprovedRecipes => noApprovedRecipes;
        public string ResignationLetter => resignationLetter;

        /// <summary>For what cannot be lit nor thrown from the hand.</summary>
        public string NeedsStandNoticeOf(ShellSO shell) => shell.Pours ? needsGroundNotice : needsStandNotice;

        /// <summary>Asked every frame: it only hands over texts that already exist.</summary>
        public StepTexts StepsOf(ShellSO shell) => shell.Kind switch
        {
            ShellKind.Capsule => capsuleSteps,
            ShellKind.Rocket => rocketSteps,
            ShellKind.Fountain => fountainSteps,
            _ => new StepTexts
            {
                place = placeCardboardLabel, open = rollLabel, seal = sealLabel,
                needsCasing = needsCardboardHint, needsOpening = needsRollingHint, needsSealing = needsSealingHint, full = tubeFullHint
            }
        };

        /// <summary>Where a material goes, for a station whose casing does not take it.</summary>
        public string RefusalOf(CraftComponentSO material) => material is ChemicalSO { IsPigment: true } ? noColorHint : rocketOnlyHint;

        public string FormatSale(int price) => string.Format(saleToast, FormatMoney(price));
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
        public string FormatShopBalance(decimal money) => string.Format(shopMoney, FormatMoney(money));
        public string FormatPack(string pack, int units) => string.Format(packName, pack, units);
        public string FormatBuy(int price) => string.Format(buyFor, FormatMoney(price));
        public string FormatLockedPack(string pack) => string.Format(lockedPackName, pack);
        public string FormatLockedSupply(SkillNodeSO skill) => string.Format(lockedSupplyHint, skill.DisplayName);
        public string FormatGarageLocked(SkillNodeSO skill) => string.Format(garageLockedNotice, skill.DisplayName);
        public string FormatCovered(string product) => string.Format(coveredBench, product);
        public string FormatUntested(FireworkRecipe recipe) => string.Format(untestedProduct, FormatProduct(recipe));
        public string FormatApproved(FireworkRecipe recipe) =>
            string.Format(recipe.Shell.IsFeminine ? approvedFeminineProduct : approvedProduct, FormatProduct(recipe));
        public string FormatContinuedGroup(FireworkRecipe recipe) => string.Format(continuedGroup, Capitalize(FormatProduct(recipe)));
        public string FormatPreviousPage(string key) => string.Format(previousPage, key);
        public string FormatNextPage(string key) => string.Format(nextPage, key);
        public string FormatPageNumber(int page, int count) => string.Format(pageNumber, page, count);
        public string FormatApprovalReward(int xp, decimal money) => string.Format(approvalReward, xp, FormatMoney(money));
        public string FormatRepeatReward(int xp, decimal money) => string.Format(repeatReward, xp, FormatMoney(money));
        public string FormatLevelUp(int level, int points) => string.Format(points == 1 ? levelUp : levelUpMany, level, points);
        public string FormatLevel(int level) => string.Format(levelReadout, level);
        public string FormatHand(int count, int capacity) => string.Format(handReadout, count, capacity);
        public string FormatXp(int xp, int xpForNextLevel) => string.Format(xpReadout, xp, xpForNextLevel);
        public string FormatSkillPoints(int points) => string.Format(skillPointsReadout, points);
        public string FormatSkillBalance(int points) => string.Format(skillPointsBalance, points);
        public string FormatSkillUnlocked(SkillNodeSO skill) => string.Format(skillUnlockedNotice, skill.DisplayName);
        public string FormatLogisticsStatus(string status) => string.Format(logisticsStatus, status);
        public string FormatNoStockStatus(string material) => string.Format(noStockStatus, material);
        public string FormatFetchingStatus(string item) => string.Format(fetchingStatus, item);
        public string FormatCarryingStatus(string item) => string.Format(carryingStatus, item);

        /// <summary>For example "Armador:  fosforito doble (2+3)  ·  Fabricando". Without a recipe there is nothing to tell.</summary>
        public string FormatMakerStatus(FireworkRecipe recipe, string status) =>
            recipe == null ? null : string.Format(makerStatus, FormatProduct(recipe), FormatApprovedMix(recipe), status);

        public string BranchName(SkillBranch branch) => branchNames[(int)branch];

        public string FormatSkillStatus(SkillNodeSO skill, SkillStatus status) => status switch
        {
            SkillStatus.Unlocked => skillUnlocked,
            SkillStatus.ComingSoon => skillComingSoon,
            SkillStatus.NeedsParent => string.Format(skillNeedsParent, skill.Parent.DisplayName),
            SkillStatus.TooExpensive => string.Format(skillTooExpensive, FormatPoints(skill.Cost)),
            _ => string.Format(skillPrice, FormatPoints(skill.Cost))
        };

        /// <summary>With the price even when something else is missing first.</summary>
        public string FormatSkillDetail(SkillNodeSO skill, SkillStatus status)
        {
            var text = FormatSkillStatus(skill, status);
            return status == SkillStatus.NeedsParent ? string.Format(skillCost, FormatPoints(skill.Cost), text) : text;
        }

        private string FormatPoints(int points) => points == 1 ? onePoint : string.Format(manyPoints, points);

        /// <summary>For example "$2,50". Always the same, whatever the language of the computer.</summary>
        public static string FormatMoney(decimal money) => "$" + money.ToString("N2", LocalNumbers);

        private static readonly NumberFormatInfo LocalNumbers = new() { NumberDecimalSeparator = ",", NumberGroupSeparator = "." };

        /// <summary>For example "fosforito doble", "cañita silbadora" or "volcán de color".</summary>
        public string FormatProduct(FireworkRecipe recipe) => string.Format(recipe.Shell.Kind switch
        {
            ShellKind.Rocket => rocketVersions[recipe.Chambers.Count > 1 ? 2 : recipe.HasWhistle ? 1 : 0],
            ShellKind.Fountain => fountainVersions[recipe.Chambers.Any(chamber => chamber.HasPigment) ? 1 : 0],
            _ => productByChambers[Mathf.Min(recipe.Chambers.Count, productByChambers.Length) - 1]
        }, recipe.Shell.ProductName);

        /// <summary>Why a firework failed, naming the chamber if there are several.</summary>
        public string FormatFailure(FireworkRecipe recipe)
        {
            var chamber = recipe.Chambers[recipe.FailedChamber];
            var reason = chamber.Validity == MixValidity.Empty
                ? emptyNotice
                : string.Format(overloadNotice, chamber.TotalDoses, recipe.Shell.MaxDoses);
            return recipe.Chambers.Count > 1 ? string.Format(failedChamber, recipe.FailedChamber + 1) + reason : reason;
        }

        /// <summary>For TMP's SetText, which fills in the numbers without building a string every minute.</summary>
        public string ClockFormat(bool isDay) => isDay ? dayClock : nightClock;
        public string FormatGuideName(FireworkRecipe recipe) => recipe.Shell.NeedsToStand
            ? Capitalize(FormatProduct(recipe))
            : Capitalize(string.Format(recipe.Shell.IsFeminine ? feminineGuideName : guideName, FormatProduct(recipe)));
        public string FormatOverloadNote(int maxDoses) => string.Format(overloadNote, maxDoses);

        /// <summary>For example "Cámara 1/2 · Carga: 2/3 · Pólvora negra x2". With a single chamber, it is not mentioned.</summary>
        public string FormatLoad(int chamber, int maxChambers, IReadOnlyList<ChemicalDose> doses, int total, int maxDoses)
        {
            var text = new StringBuilder();
            if (maxChambers > 1) text.AppendFormat(chamberReadout, chamber, maxChambers);
            text.AppendFormat(loadReadout, total, maxDoses);
            foreach (var dose in doses)
                text.AppendFormat(loadReadoutDose, Capitalize(dose.Chemical.DisplayName), dose.Count);
            return text.ToString();
        }

        /// <summary>For example "Cartón chico + 1 dosis de pólvora negra + mecha corta".</summary>
        public string FormatRecipe(FireworkRecipe recipe)
        {
            var text = new StringBuilder(Capitalize(recipe.Shell.DisplayName));
            for (var i = 0; i < recipe.Chambers.Count; i++)
            {
                if (i > 0) text.Append(" + ").Append(recipe.Shell.Separator.DisplayName);
                foreach (var dose in recipe.Chambers[i].Doses)
                    text.Append(" + ").AppendFormat(recipeDose, dose.Count, dose.Chemical.DisplayName);
            }

            if (recipe.Shell.Stick != null) text.Append(" + ").Append(recipe.Shell.Stick.DisplayName);
            return text.Append(" + ").Append(recipe.Fuse.DisplayName).ToString();
        }

        /// <summary>
        /// Title for approved recipes that can share a line, such as "Fosforito doble (2 cámaras) · dosis de pólvora negra".
        /// There can be dozens of them, so each one is only its doses.
        /// </summary>
        public string FormatApprovedGroup(FireworkRecipe recipe)
        {
            var product = Capitalize(FormatProduct(recipe));
            var chambers = recipe.Chambers.Count == 1 ? oneChamber : string.Format(manyChambers, recipe.Chambers.Count);
            if (recipe.Shell.TakesColor) return string.Format(approvedColorGroup, product, chambers);
            return IsSinglePowder(recipe)
                ? string.Format(approvedGroup, product, chambers, recipe.Chambers[0].Doses[0].Chemical.DisplayName)
                : string.Format(approvedMixedGroup, product, chambers);
        }

        /// <summary>
        /// For example "1+3", or "2 R1 + 1 A2" with pigments: first the powder, then each of the others by its letter.
        /// The powders are named only when there are several.
        /// </summary>
        public static string FormatApprovedMix(FireworkRecipe recipe) => recipe.Shell.TakesColor
            ? string.Join(" + ", recipe.Chambers.Select(FormatStage))
            : IsSinglePowder(recipe)
            ? string.Join("+", recipe.Chambers.Select(chamber => chamber.TotalDoses))
            : string.Join(" + ", recipe.Chambers.Select(chamber =>
                string.Join(", ", chamber.Doses.Select(dose => $"{dose.Count} {dose.Chemical.DisplayName}"))));

        private static string FormatStage(Chamber chamber) => string.Join(" ", chamber.Doses.Where(dose => !dose.Chemical.Explodes)
            .OrderBy(dose => dose.Chemical.Symbol, StringComparer.Ordinal).Select(dose => $"{InColor(dose.Chemical)}{dose.Count}")
            .Prepend(chamber.Doses.Where(dose => dose.Chemical.Explodes).Sum(dose => dose.Count).ToString()));

        /// <summary>The letter of a pigment, or of the whistle, in its own colour, light enough to be read on the dark page.</summary>
        public static string InColor(ChemicalSO pigment)
        {
            var color = pigment.SparkColor / Mathf.Max(0.01f, pigment.SparkColor.maxColorComponent);
            return $"<b><color=#{ColorUtility.ToHtmlStringRGB(Color.Lerp(color, Color.white, 0.35f))}>{pigment.Symbol}</color></b>";
        }

        private static bool IsSinglePowder(FireworkRecipe recipe) =>
            recipe.Chambers.SelectMany(chamber => chamber.Doses).Select(dose => dose.Chemical).Distinct().Count() == 1;

        public static string Capitalize(string text) =>
            string.IsNullOrEmpty(text) ? text : char.ToUpperInvariant(text[0]) + text.Substring(1);
    }
}
