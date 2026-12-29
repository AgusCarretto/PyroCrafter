using System.Collections.Generic;
using PyroCrafter.Core;
using PyroCrafter.Data;
using PyroCrafter.Economy;
using PyroCrafter.NPC;
using PyroCrafter.Pyrotechnics;
using PyroCrafter.Workshop;
using PyroCrafter.World;
using Unity.Scripting.LifecycleManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace PyroCrafter.Save
{
    /// <summary>
    /// Loads the game when the scene starts, and saves it on request, after sleeping and whenever a day begins.
    /// It runs before everything else, so the other components already wake up with the saved state.
    /// </summary>
    [DefaultExecutionOrder(-100)]
    [NoAutoStaticsCleanup] // ResetFolder does it.
    public sealed class SaveService : MonoBehaviour
    {
        [SerializeField] private InputActionReference quickSaveAction;
        [SerializeField] private GameTextSO texts;
        [SerializeField] private ComponentCatalogSO catalog;
        [SerializeField] private GameSession session;
        [SerializeField] private DayNightCycleManager cycle;
        [SerializeField] private DeliveryPoint delivery;
        [SerializeField, Tooltip("The first one is always there. It takes in whatever has no place of its own.")]
        private AssemblyStation[] stations;
        [SerializeField] private StandShelves shelves;
        [SerializeField] private LaunchStand launchStand;
        [SerializeField] private PlayerInteractor player;
        [SerializeField] private MakerAgent maker;
        [SerializeField] private LogisticsAgent logistics;
        [SerializeField] private GarageDoor garageDoor;

        private static string _folder;

        private SaveFile _file;
        private SaveData _loaded;
        private int _day;
        private bool _isSaveDue;

        /// <summary>Where the save lives. Tests point it elsewhere so they never touch the player's own game.</summary>
        public static string Folder
        {
            get => _folder ?? Application.persistentDataPath;
            set => _folder = value;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetFolder() => _folder = null;

        private void Awake()
        {
            _file = new SaveFile(Folder);
            if (!_file.TryRead(out _loaded)) return;
            session.Restore(_loaded.wallet, _loaded.products, _loaded.stock, _loaded.progression, _loaded.unlockedSkills);
            cycle.Restore(_loaded.clock);
        }

        private void OnEnable()
        {
            quickSaveAction.action.Enable();
            quickSaveAction.action.performed += OnQuickSave;
            EventBus.Subscribe<SaveRequested>(OnSaveRequested);
            EventBus.Subscribe<NewGameRequested>(OnNewGameRequested);
            EventBus.Subscribe<PlayerSlept>(OnPlayerSlept);
            EventBus.Subscribe<TimeChanged>(OnTimeChanged);
        }

        private void OnDisable()
        {
            quickSaveAction.action.performed -= OnQuickSave;
            EventBus.Unsubscribe<SaveRequested>(OnSaveRequested);
            EventBus.Unsubscribe<NewGameRequested>(OnNewGameRequested);
            EventBus.Unsubscribe<PlayerSlept>(OnPlayerSlept);
            EventBus.Unsubscribe<TimeChanged>(OnTimeChanged);
        }

        // Not in Awake: boxes and fireworks need the rest of the scene to be awake.
        private void Start()
        {
            if (_loaded == null) return;
            foreach (var box in _loaded.boxes)
            {
                var component = catalog.Find(box.componentId);
                if (component == null || box.units <= 0) continue;
                if (garageDoor.IsShutIn(box.position)) delivery.Place(component, box.units);
                else delivery.Place(component, box.units, box.position, Quaternion.Euler(0f, box.yaw, 0f));
            }

            foreach (var firework in _loaded.fireworks)
                if (catalog.ReadRecipe(firework.signature) is { } recipe)
                {
                    if (garageDoor.IsShutIn(firework.position)) StationOf(recipe.Shell).RestoreOnDesk(recipe);
                    else StationOf(recipe.Shell).RestoreFirework(recipe, firework.position, firework.rotation);
                }

            foreach (var saved in _loaded.shelves)
                if (catalog.ReadRecipe(saved.signature) is { } recipe)
                {
                    var item = StationOf(recipe.Shell).RestoreOnDesk(recipe);
                    // Whatever no longer has a place stays on the desk instead of getting lost.
                    shelves.TryPut(item, saved.shelf, saved.spot);
                }

            if (!string.IsNullOrEmpty(_loaded.launchStand) && catalog.ReadRecipe(_loaded.launchStand) is { } rocket)
                launchStand.TryPut(StationOf(rocket.Shell).RestoreOnDesk(rocket));
            foreach (var signature in _loaded.hand)
                if (catalog.ReadRecipe(signature) is { } recipe) player.TryHold(StationOf(recipe.Shell).RestoreOnDesk(recipe));
            foreach (var station in _loaded.stations) RestoreStation(station);
            RestoreStaff(_loaded.maker, _loaded.tray, _loaded.logistics);
            _loaded = null;
        }

        private void RestoreStaff(SavedMaker savedMaker, List<SavedTrayItem> tray, SavedLogistics savedLogistics)
        {
            maker.Work?.Restore(savedMaker.recipe, savedMaker.isPaused, savedMaker.progress);
            foreach (var saved in tray)
                if (catalog.ReadRecipe(saved.signature) is { } recipe) maker.Tray.TryPut(StationOf(recipe.Shell).RestoreOnDesk(recipe), saved.spot);

            logistics.Work?.SetPaused(savedLogistics.isPaused);
            // Back to where they had taken it from.
            if (savedLogistics.units > 0 && catalog.Find(savedLogistics.componentId) is { } component) delivery.Place(component, savedLogistics.units);
            if (!string.IsNullOrEmpty(savedLogistics.firework) && catalog.ReadRecipe(savedLogistics.firework) is { } carried)
                maker.Tray.TryPut(StationOf(carried.Shell).RestoreOnDesk(carried));
        }

        // The bench of a product line is not there until it is unlocked.
        private AssemblyStation StationOf(ShellSO shell)
        {
            foreach (var station in stations)
                if (station.Casing == shell && station.isActiveAndEnabled) return station;
            return stations[0];
        }

        // Anything the catalog no longer knows is left out, like with boxes and fireworks.
        private void RestoreStation(SavedStation saved)
        {
            if (saved.step is < AssemblyStep.Flat or > AssemblyStep.Guided || catalog.Find(saved.shellId) is not ShellSO shell)
                return;

            var station = StationOf(shell);
            if (station.Casing != shell) return;

            var chambers = new List<List<ChemicalDose>>();
            foreach (var chamber in saved.chambers)
            {
                var doses = new List<ChemicalDose>();
                foreach (var dose in chamber.doses)
                    if (dose.count > 0 && catalog.Find(dose.chemicalId) is ChemicalSO chemical)
                        doses.Add(new ChemicalDose(chemical, dose.count));
                chambers.Add(doses);
            }

            station.RestoreWork(saved.step, chambers);
        }

        // Sleeping past midnight is two reasons to save at once. Waiting for the end of the frame makes it a single one.
        private void LateUpdate()
        {
            if (_isSaveDue) Save();
        }

        public void Save()
        {
            _isSaveDue = false;
            var isSaved = _file.TryWrite(Capture());
            EventBus.Publish(new NoticeRaised(isSaved ? texts.GameSavedNotice : texts.SaveFailedNotice));
        }

        /// <summary>Forgets the saved game and starts over.</summary>
        public void StartNewGame()
        {
            _file.Delete();
            SceneManager.LoadScene(gameObject.scene.name);
        }

        private SaveData Capture()
        {
            var data = new SaveData
            {
                wallet = session.Wallet, products = session.Products, stock = session.Stock, clock = cycle.Clock,
                progression = session.Progression.State, unlockedSkills = new List<string>(session.UnlockedSkills)
            };
            CaptureStaff(data);
            foreach (var box in delivery.Boxes)
            {
                if (IsCarried(box)) continue;
                data.boxes.Add(new SavedBox
                {
                    componentId = box.Component.Id, units = box.Units,
                    position = box.transform.position, yaw = box.transform.eulerAngles.y
                });
            }

            foreach (var firework in FindObjectsByType<FireworkItem>())
            {
                // Halfway through its fuse there is nothing left to keep.
                if (firework.IsLit || IsCarried(firework)) continue;
                // Written below, in order.
                if (firework.IsHeld && IsInHand(firework)) continue;
                if (launchStand.Rocket == firework)
                {
                    data.launchStand = firework.Recipe.RecipeSignature;
                    continue;
                }

                if (shelves.TryLocate(firework, out var shelf, out var spot))
                {
                    data.shelves.Add(new SavedShelfItem { shelf = shelf, spot = spot, signature = firework.Recipe.RecipeSignature });
                    continue;
                }

                spot = maker.Tray.SpotOf(firework);
                if (spot >= 0)
                {
                    data.tray.Add(new SavedTrayItem { spot = spot, signature = firework.Recipe.RecipeSignature });
                    continue;
                }

                data.fireworks.Add(new SavedFirework
                {
                    signature = firework.Recipe.RecipeSignature,
                    position = firework.transform.position, rotation = firework.transform.rotation
                });
            }

            foreach (var item in player.Held)
                if (item is FireworkItem { IsLit: false } held && held != null) data.hand.Add(held.Recipe.RecipeSignature);

            foreach (var station in stations)
                if (station.Step != AssemblyStep.Empty) data.stations.Add(Capture(station));
            return data;
        }

        private void CaptureStaff(SaveData data)
        {
            if (maker.Work is { } making)
                data.maker = new SavedMaker { recipe = making.ChosenSignature, isPaused = making.IsPaused, progress = making.Progress };
            if (logistics.Work is not { } hauling) return;
            data.logistics.isPaused = hauling.IsPaused;
            switch (hauling.Carried)
            {
                // An empty one is already on its way out.
                case SupplyBox { Units: > 0 } box:
                    data.logistics.componentId = box.Component.Id;
                    data.logistics.units = box.Units;
                    break;
                case FireworkItem firework:
                    data.logistics.firework = firework.Recipe.RecipeSignature;
                    break;
            }
        }

        private bool IsCarried(CarryableProp item) => logistics.Work != null && ReferenceEquals(logistics.Work.Carried, item);

        private static SavedStation Capture(AssemblyStation station)
        {
            var saved = new SavedStation { step = station.Step, shellId = station.Casing.Id };
            foreach (var chamber in station.Chambers)
            {
                var doses = new List<SavedDose>();
                foreach (var dose in chamber) doses.Add(new SavedDose { chemicalId = dose.Chemical.Id, count = dose.Count });
                saved.chambers.Add(new SavedChamber { doses = doses });
            }

            return saved;
        }

        private bool IsInHand(FireworkItem firework)
        {
            foreach (var item in player.Held)
                if (ReferenceEquals(item, firework)) return true;
            return false;
        }

        private void OnTimeChanged(TimeChanged now)
        {
            // The first one only tells which day the game starts on.
            if (_day != 0 && now.Day != _day) _isSaveDue = true;
            _day = now.Day;
        }

        private void OnPlayerSlept(PlayerSlept _) => _isSaveDue = true;

        private void OnSaveRequested(SaveRequested _) => Save();

        private void OnQuickSave(InputAction.CallbackContext _) => Save();

        private void OnNewGameRequested(NewGameRequested _) => StartNewGame();
    }
}
