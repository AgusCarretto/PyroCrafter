using System;
using System.Collections.Generic;
using PyroCrafter.Data;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace PyroCrafter.UI
{
    /// <summary>
    /// A text in several pages, turned with two keys or, when the mouse is free, with two buttons.
    /// It only listens while it can be seen, so the same keys are free the rest of the time.
    /// </summary>
    public sealed class PagedText : MonoBehaviour
    {
        private const string KeyboardGroup = "Keyboard&Mouse";

        [SerializeField] private GameTextSO texts;
        [SerializeField] private TMP_Text body;
        [SerializeField, Tooltip("Hidden while everything fits in one page.")] private GameObject pager;
        [SerializeField] private TMP_Text pageLabel;
        [SerializeField] private Button previousButton;
        [SerializeField] private TMP_Text previousLabel;
        [SerializeField] private Button nextButton;
        [SerializeField] private TMP_Text nextLabel;
        [SerializeField] private InputActionReference previousAction;
        [SerializeField] private InputActionReference nextAction;

        private IReadOnlyList<string> _pages = Array.Empty<string>();

        public int Page { get; private set; }
        public int PageCount => _pages.Count;

        private void Awake()
        {
            previousLabel.text = texts.FormatPreviousPage(KeyOf(previousAction));
            nextLabel.text = texts.FormatNextPage(KeyOf(nextAction));
            previousButton.onClick.AddListener(() => Turn(-1));
            nextButton.onClick.AddListener(() => Turn(1));
        }

        private void OnEnable()
        {
            previousAction.action.Enable();
            nextAction.action.Enable();
            previousAction.action.performed += OnPrevious;
            nextAction.action.performed += OnNext;
        }

        private void OnDisable()
        {
            previousAction.action.performed -= OnPrevious;
            nextAction.action.performed -= OnNext;
        }

        /// <summary>Stays on the page that was being read, if there still is one.</summary>
        public void Show(IReadOnlyList<string> pages)
        {
            _pages = pages;
            Turn(0);
        }

        private void OnPrevious(InputAction.CallbackContext _) => Turn(-1);

        private void OnNext(InputAction.CallbackContext _) => Turn(1);

        private void Turn(int step)
        {
            if (_pages.Count == 0) return;
            Page = Mathf.Clamp(Page + step, 0, _pages.Count - 1);
            body.text = _pages[Page];
            pager.SetActive(_pages.Count > 1);
            pageLabel.text = texts.FormatPageNumber(Page + 1, _pages.Count);
            previousButton.interactable = Page > 0;
            nextButton.interactable = Page < _pages.Count - 1;
        }

        private static string KeyOf(InputActionReference action) => action.action.GetBindingDisplayString(group: KeyboardGroup);
    }
}
