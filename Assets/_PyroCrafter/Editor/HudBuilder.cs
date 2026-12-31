using System.Collections.Generic;
using PyroCrafter.Core;
using PyroCrafter.Data;
using PyroCrafter.UI;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace PyroCrafter.Editor
{
    /// <summary>The interface: everything on screen shares these colours, corners and margins.</summary>
    public static partial class Phase1SceneBuilder
    {
        private const float Margin = 28f;

        // Over the world: see-through, but dark enough to read white text at noon.
        private static readonly Color Slate = new(0.075f, 0.085f, 0.115f, 0.84f);
        // A screen of its own.
        private static readonly Color Board = new(0.085f, 0.097f, 0.13f, 0.99f);
        private static readonly Color BoardLight = new(0.145f, 0.165f, 0.215f);
        private static readonly Color Edge = new(1f, 1f, 1f, 0.1f);
        private static readonly Color Cream = new(0.96f, 0.92f, 0.84f);
        private static readonly Color Muted = new(0.62f, 0.66f, 0.73f);
        private static readonly Color Amber = new(1f, 0.71f, 0.22f);
        private static readonly Color Green = new(0.42f, 0.84f, 0.56f);
        // On amber, and on the paper labels of the world.
        private static readonly Color Ink = new(0.13f, 0.14f, 0.19f);

        private static readonly Vector2 Middle = new(0.5f, 0.5f);
        private static readonly Vector2 TopLeft = new(0f, 1f);
        private static readonly Vector2 Top = new(0.5f, 1f);
        private static readonly Vector2 Bottom = new(0.5f, 0f);
        private static readonly Vector2 LeftSide = new(0f, 0.5f);
        private static readonly Vector2 RightSide = new(1f, 0.5f);

        // The keys had no mouse button at first. Whatever was written by hand since then is respected.
        private static void UpgradeTexts(GameTextSO texts)
        {
            var so = new SerializedObject(texts);
            foreach (var field in new[] { "grabPrompt", "placePrompt", "dropPrompt", "interactPrompt" }) Replace(field, "[E] ", "[E / Clic] ");
            Replace("holdPrompt", "[Mantené E] ", "[Mantené E / Clic] ");
            Replace("shelfHint", "Para exhibir fosforitos aprobados", "Para exhibir productos aprobados");
            Replace("needsFireworkHint", "Traé un fosforito aprobado", "Traé un producto aprobado");
            Replace("noColorHint", "El color va en las cápsulas, en el Banco 2", "El color va en los bancos del garage");
            Replace("noColorHint", "El color va en el Banco 2 o en el Banco 3", "El color va en los bancos del garage");
            var tips = so.FindProperty("bookTips");
            if (!tips.stringValue.Contains(GameTextSO.ChainTip)) tips.stringValue = tips.stringValue.Replace("\nCada nivel", $"\n{GameTextSO.ChainTip}\nCada nivel");
            Replace("bookTips", "<size=130%><b>Probar y progresar</b></size>", "<size=130%><b><color=#FFB638>Probar y progresar</color></b></size>");
            so.ApplyModifiedPropertiesWithoutUndo();

            void Replace(string field, string old, string fresh)
            {
                var text = so.FindProperty(field);
                if (text.stringValue.StartsWith(old)) text.stringValue = fresh + text.stringValue.Substring(old.Length);
            }
        }

        private static void BuildHud(Transform root, GameTextSO texts, List<RecipeGuideSO> guides, ShopConfigSO shopConfig)
        {
            var hud = new GameObject("HUD", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster)) { layer = LayerMask.NameToLayer("UI") };
            hud.transform.SetParent(root);
            hud.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = hud.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            // A dark rim keeps it visible over the sky and over the pavement.
            var crosshair = Icon("Crosshair", hud.transform, Middle, Vector2.zero, 12f, ArtShapes.Dot, new Color(0f, 0f, 0f, 0.45f));
            Icon("Dot", crosshair.transform, Middle, Vector2.zero, 7f, ArtShapes.Dot, new Color(1f, 1f, 1f, 0.95f));

            var readout = Card("Craft Readout", hud.transform, Middle, new Vector2(0f, -220f), new Vector2(400f, 44f), Slate, 12f);
            var readoutLabel = Label("Text", readout.transform, Middle, Vector2.zero, Vector2.zero, 25f, Amber, TextAlignmentOptions.Center);
            Stretch(readoutLabel, 0f, 0f);
            BuildPrompt(hud);

            var bar = Card("Hold Bar", hud.transform, Middle, new Vector2(0f, -255f), new Vector2(264f, 14f), Slate, 7f, hasEdge: false);
            var fill = Card("Fill", bar.transform, LeftSide, new Vector2(3f, 0f), new Vector2(258f, 8f), Amber, 4f, hasEdge: false);

            var notice = Card("Notice", hud.transform, Top, new Vector2(0f, -Margin), new Vector2(600f, 58f), Slate);
            var noticeLabel = Label("Text", notice.transform, Middle, Vector2.zero, Vector2.zero, 28f, Cream, TextAlignmentOptions.Center);
            Stretch(noticeLabel, 0f, 0f);

            var wallet = Card("Wallet", hud.transform, Vector2.one, new Vector2(-Margin, -Margin), new Vector2(230f, 56f), Slate);
            Icon("Coin", wallet.transform, LeftSide, new Vector2(16f, 0f), 28f, ArtShapes.Icon("Coin"), Amber);
            var walletLabel = Label("Text", wallet.transform, RightSide, new Vector2(-18f, 0f), new Vector2(164f, 46f), 31f, Cream, TextAlignmentOptions.Right);
            walletLabel.fontStyle = FontStyles.Bold;

            var clock = Card("Clock", hud.transform, TopLeft, new Vector2(Margin, -Margin), new Vector2(392f, 56f), Slate);
            var clockIcon = Icon("Phase", clock.transform, LeftSide, new Vector2(16f, 0f), 28f, ArtShapes.Icon("Sun"), Amber);
            var clockLabel = Label("Text", clock.transform, LeftSide, new Vector2(56f, 0f), new Vector2(326f, 46f), 25f, Cream, TextAlignmentOptions.Left);

            // Down in the corner of the hand it talks about.
            var held = Card("Hand Readout", hud.transform, new Vector2(1f, 0f), new Vector2(-Margin, Margin), new Vector2(190f, 48f), Slate, 12f);
            var heldLabel = Label("Text", held.transform, Middle, Vector2.zero, new Vector2(174f, 40f), 24f, Cream, TextAlignmentOptions.Center);

            var view = new SerializedObject(hud.AddComponent<HudView>());
            Assign(view, "texts", texts);
            Assign(view, "handPanel", held.gameObject);
            Assign(view, "handLabel", heldLabel);
            Assign(view, "clockLabel", clockLabel);
            Assign(view, "clockIcon", clockIcon);
            Assign(view, "dayIcon", ArtShapes.Icon("Sun"));
            Assign(view, "nightIcon", ArtShapes.Icon("Moon"));
            Assign(view, "noticePanel", notice.rectTransform);
            Assign(view, "noticeLabel", noticeLabel);
            Assign(view, "walletPanel", wallet.transform);
            Assign(view, "walletLabel", walletLabel);
            Assign(view, "readoutPanel", readout.rectTransform);
            Assign(view, "readoutLabel", readoutLabel);
            Assign(view, "holdBar", bar.gameObject);
            Assign(view, "holdFill", fill.rectTransform);
            view.ApplyModifiedPropertiesWithoutUndo();

            BuildProgress(hud, texts);
            BuildSaleToast(hud, texts);
            BuildStandAlert(hud, texts);
            // From here on, whatever comes is drawn over the darkened world.
            BuildScreenShade(hud);
            // Before the book, which can still be read on top of it.
            BuildSkillTreeView(hud, texts);
            BuildRecipeBook(hud, texts, guides);
            BuildShopView(hud, texts, shopConfig);
            BuildPauseMenu(hud, texts);
            BuildRewardToast(hud, texts);
            // Last, so it is drawn over the screens: buying and saving answer through it.
            notice.transform.SetAsLastSibling();
            BuildEventSystem(root);
        }

        private static void BuildEventSystem(Transform root)
        {
            var events = new GameObject("Event System", typeof(EventSystem));
            events.transform.SetParent(root);
            var module = events.AddComponent<InputSystemUIInputModule>();
            module.point = Action("Point", "UI");
            module.leftClick = Action("Click", "UI");
            module.scrollWheel = Action("ScrollWheel", "UI");
            module.move = Action("Navigate", "UI");
            module.submit = Action("Submit", "UI");
        }

        private static void BuildPrompt(GameObject hud)
        {
            var row = new GameObject("Interaction Prompt", typeof(RectTransform)).GetComponent<RectTransform>();
            row.SetParent(hud.transform, false);
            row.anchoredPosition = new Vector2(0f, -296f);
            // Rows go down from here, so the hold bar and the readout stay above them.
            row.sizeDelta = Vector2.zero;

            var chip = Card("Chip Template", row, Middle, Vector2.zero, new Vector2(300f, 52f), Slate);
            var cap = Card("Key", chip.transform, LeftSide, new Vector2(12f, 0f), new Vector2(40f, 34f), Cream, 8f, hasEdge: false);
            var key = Label("Text", cap.transform, Middle, Vector2.zero, Vector2.zero, 20f, Ink, TextAlignmentOptions.Center);
            key.fontStyle = FontStyles.Bold;
            Stretch(key, 0f, 0f);
            var action = Label("Action", chip.transform, Middle, Vector2.zero, Vector2.zero, 26f, Cream, TextAlignmentOptions.Left);
            Stretch(action, 0f, 0f);

            var chipView = chip.gameObject.AddComponent<PromptChip>();
            var chipSo = new SerializedObject(chipView);
            Assign(chipSo, "keyCap", cap.rectTransform);
            Assign(chipSo, "keyLabel", key);
            Assign(chipSo, "actionLabel", action);
            chipSo.ApplyModifiedPropertiesWithoutUndo();

            var view = new SerializedObject(hud.AddComponent<PromptView>());
            Assign(view, "template", chipView);
            view.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void BuildScreenShade(GameObject hud)
        {
            var shade = Panel("Screen Shade", hud.transform, Middle, Vector2.zero, Vector2.zero, Color.black);
            Stretch(shade, 0f, 0f);
            var view = new SerializedObject(hud.AddComponent<ScreenShadeView>());
            Assign(view, "shade", shade);
            view.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void BuildShopView(GameObject hud, GameTextSO texts, ShopConfigSO config)
        {
            var panel = Card("Restock Shop", hud.transform, Middle, Vector2.zero, new Vector2(1660f, 880f), Board, 22f);
            var title = Title(panel.transform, 480f);
            var balance = Label("Balance", panel.transform, Vector2.one, new Vector2(-44f, -34f), new Vector2(340f, 52f), 30f, Cream, TextAlignmentOptions.Right);

            var row = Card("Pack Template", panel.transform, TopLeft, new Vector2(44f, -122f), new Vector2(778f, 78f), BoardLight);
            var icon = Icon("Icon", row.transform, LeftSide, new Vector2(20f, 0f), 34f, ArtShapes.Icon("Parcel"), Amber);
            var packName = Label("Name", row.transform, LeftSide, new Vector2(70f, 0f), new Vector2(446f, 60f), 23f, Cream, TextAlignmentOptions.Left);
            var (buy, buyText) = TextButton("Buy", row.transform, RightSide, new Vector2(-12f, 0f), new Vector2(240f, 54f), 22f);
            var rowView = row.gameObject.AddComponent<SupplyPackRow>();
            var rowSo = new SerializedObject(rowView);
            Assign(rowSo, "texts", texts);
            Assign(rowSo, "nameLabel", packName);
            Assign(rowSo, "buyButton", buy);
            Assign(rowSo, "buyLabel", buyText);
            Assign(rowSo, "icon", icon);
            Assign(rowSo, "packIcon", ArtShapes.Icon("Parcel"));
            Assign(rowSo, "lockIcon", ArtShapes.Icon("Lock"));
            rowSo.ApplyModifiedPropertiesWithoutUndo();
            row.gameObject.SetActive(false);

            var (emergency, emergencyText) = TextButton("Emergency Pack", panel.transform, Bottom, new Vector2(0f, 122f), new Vector2(892f, 64f), 26f);
            emergency.image.color = Green;
            var (close, closeText) = TextButton("Close", panel.transform, Bottom, new Vector2(0f, 36f), new Vector2(280f, 60f), 26f, isMain: false);

            var view = new SerializedObject(hud.AddComponent<RestockShopView>());
            Assign(view, "texts", texts);
            Assign(view, "config", config);
            Assign(view, "panel", panel.gameObject);
            Assign(view, "titleLabel", title);
            Assign(view, "balanceLabel", balance);
            Assign(view, "rowTemplate", rowView);
            Assign(view, "emergencyButton", emergency);
            Assign(view, "emergencyLabel", emergencyText);
            Assign(view, "closeButton", close);
            Assign(view, "closeLabel", closeText);
            view.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void BuildPauseMenu(GameObject hud, GameTextSO texts)
        {
            var panel = Card("Pause Menu", hud.transform, Middle, Vector2.zero, new Vector2(560f, 692f), Board, 22f);
            var title = Label("Title", panel.transform, Top, new Vector2(0f, -32f), new Vector2(480f, 56f), 40f, Amber, TextAlignmentOptions.Center);
            title.fontStyle = FontStyles.Bold;
            var size = new Vector2(470f, 70f);
            var (resume, resumeText) = TextButton("Continue", panel.transform, Top, new Vector2(0f, -118f), size, 29f);
            var (save, saveText) = TextButton("Save", panel.transform, Top, new Vector2(0f, -204f), size, 29f, isMain: false);
            for (var channel = VolumeChannel.Master; channel <= VolumeChannel.Ambience; channel++)
                BuildVolumeSlider(panel.transform, texts, channel, -300f - 56f * (int)channel);
            BuildQualityChoice(panel.transform, texts, -472f);
            // Apart from the others: it is the only one that cannot be undone.
            var (restart, restartText) = TextButton("New Game", panel.transform, Top, new Vector2(0f, -584f), size, 25f, isMain: false);
            restartText.color = new Color(1f, 0.58f, 0.48f);

            var view = new SerializedObject(hud.AddComponent<PauseMenuView>());
            Assign(view, "pauseAction", Action("Pause"));
            Assign(view, "texts", texts);
            Assign(view, "panel", panel.gameObject);
            Assign(view, "titleLabel", title);
            Assign(view, "continueButton", resume);
            Assign(view, "continueLabel", resumeText);
            Assign(view, "saveButton", save);
            Assign(view, "saveLabel", saveText);
            Assign(view, "newGameButton", restart);
            Assign(view, "newGameLabel", restartText);
            view.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void BuildQualityChoice(Transform panel, GameTextSO texts, float y)
        {
            var row = Panel("Quality", panel, Top, new Vector2(0f, y), new Vector2(470f, 48f), Color.clear);
            var view = new SerializedObject(row.gameObject.AddComponent<QualityChoiceView>());
            Assign(view, "texts", texts);
            Assign(view, "nameLabel", Label("Name", row.transform, LeftSide, Vector2.zero, new Vector2(120f, 40f), 25f, Cream, TextAlignmentOptions.Left));
            view.FindProperty("chosenBack").colorValue = Amber;
            view.FindProperty("chosenText").colorValue = Ink;
            view.FindProperty("otherBack").colorValue = BoardLight;
            view.FindProperty("otherText").colorValue = Muted;
            var choices = view.FindProperty("choices");
            var x = 124f;
            foreach (var (level, width) in new[] { (GraphicsLevel.High, 128f), (GraphicsLevel.Light, 210f) })
            {
                var (button, label) = TextButton(level.ToString(), row.transform, LeftSide, new Vector2(x, 0f), new Vector2(width, 44f), 19f);
                x += width + 8f;
                var choice = choices.GetArrayElementAtIndex(choices.arraySize++);
                choice.FindPropertyRelative("level").intValue = (int)level;
                choice.FindPropertyRelative("button").objectReferenceValue = button;
                choice.FindPropertyRelative("back").objectReferenceValue = button.targetGraphic;
                choice.FindPropertyRelative("label").objectReferenceValue = label;
            }

            view.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void BuildVolumeSlider(Transform panel, GameTextSO texts, VolumeChannel channel, float y)
        {
            var row = Panel($"{channel} Volume", panel, Top, new Vector2(0f, y), new Vector2(470f, 48f), Color.clear);
            var name = Label("Name", row.transform, LeftSide, Vector2.zero, new Vector2(130f, 40f), 25f, Cream, TextAlignmentOptions.Left);
            var value = Label("Value", row.transform, RightSide, Vector2.zero, new Vector2(80f, 40f), 23f, Muted, TextAlignmentOptions.Right);

            var track = Card("Track", row.transform, LeftSide, new Vector2(138f, 0f), new Vector2(240f, 12f), BoardLight, 6f, hasEdge: false);
            var fill = Card("Fill", track.transform, Middle, Vector2.zero, Vector2.zero, Amber, 6f, hasEdge: false);
            Fit(fill);
            var handle = Card("Handle", track.transform, Middle, Vector2.zero, Vector2.zero, Cream, 12f, hasEdge: false);
            Fit(handle);
            handle.rectTransform.sizeDelta = new Vector2(24f, 12f);

            var slider = track.gameObject.AddComponent<Slider>();
            slider.fillRect = fill.rectTransform;
            slider.handleRect = handle.rectTransform;
            slider.targetGraphic = handle;
            slider.navigation = new Navigation { mode = Navigation.Mode.None };
            handle.raycastTarget = track.raycastTarget = true;
            // A taller area than what is seen.
            track.raycastPadding = new Vector4(-12f, -16f, -12f, -16f);

            var view = new SerializedObject(row.gameObject.AddComponent<VolumeSliderView>());
            Assign(view, "texts", texts);
            view.FindProperty("channel").intValue = (int)channel;
            Assign(view, "slider", slider);
            Assign(view, "nameLabel", name);
            Assign(view, "valueLabel", value);
            view.ApplyModifiedPropertiesWithoutUndo();

            // The slider moves the anchors by itself.
            static void Fit(Image image)
            {
                image.rectTransform.anchorMin = Vector2.zero;
                image.rectTransform.anchorMax = Vector2.one;
                image.rectTransform.pivot = new Vector2(0.5f, 0.5f);
                image.rectTransform.anchoredPosition = image.rectTransform.sizeDelta = Vector2.zero;
            }
        }

        // Right under the notices, so both can be read at once.
        private static void BuildStandAlert(GameObject hud, GameTextSO texts)
        {
            var panel = Card("Stand Alert", hud.transform, Top, new Vector2(0f, -100f), new Vector2(500f, 62f), Amber, 18f, hasEdge: false);
            var bell = Icon("Bell", panel.transform, LeftSide, new Vector2(24f, 0f), 34f, ArtShapes.Icon("Bell"), Ink);
            // Swings from where it hangs.
            bell.rectTransform.pivot = new Vector2(0.5f, 0.9f);
            bell.rectTransform.anchoredPosition = new Vector2(41f, 14f);
            var label = Label("Text", panel.transform, Middle, Vector2.zero, Vector2.zero, 31f, Ink, TextAlignmentOptions.Left);
            label.fontStyle = FontStyles.Bold;
            Stretch(label, 70f, 0f);

            var view = new SerializedObject(hud.AddComponent<StandAlertView>());
            Assign(view, "texts", texts);
            Assign(view, "panel", panel.gameObject.AddComponent<CanvasGroup>());
            Assign(view, "label", label);
            Assign(view, "bell", bell.transform);
            view.ApplyModifiedPropertiesWithoutUndo();
        }

        // Under the money.
        private static void BuildProgress(GameObject hud, GameTextSO texts)
        {
            var panel = Card("Progress", hud.transform, Vector2.one, new Vector2(-Margin, -94f), new Vector2(300f, 72f), Slate);
            var level = Label("Level", panel.transform, TopLeft, new Vector2(18f, -9f), new Vector2(130f, 34f), 25f, Cream, TextAlignmentOptions.Left);
            level.fontStyle = FontStyles.Bold;
            // Grows from its own middle when there is a new level.
            level.rectTransform.pivot = Middle;
            level.rectTransform.anchoredPosition = new Vector2(83f, -26f);
            var xp = Label("XP", panel.transform, Vector2.one, new Vector2(-18f, -10f), new Vector2(150f, 34f), 20f, Muted, TextAlignmentOptions.Right);
            var bar = Card("Bar", panel.transform, Bottom, new Vector2(0f, 14f), new Vector2(264f, 10f), new Color(1f, 1f, 1f, 0.14f), 5f, hasEdge: false);
            var fill = Card("Fill", bar.transform, LeftSide, Vector2.zero, new Vector2(264f, 10f), Green, 5f, hasEdge: false);

            var points = Card("Skill Points", hud.transform, Vector2.one, new Vector2(-Margin, -176f), new Vector2(300f, 40f), Slate, 12f);
            Icon("Star", points.transform, LeftSide, new Vector2(14f, 0f), 22f, ArtShapes.Icon("Star"), Amber);
            var pointsLabel = Label("Text", points.transform, Middle, Vector2.zero, Vector2.zero, 20f, Amber, TextAlignmentOptions.Left);
            pointsLabel.fontStyle = FontStyles.Bold;
            Stretch(pointsLabel, 46f, 0f);

            var view = new SerializedObject(hud.AddComponent<ProgressView>());
            Assign(view, "texts", texts);
            Assign(view, "levelLabel", level);
            Assign(view, "xpLabel", xp);
            Assign(view, "fill", fill.rectTransform);
            Assign(view, "pointsPanel", points.rectTransform);
            Assign(view, "pointsLabel", pointsLabel);
            Assign(view, "outline", panel.transform.Find("Edge").GetComponent<Image>());
            view.ApplyModifiedPropertiesWithoutUndo();
        }

        // Beside the money, which is where it goes.
        private static void BuildSaleToast(GameObject hud, GameTextSO texts)
        {
            var panel = Card("Sale Toast", hud.transform, Vector2.one, new Vector2(-Margin - 244f, -Margin), new Vector2(260f, 56f), Slate);
            panel.transform.Find("Edge").GetComponent<Image>().color = Green;
            Icon("Coin", panel.transform, LeftSide, new Vector2(16f, 0f), 28f, ArtShapes.Icon("Coin"), Green);
            var label = Label("Text", panel.transform, Middle, Vector2.zero, Vector2.zero, 27f, Green, TextAlignmentOptions.Left);
            label.fontStyle = FontStyles.Bold;
            Stretch(label, 54f, 0f);

            var view = new SerializedObject(hud.AddComponent<SaleToastView>());
            Assign(view, "texts", texts);
            Assign(view, "panel", panel.gameObject.AddComponent<CanvasGroup>());
            Assign(view, "label", label);
            view.ApplyModifiedPropertiesWithoutUndo();
        }

        // Below the stand alert, so both can be read at once.
        private static void BuildRewardToast(GameObject hud, GameTextSO texts)
        {
            var panel = Card("Reward Toast", hud.transform, Top, new Vector2(0f, -180f), new Vector2(700f, 78f), new Color(Slate.r, Slate.g, Slate.b, 0.99f), 20f);
            var edge = panel.transform.Find("Edge").GetComponent<Image>();
            var wave = Card("Wave", panel.transform, Middle, Vector2.zero, Vector2.zero, Amber, 20f, hasEdge: false);
            wave.sprite = ArtShapes.Outline;
            Stretch(wave, 0f, 0f);
            var icon = Icon("Icon", panel.transform, LeftSide, new Vector2(24f, 0f), 40f, ArtShapes.Icon("Star"), Amber);
            icon.rectTransform.pivot = Middle;
            icon.rectTransform.anchoredPosition = new Vector2(44f, 0f);
            var label = Label("Text", panel.transform, Middle, Vector2.zero, Vector2.zero, 34f, Amber, TextAlignmentOptions.Left);
            label.fontStyle = FontStyles.Bold;
            Stretch(label, 76f, 0f);

            var view = new SerializedObject(hud.AddComponent<RewardToastView>());
            Assign(view, "texts", texts);
            Assign(view, "panel", panel.gameObject.AddComponent<CanvasGroup>());
            Assign(view, "outline", edge);
            Assign(view, "wave", wave);
            Assign(view, "icon", icon);
            Assign(view, "label", label);
            Assign(view, "approvalIcon", ArtShapes.Icon("Check"));
            Assign(view, "levelUpIcon", ArtShapes.Icon("Star"));
            Assign(view, "repeatIcon", ArtShapes.Icon("Coin"));
            view.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void BuildSkillTreeView(GameObject hud, GameTextSO texts)
        {
            const float branchWidth = 590f;
            var panel = Card("Skill Tree", hud.transform, Middle, Vector2.zero, new Vector2(1800f, 1000f), Board, 24f);
            // It covers the walking view, so clicks stop here.
            panel.raycastTarget = true;
            var title = Title(panel.transform, 620f);
            var points = Label("Points", panel.transform, Vector2.one, new Vector2(-44f, -34f), new Vector2(520f, 52f), 30f, Amber, TextAlignmentOptions.Right);
            points.fontStyle = FontStyles.Bold;

            var lines = Area("Lines");
            var content = Area("Nodes");
            var root = Badge("Root", content, Vector2.zero, new Vector2(340f, 50f), Amber, Ink, 26f);
            var branches = new TMP_Text[3];
            for (var i = 0; i < branches.Length; i++)
                branches[i] = Badge($"Branch {i + 1}", content, new Vector2((i - 1) * branchWidth, -80f), new Vector2(340f, 46f),
                    new Color(0.23f, 0.27f, 0.36f), Cream, 24f);

            var line = Panel("Line Template", lines, Middle, Vector2.zero, new Vector2(4f, 10f), Color.white);
            line.gameObject.SetActive(false);
            var nodeView = BuildSkillNode(content, texts);

            // Whatever the mouse is over, spelled out below the tree.
            var detail = Card("Detail", panel.transform, Vector2.zero, new Vector2(44f, 28f), new Vector2(1410f, 92f), BoardLight);
            var detailName = Label("Name", detail.transform, TopLeft, new Vector2(24f, -12f), new Vector2(1360f, 36f), 26f, Cream, TextAlignmentOptions.Left);
            detailName.fontStyle = FontStyles.Bold;
            var detailText = Label("Description", detail.transform, TopLeft, new Vector2(24f, -48f), new Vector2(880f, 34f), 23f, Muted, TextAlignmentOptions.Left);
            var detailStatus = Label("Status", detail.transform, RightSide, new Vector2(-24f, 0f), new Vector2(480f, 40f), 24f, Amber, TextAlignmentOptions.Right);
            detailStatus.fontStyle = FontStyles.Bold;
            var (close, closeText) = TextButton("Close", panel.transform, new Vector2(1f, 0f), new Vector2(-44f, 28f), new Vector2(280f, 92f), 27f, isMain: false);

            var view = new SerializedObject(hud.AddComponent<SkillTreeView>());
            Assign(view, "toggleAction", Action("ToggleSkillTree"));
            Assign(view, "texts", texts);
            Assign(view, "tree", AssetDatabase.LoadAssetAtPath<SkillTreeSO>($"{Root}/Data/Config/SkillTree.asset"));
            Assign(view, "panel", panel.gameObject);
            Assign(view, "titleLabel", title);
            Assign(view, "pointsLabel", points);
            Assign(view, "rootLabel", root);
            view.FindProperty("branchLabels").arraySize = branches.Length;
            for (var i = 0; i < branches.Length; i++) Assign(view, $"branchLabels.Array.data[{i}]", branches[i]);
            Assign(view, "closeButton", close);
            Assign(view, "closeLabel", closeText);
            Assign(view, "lines", lines);
            Assign(view, "content", content);
            Assign(view, "nodeTemplate", nodeView);
            Assign(view, "lineTemplate", line);
            Assign(view, "detailName", detailName);
            Assign(view, "detailDescription", detailText);
            Assign(view, "detailStatus", detailStatus);
            view.ApplyModifiedPropertiesWithoutUndo();

            // Both start at the same point, so a position means the same in one and the other.
            RectTransform Area(string name)
            {
                var area = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
                area.SetParent(panel.transform, false);
                area.anchorMin = area.anchorMax = area.pivot = Top;
                area.anchoredPosition = new Vector2(0f, -72f);
                area.sizeDelta = Vector2.zero;
                return area;
            }

            // Placed by its label, which is what the view connects the lines to.
            static TMP_Text Badge(string name, Transform parent, Vector2 position, Vector2 size, Color color, Color textColor, float fontSize)
            {
                Card($"{name} Back", parent, Middle, position, size, color, 12f, hasEdge: false);
                var label = Label(name, parent, Middle, position, size, fontSize, textColor, TextAlignmentOptions.Center);
                label.fontStyle = FontStyles.Bold;
                return label;
            }
        }

        private static SkillNodeView BuildSkillNode(Transform content, GameTextSO texts)
        {
            var node = Card("Node Template", content, Middle, Vector2.zero, new Vector2(280f, 98f), Color.white, 14f);
            node.raycastTarget = true;
            var button = node.gameObject.AddComponent<Button>();
            button.targetGraphic = node;
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            // The card already says whether it can be pressed.
            var tints = button.colors;
            tints.disabledColor = Color.white;
            tints.pressedColor = new Color(0.75f, 0.75f, 0.75f);
            button.colors = tints;
            var name = Label("Name", node.transform, Top, new Vector2(0f, -7f), new Vector2(268f, 32f), 22f, Cream, TextAlignmentOptions.Center);
            name.fontStyle = FontStyles.Bold;
            var description = Label("Description", node.transform, Top, new Vector2(0f, -38f), new Vector2(268f, 24f), 16f, Cream, TextAlignmentOptions.Center);
            var status = Label("Status", node.transform, Top, new Vector2(0f, -63f), new Vector2(240f, 28f), 18f, Cream, TextAlignmentOptions.Center);
            status.fontStyle = FontStyles.Bold;
            var icon = Icon("Icon", node.transform, Top, new Vector2(0f, -67f), 20f, ArtShapes.Icon("Lock"), Cream);

            var view = node.gameObject.AddComponent<SkillNodeView>();
            var so = new SerializedObject(view);
            Assign(so, "texts", texts);
            Assign(so, "button", button);
            Assign(so, "background", node);
            Assign(so, "outline", node.transform.Find("Edge").GetComponent<Image>());
            Assign(so, "icon", icon);
            Assign(so, "nameLabel", name);
            Assign(so, "descriptionLabel", description);
            Assign(so, "statusLabel", status);

            // In the order of SkillStatus.
            var faded = new Color(0.44f, 0.48f, 0.56f);
            var looks = new (Color Back, Color Accent, Color Text, string Icon)[]
            {
                (new Color(0.105f, 0.12f, 0.155f), faded, new Color(0.52f, 0.56f, 0.63f), "Soon"),
                (BoardLight, Muted, new Color(0.76f, 0.78f, 0.81f), "Lock"),
                (BoardLight, new Color(0.86f, 0.68f, 0.4f), Cream, "Star"),
                (new Color(0.33f, 0.245f, 0.09f), Amber, Cream, "Star"),
                (new Color(0.115f, 0.25f, 0.18f), Green, Cream, "Check")
            };
            so.FindProperty("looks").arraySize = looks.Length;
            for (var i = 0; i < looks.Length; i++)
            {
                var look = so.FindProperty($"looks.Array.data[{i}]");
                look.FindPropertyRelative("background").colorValue = looks[i].Back;
                look.FindPropertyRelative("accent").colorValue = looks[i].Accent;
                look.FindPropertyRelative("text").colorValue = looks[i].Text;
                look.FindPropertyRelative("icon").objectReferenceValue = ArtShapes.Icon(looks[i].Icon);
            }

            so.ApplyModifiedPropertiesWithoutUndo();
            node.gameObject.SetActive(false);
            return view;
        }

        private static void BuildRecipeBook(GameObject hud, GameTextSO texts, List<RecipeGuideSO> guides)
        {
            var page = new Color(Board.r, Board.g, Board.b, 0.97f);
            var text = new Color(0.88f, 0.87f, 0.84f);
            // One page at each side, so it never covers the crosshair, the prompt or the item in hand.
            var book = new GameObject("Recipe Book", typeof(RectTransform)).GetComponent<RectTransform>();
            book.SetParent(hud.transform, false);
            book.anchorMin = Vector2.zero;
            book.anchorMax = Vector2.one;
            book.sizeDelta = Vector2.zero;
            var left = Card("Guides Page", book, LeftSide, new Vector2(Margin, -42f), new Vector2(640f, 940f), page, 20f);
            var title = Label("Title", left.transform, TopLeft, new Vector2(34f, -22f), new Vector2(572f, 48f), 34f, Cream, TextAlignmentOptions.TopLeft);
            title.fontStyle = FontStyles.Bold;
            var guidesText = Label("Guides", left.transform, TopLeft, new Vector2(34f, -74f), new Vector2(572f, 796f), 18.5f, text, TextAlignmentOptions.TopLeft);
            // Lower than the money and the level, which stay in sight.
            var right = Card("Approved Page", book, RightSide, new Vector2(-Margin, -70f), new Vector2(610f, 780f), page, 20f);
            var approved = Label("Approved", right.transform, TopLeft, new Vector2(34f, -26f), new Vector2(542f, 676f), 19.5f, text, TextAlignmentOptions.TopLeft);

            var view = new SerializedObject(hud.AddComponent<RecipeBookView>());
            Assign(view, "texts", texts);
            AssignAll(view, "guides", guides);
            Assign(view, "panel", book.gameObject);
            Assign(view, "titleLabel", title);
            Assign(view, "guidePages", Paged(left, guidesText, "Previous", "Next"));
            Assign(view, "approvedPages", Paged(right, approved, "PreviousApproved", "NextApproved"));
            view.ApplyModifiedPropertiesWithoutUndo();

            PagedText Paged(Image sheet, TMP_Text body, string previousKey, string nextKey)
            {
                var pager = new GameObject("Pager", typeof(RectTransform)).GetComponent<RectTransform>();
                pager.SetParent(sheet.transform, false);
                pager.anchorMin = pager.anchorMax = pager.pivot = Bottom;
                pager.anchoredPosition = new Vector2(0f, 20f);
                pager.sizeDelta = new Vector2(sheet.rectTransform.sizeDelta.x - 68f, 42f);
                var (previous, previousText) = TextButton("Previous", pager, LeftSide, Vector2.zero, new Vector2(172f, 42f), 19f, isMain: false);
                var (next, nextText) = TextButton("Next", pager, RightSide, Vector2.zero, new Vector2(172f, 42f), 19f, isMain: false);
                var number = Label("Page", pager, Middle, Vector2.zero, new Vector2(150f, 42f), 22f, Amber, TextAlignmentOptions.Center);
                number.fontStyle = FontStyles.Bold;

                var paged = sheet.gameObject.AddComponent<PagedText>();
                var so = new SerializedObject(paged);
                Assign(so, "texts", texts);
                Assign(so, "body", body);
                Assign(so, "pager", pager.gameObject);
                Assign(so, "pageLabel", number);
                Assign(so, "previousButton", previous);
                Assign(so, "previousLabel", previousText);
                Assign(so, "nextButton", next);
                Assign(so, "nextLabel", nextText);
                Assign(so, "previousAction", Action(previousKey));
                Assign(so, "nextAction", Action(nextKey));
                so.ApplyModifiedPropertiesWithoutUndo();
                return paged;
            }
        }

        private static TextMeshProUGUI Title(Transform panel, float width)
        {
            var title = Label("Title", panel, TopLeft, new Vector2(44f, -34f), new Vector2(width, 52f), 38f, Cream, TextAlignmentOptions.Left);
            title.fontStyle = FontStyles.Bold;
            return title;
        }

        /// <param name="isMain">Amber, for what the screen is about. The others stay in the background.</param>
        private static (Button, TMP_Text) TextButton(string name, Transform parent, Vector2 anchor, Vector2 position, Vector2 size, float fontSize,
            bool isMain = true)
        {
            var image = Card(name, parent, anchor, position, size, isMain ? Amber : new Color(0.24f, 0.28f, 0.37f), 14f, hasEdge: !isMain);
            image.raycastTarget = true;
            var button = image.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            // Otherwise the walking keys would move a selection around and Enter would press it.
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            // They multiply the colour of the image, so it rests a little darker and lights up under the mouse.
            var tints = button.colors;
            tints.normalColor = tints.selectedColor = new Color(0.9f, 0.9f, 0.9f);
            tints.highlightedColor = Color.white;
            tints.pressedColor = new Color(0.7f, 0.7f, 0.7f);
            tints.disabledColor = new Color(0.4f, 0.42f, 0.48f, 0.75f);
            button.colors = tints;
            var label = Label("Text", image.transform, Middle, Vector2.zero, size - new Vector2(20f, 10f), fontSize, isMain ? Ink : Cream,
                TextAlignmentOptions.Center);
            label.fontStyle = FontStyles.Bold;
            return (button, label);
        }

        // A panel with round corners and, if wanted, a thin edge that sets it apart from what is behind.
        private static Image Card(string name, Transform parent, Vector2 anchor, Vector2 position, Vector2 size, Color color, float radius = 16f,
            bool hasEdge = true)
        {
            var card = Panel(name, parent, anchor, position, size, color);
            Slice(card, ArtShapes.Round);
            if (!hasEdge) return card;

            var edge = Panel("Edge", card.transform, Middle, Vector2.zero, Vector2.zero, Edge);
            Slice(edge, ArtShapes.Outline);
            Stretch(edge, 0f, 0f);
            return card;

            void Slice(Image image, Sprite sprite)
            {
                image.sprite = sprite;
                image.type = Image.Type.Sliced;
                // The sprite has corners of 16 units.
                image.pixelsPerUnitMultiplier = 16f / radius;
            }
        }

        private static Image Icon(string name, Transform parent, Vector2 anchor, Vector2 position, float size, Sprite sprite, Color color)
        {
            var icon = Panel(name, parent, anchor, position, Vector2.one * size, color);
            icon.sprite = sprite;
            return icon;
        }

        // Anchor and pivot share the same point, so position is the offset from that corner or edge.
        private static Image Panel(string name, Transform parent, Vector2 anchor, Vector2 position, Vector2 size, Color color)
        {
            var image = new GameObject(name).AddComponent<Image>();
            image.color = color;
            Place(image, parent, anchor, position, size);
            return image;
        }

        private static TextMeshProUGUI Label(string name, Transform parent, Vector2 anchor, Vector2 position, Vector2 size,
            float fontSize, Color color, TextAlignmentOptions alignment)
        {
            var label = new GameObject(name).AddComponent<TextMeshProUGUI>();
            label.fontSize = fontSize;
            label.color = color;
            label.alignment = alignment;
            Place(label, parent, anchor, position, size);
            return label;
        }

        private static void Place(Graphic graphic, Transform parent, Vector2 anchor, Vector2 position, Vector2 size)
        {
            graphic.raycastTarget = false;
            var rect = graphic.rectTransform;
            rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = rect.pivot = anchor;
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
        }

        // Follows the size of its parent, which some panels change to fit their text.
        private static void Stretch(Graphic graphic, float left, float right)
        {
            var rect = graphic.rectTransform;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = new Vector2(left, 0f);
            rect.offsetMax = new Vector2(-right, 0f);
        }
    }
}
