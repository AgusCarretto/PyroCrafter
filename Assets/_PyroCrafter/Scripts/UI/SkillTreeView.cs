using System.Collections.Generic;
using DG.Tweening;
using PyroCrafter.Core;
using PyroCrafter.Data;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace PyroCrafter.UI
{
    /// <summary>
    /// The skill tree seen from above: the root on top and one column per branch, each skill under the one it needs.
    /// It is laid out from the data, so adding a skill needs no work here. Time keeps going while it is open.
    /// </summary>
    public sealed class SkillTreeView : MonoBehaviour
    {
        private const float PopSeconds = 0.2f;
        private const float LineWidth = 4f;

        [SerializeField] private InputActionReference toggleAction;
        [SerializeField] private GameTextSO texts;
        [SerializeField] private SkillTreeSO tree;
        [SerializeField, Tooltip("Child toggled on and off; this component must stay enabled to hear the key.")]
        private GameObject panel;
        [SerializeField] private TMP_Text titleLabel;
        [SerializeField] private TMP_Text pointsLabel;
        [SerializeField] private TMP_Text rootLabel;
        [SerializeField, Tooltip("Products, shop and staff, in that order.")] private TMP_Text[] branchLabels;
        [SerializeField] private Button closeButton;
        [SerializeField] private TMP_Text closeLabel;
        [SerializeField, Tooltip("Holds the lines, behind the nodes. Its top centre is where the tree starts.")] private RectTransform lines;
        [SerializeField, Tooltip("Holds the nodes, in the same place as the lines.")] private RectTransform content;
        [SerializeField, Tooltip("Copied once per skill.")] private SkillNodeView nodeTemplate;
        [SerializeField, Tooltip("Copied once per connection.")] private Image lineTemplate;
        [SerializeField, Tooltip("Below the tree: whatever the mouse is over, in full.")] private TMP_Text detailName;
        [SerializeField] private TMP_Text detailDescription;
        [SerializeField] private TMP_Text detailStatus;
        [SerializeField] private Color hintColor = new(0.6f, 0.64f, 0.7f);
        [SerializeField, Tooltip("Of a line that leads to something still out of reach.")] private Color lineColor = new(0.3f, 0.34f, 0.42f);
        [SerializeField, Tooltip("Between two skills that hang from the same one.")] private float siblingSpacing = 296f;
        [SerializeField, Tooltip("From the top of the tree to the first row.")] private float firstRow = 172f;
        [SerializeField] private float rowHeight = 134f;

        private readonly Dictionary<SkillNodeSO, SkillNodeView> _nodes = new();
        private readonly Dictionary<SkillNodeSO, List<Image>> _links = new();
        private SkillNodeView _hovered;
        private Color _nameColor;
        private bool _isModalOpen;

        private void Awake()
        {
            titleLabel.text = texts.SkillTreeTitle;
            rootLabel.text = texts.SkillTreeRoot;
            closeLabel.text = texts.CloseSkillTreeLabel;
            closeButton.onClick.AddListener(() => EventBus.Publish(new SkillTreeToggled(false)));
            _nameColor = detailName.color;
            Build();
            ShowDetail();
            panel.SetActive(false);
        }

        private void OnEnable()
        {
            toggleAction.action.Enable();
            toggleAction.action.performed += OnTogglePressed;
            EventBus.Subscribe<SkillTreeToggled>(OnToggled);
            EventBus.Subscribe<ModalToggled>(OnModalToggled);
            EventBus.Subscribe<ProgressChanged>(OnProgressChanged);
            EventBus.Subscribe<SkillStatusChanged>(OnStatusChanged);
        }

        private void OnDisable()
        {
            toggleAction.action.performed -= OnTogglePressed;
            EventBus.Unsubscribe<SkillTreeToggled>(OnToggled);
            EventBus.Unsubscribe<ModalToggled>(OnModalToggled);
            EventBus.Unsubscribe<ProgressChanged>(OnProgressChanged);
            EventBus.Unsubscribe<SkillStatusChanged>(OnStatusChanged);
        }

        private void Build()
        {
            var positions = new Dictionary<SkillNodeSO, Vector2>();
            var top = Vector2.zero;
            for (var i = 0; i < branchLabels.Length; i++)
            {
                branchLabels[i].text = texts.BranchName((SkillBranch)i);
                Connect(top, branchLabels[i].rectTransform.anchoredPosition);
            }

            // Parents come first in the asset, so the one above is always placed already.
            foreach (var node in tree.Nodes)
            {
                var branch = branchLabels[(int)node.Branch].rectTransform.anchoredPosition;
                var above = node.Parent != null ? positions[node.Parent] : new Vector2(branch.x, rowHeight - firstRow);
                var (index, count) = PlaceAmongSiblings(node);
                var position = new Vector2(above.x + (index - (count - 1) / 2f) * siblingSpacing, above.y - rowHeight);
                positions.Add(node, position);
                _links.Add(node, Connect(node.Parent != null ? above : branch, position));

                var view = Instantiate(nodeTemplate, content);
                view.name = node.Id;
                ((RectTransform)view.transform).anchoredPosition = position;
                view.gameObject.SetActive(true);
                view.Show(node);
                view.HoverChanged += OnHoverChanged;
                _nodes.Add(node, view);
            }
        }

        private (int Index, int Count) PlaceAmongSiblings(SkillNodeSO node)
        {
            var index = 0;
            var count = 0;
            foreach (var other in tree.Nodes)
            {
                if (other.Parent != node.Parent || other.Branch != node.Branch) continue;
                if (other == node) index = count;
                count++;
            }

            return (index, count);
        }

        // Down, across and down again. The cards cover both ends, and a straight one is a single piece.
        private List<Image> Connect(Vector2 from, Vector2 to)
        {
            var pieces = new List<Image>();
            var turn = (from.y + to.y) / 2f;
            if (Mathf.Approximately(from.x, to.x)) AddPiece(from, to);
            else
            {
                AddPiece(from, new Vector2(from.x, turn));
                AddPiece(new Vector2(from.x, turn), new Vector2(to.x, turn));
                AddPiece(new Vector2(to.x, turn), to);
            }

            return pieces;

            void AddPiece(Vector2 start, Vector2 end)
            {
                var line = Instantiate(lineTemplate, lines);
                line.gameObject.SetActive(true);
                line.color = lineColor;
                line.rectTransform.anchoredPosition = (start + end) / 2f;
                // As much longer as it is wide, so the corners close.
                line.rectTransform.sizeDelta = new Vector2(Mathf.Abs(end.x - start.x) + LineWidth, Mathf.Abs(end.y - start.y) + LineWidth);
                pieces.Add(line);
            }
        }

        // Another screen already open keeps the key for itself.
        private void OnTogglePressed(InputAction.CallbackContext _)
        {
            if (panel.activeSelf || !_isModalOpen) EventBus.Publish(new SkillTreeToggled(!panel.activeSelf));
        }

        private void OnToggled(SkillTreeToggled toggle)
        {
            if (panel.activeSelf == toggle.IsOpen) return;
            panel.SetActive(toggle.IsOpen);
            EventBus.Publish(new ModalToggled(toggle.IsOpen));
            if (!toggle.IsOpen) return;

            panel.transform.DOKill(true);
            panel.transform.DOScale(1f, PopSeconds).From(0.95f).SetEase(Ease.OutBack).SetUpdate(true).SetLink(panel);
        }

        private void OnModalToggled(ModalToggled modal) => _isModalOpen = modal.IsOpen;

        private void OnProgressChanged(ProgressChanged progress) =>
            pointsLabel.text = texts.FormatSkillBalance(progress.SkillPoints);

        private void OnStatusChanged(SkillStatusChanged change)
        {
            if (!_nodes.TryGetValue(change.Node, out var view)) return;
            view.ShowStatus(change.Status);
            var isWithinReach = change.Status is SkillStatus.Unlocked or SkillStatus.Available;
            foreach (var piece in _links[change.Node])
            {
                piece.color = isWithinReach ? view.Accent : lineColor;
                // Over the grey ones that share a stretch with it.
                if (isWithinReach) piece.transform.SetAsLastSibling();
            }

            if (_hovered == view) ShowDetail();
        }

        private void OnHoverChanged(SkillNodeView view, bool isHovered)
        {
            if (!isHovered && _hovered != view) return;
            _hovered = isHovered ? view : null;
            ShowDetail();
        }

        private void ShowDetail()
        {
            var node = _hovered != null ? _hovered.Node : null;
            detailName.text = node != null ? node.DisplayName : texts.SkillDetailHint;
            detailName.color = node != null ? _nameColor : hintColor;
            detailDescription.text = node != null ? node.Description : string.Empty;
            detailStatus.text = node != null ? texts.FormatSkillDetail(node, _hovered.Status) : string.Empty;
            if (node != null) detailStatus.color = _hovered.Accent;
        }
    }
}
