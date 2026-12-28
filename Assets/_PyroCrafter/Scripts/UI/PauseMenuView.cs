using PyroCrafter.Core;
using PyroCrafter.Data;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace PyroCrafter.UI
{
    /// <summary>
    /// Small pause menu to save or start over. It owns the pause key, so one press closes the screen
    /// in front or opens this menu, but never both.
    /// </summary>
    public sealed class PauseMenuView : MonoBehaviour
    {
        [SerializeField] private InputActionReference pauseAction;
        [SerializeField] private GameTextSO texts;
        [SerializeField, Tooltip("Child toggled on and off; this component must stay enabled to hear the key.")]
        private GameObject panel;
        [SerializeField] private TMP_Text titleLabel;
        [SerializeField] private Button continueButton;
        [SerializeField] private TMP_Text continueLabel;
        [SerializeField] private Button saveButton;
        [SerializeField] private TMP_Text saveLabel;
        [SerializeField] private Button newGameButton;
        [SerializeField] private TMP_Text newGameLabel;

        private bool _isShopOpen;
        private bool _isSkillTreeOpen;
        private bool _isNewGameConfirmed;

        private void Awake()
        {
            titleLabel.text = texts.PauseTitle;
            continueLabel.text = texts.ContinueLabel;
            saveLabel.text = texts.SaveLabel;
            continueButton.onClick.AddListener(() => SetOpen(false));
            saveButton.onClick.AddListener(SaveAndContinue);
            newGameButton.onClick.AddListener(StartNewGame);
            panel.SetActive(false);
        }

        private void OnEnable()
        {
            pauseAction.action.Enable();
            pauseAction.action.performed += OnPausePressed;
            EventBus.Subscribe<ShopToggled>(OnShopToggled);
            EventBus.Subscribe<SkillTreeToggled>(OnSkillTreeToggled);
        }

        private void OnDisable()
        {
            pauseAction.action.performed -= OnPausePressed;
            EventBus.Unsubscribe<ShopToggled>(OnShopToggled);
            EventBus.Unsubscribe<SkillTreeToggled>(OnSkillTreeToggled);
            // Starting over from the menu unloads the scene with time stopped.
            if (panel.activeSelf) Time.timeScale = 1f;
        }

        private void OnShopToggled(ShopToggled shop) => _isShopOpen = shop.IsOpen;

        private void OnSkillTreeToggled(SkillTreeToggled tree) => _isSkillTreeOpen = tree.IsOpen;

        private void OnPausePressed(InputAction.CallbackContext _)
        {
            if (_isShopOpen) EventBus.Publish(new ShopToggled(false));
            else if (_isSkillTreeOpen) EventBus.Publish(new SkillTreeToggled(false));
            else SetOpen(!panel.activeSelf);
        }

        private void SetOpen(bool isOpen)
        {
            _isNewGameConfirmed = false;
            newGameLabel.text = texts.NewGameLabel;
            panel.SetActive(isOpen);
            Time.timeScale = isOpen ? 0f : 1f;
            EventBus.Publish(new ModalToggled(isOpen));
        }

        // Closes the menu so the notice can be read, and fades away as time runs again.
        private void SaveAndContinue()
        {
            SetOpen(false);
            EventBus.Publish(new SaveRequested());
        }

        private void StartNewGame()
        {
            if (_isNewGameConfirmed)
            {
                EventBus.Publish(new NewGameRequested());
                return;
            }

            _isNewGameConfirmed = true;
            newGameLabel.text = texts.ConfirmNewGameLabel;
        }
    }
}
