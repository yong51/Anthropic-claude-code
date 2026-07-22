using System.Collections.Generic;
using System.IO;
using Estimation.Protocol;
using Estimation.Services;
using Estimation.UI;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

namespace Estimation.EditorTools
{
    /// <summary>
    /// Builds Table.unity from scratch and wires every serialized field on
    /// TableUIController / HandUIController / BiddingUIController, per
    /// Docs/UnitySetupGuide.md Part 2 ("Scene Assembly") — skinned with the
    /// generated placeholder art in Assets/Art/Generated (navy+gold theme,
    /// circular seat avatars, suit compass) to match the reference UI
    /// shared for this project, rather than plain default Unity rectangles.
    ///
    /// This deliberately does NOT ship a hand-authored .unity YAML file —
    /// hand-writing Unity's scene serialization format outside the editor
    /// is error-prone and unverifiable without running Unity. Instead this
    /// runs INSIDE your real Unity install and drives Unity's own UI
    /// creation code (via EditorApplication.ExecuteMenuItem, the same
    /// commands "GameObject > UI > ..." runs), so the result is guaranteed
    /// well-formed for whatever Unity/TMP version you have installed.
    ///
    /// A few HUD elements visible in the reference (Last Trick preview,
    /// Round Status, Game's King, Game's Kooz, turn-timer ring, settings
    /// and chat icons) are added as DECORATIVE placeholders only — they are
    /// not backed by TableUIController fields or live server data yet, so
    /// they render but don't update. Wiring them up is future work once
    /// those features/messages exist server-side; see mobile/Estimation/README.md.
    /// </summary>
    public static class EstimationSceneBuilder
    {
        public const string ScenePath = "Assets/Scenes/Table.unity";
        public const string ProfileScenePath = "Assets/Scenes/Profile.unity";
        private const string PrefabPath = "Assets/Prefabs/CardButton.prefab";
        private const string ArtPath = "Assets/Art/Generated";

        private static readonly Color Gold = new Color(232 / 255f, 184 / 255f, 75 / 255f);
        private static readonly Color Cream = new Color(0.94f, 0.93f, 0.88f);

        [MenuItem("Estimation/Setup/1) Import TMP Essential Resources")]
        public static void ImportTmpEssentials()
        {
            EditorApplication.ExecuteMenuItem("Window/TextMeshPro/Import TMP Essential Resources");
        }

        [MenuItem("Estimation/Setup/2) Assemble Table Scene")]
        public static void BuildTableScene()
        {
            if (!TmpEssentialsPresent())
            {
                Debug.LogWarning("[Estimation] TMP Essential Resources not detected. Text will use a " +
                                  "fallback font until you run Estimation > Setup > 1) Import TMP Essential " +
                                  "Resources (click Import in the dialog) and re-run this command.");
            }

            Directory.CreateDirectory("Assets/Scenes");
            Directory.CreateDirectory("Assets/Prefabs");

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            CreateCamera();
            var canvas = CreateCanvas();
            CreateTableBackground(canvas);
            var hud = CreateHud(canvas);
            CreateDecorativeBadges(canvas);
            CreateProfileNavButton(canvas);
            var dashModal = CreateDashCallModal(canvas);
            var roundPanel = CreateRoundCompletePanel(canvas);
            CreateHandBar(canvas, out var handController);
            CreateBidPanel(canvas, out var biddingController);

            var network = new GameObject("Network");
            var socketClient = network.AddComponent<GameSocketClient>();

            var services = new GameObject("Services");
            var walletApi = services.AddComponent<WalletApiClient>();
            var iapManager = services.AddComponent<IAPManager>();
            BindSerialized(iapManager, "walletApi", walletApi);

            var tableController = canvas.AddComponent<TableUIController>();
            BindSerialized(tableController, "socketClient", socketClient);
            BindSerialized(tableController, "handController", handController);
            BindSerialized(tableController, "biddingController", biddingController);
            BindSerialized(tableController, "phaseLabel", hud.phaseLabel);
            BindSerialized(tableController, "turnLabel", hud.turnLabel);
            BindSerialized(tableController, "trumpLabel", hud.trumpLabel);
            BindSerialized(tableController, "errorLabel", hud.errorLabel);
            BindArray(tableController, "seatNameLabels", hud.seatNameLabels);
            BindArray(tableController, "seatTrickLabels", hud.seatTrickLabels);
            BindSerialized(tableController, "dashCallModal", dashModal.root);
            BindSerialized(tableController, "dashCallYesButton", dashModal.yes);
            BindSerialized(tableController, "dashCallNoButton", dashModal.no);
            BindSerialized(tableController, "roundCompletePanel", roundPanel.root);
            BindSerialized(tableController, "roundCompleteText", roundPanel.text);

            dashModal.root.SetActive(false);
            roundPanel.root.SetActive(false);

            AddSceneToBuildSettings(ScenePath);

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, ScenePath);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            Debug.Log("[Estimation] Table.unity assembled, skinned, wired, and added to Build Settings. " +
                       "Start the backend (see docs/Testing_Install_Publishing_Guide.md), then press " +
                       "Play, or use the Estimation > Build menu for Android/iOS.");
        }

        [MenuItem("Estimation/Setup/3) Assemble Profile Scene")]
        public static void BuildProfileScene()
        {
            if (!TmpEssentialsPresent())
            {
                Debug.LogWarning("[Estimation] TMP Essential Resources not detected. Run Estimation > Setup > " +
                                  "1) Import TMP Essential Resources first, then re-run this command.");
            }

            Directory.CreateDirectory("Assets/Scenes");

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            CreateCamera();
            var canvas = CreateCanvas();
            CreateProfileBackground(canvas);

            var services = new GameObject("Services");
            var walletApi = services.AddComponent<WalletApiClient>();

            var coinLabel = CreateProfileTopBar(canvas);
            var usernameLabel = CreateProfileCard(canvas);
            CreateProfileBadges(canvas);
            CreateProfileStatsPanel(canvas);
            CreateProfileBackButton(canvas);

            var controller = canvas.AddComponent<ProfileUIController>();
            BindSerialized(controller, "walletApi", walletApi);
            BindSerialized(controller, "usernameLabel", usernameLabel);
            BindSerialized(controller, "coinBalanceLabel", coinLabel);

            AddSceneToBuildSettings(ProfileScenePath);

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, ProfileScenePath);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            Debug.Log("[Estimation] Profile.unity assembled and wired. Only the coin balance and a generated " +
                       "guest name are real data (ProfileUIController.cs reads wallet-service) — level, rank, " +
                       "games played, win/loss ratio, and best streak are placeholder '—' text until that backend " +
                       "feature exists (see mobile/Estimation/README.md).");
        }

        private static void CreateProfileBackground(GameObject canvas)
        {
            var bg = CreateUIElement("GameObject/UI/Image", canvas, "ScreenBackground");
            SetRect(bg, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            ApplySprite(bg.GetComponent<Image>(), "screen_bg_navy.png");
        }

        private static TMP_Text CreateProfileTopBar(GameObject canvas)
        {
            var bar = new GameObject("TopBar", typeof(RectTransform));
            bar.transform.SetParent(canvas.transform, false);
            SetRect(bar, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), Vector2.zero,
                new Vector2(0, 110));

            var coinIcon = CreateUIElement("GameObject/UI/Image", bar, "CoinIcon");
            SetRect(coinIcon, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(60, 0), new Vector2(56, 56));
            ApplySprite(coinIcon.GetComponent<Image>(), "icon_coin.png");

            var coinLabel = CreateLabel(bar, "CoinBalanceLabel", "…",
                new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(220, 56), new Vector2(180, 0),
                TextAlignmentOptions.Left);
            coinLabel.color = Gold;
            coinLabel.fontSize = 34;

            var flameIcon = CreateUIElement("GameObject/UI/Image", bar, "Icon_Flame_NotWired");
            SetRect(flameIcon, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(-120, 0), new Vector2(48, 48));
            ApplySprite(flameIcon.GetComponent<Image>(), "icon_flame.png");

            var boosterLabel = CreateLabel(bar, "RpBoosterLabel_NotWired", "x2 RP Booster",
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(220, 48), new Vector2(40, 0),
                TextAlignmentOptions.Left);
            boosterLabel.fontSize = 22;
            boosterLabel.color = Cream;

            var subscribeGo = CreateUIElement("GameObject/UI/Button - TextMeshPro", bar, "SubscribeButton_NotWired");
            SetRect(subscribeGo, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(-140, 0), new Vector2(220, 64));
            ApplySprite(subscribeGo.GetComponent<Image>(), "button_gold.png", Image.Type.Sliced);
            var subscribeLabel = subscribeGo.GetComponentInChildren<TMP_Text>();
            subscribeLabel.text = "Subscribe";
            subscribeLabel.color = new Color(0.15f, 0.1f, 0.02f);

            return coinLabel;
        }

        private static TMP_Text CreateProfileCard(GameObject canvas)
        {
            var card = CreateUIElement("GameObject/UI/Panel", canvas, "ProfileCard");
            SetRect(card, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(60, -150), new Vector2(420, 460));
            ApplySprite(card.GetComponent<Image>(), "panel_navy.png", Image.Type.Sliced);

            var avatar = CreateUIElement("GameObject/UI/Image", card, "Avatar");
            SetRect(avatar, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 0.5f),
                new Vector2(0, -130), new Vector2(220, 220));
            ApplySprite(avatar.GetComponent<Image>(), "avatar_placeholder.png");

            var usernameLabel = CreateLabel(card, "UsernameLabel", "Guest",
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0, 60), new Vector2(0, 160),
                TextAlignmentOptions.Center);
            usernameLabel.fontSize = 34;
            usernameLabel.color = Gold;

            var notSubGo = CreateUIElement("GameObject/UI/Button - TextMeshPro", card, "NotSubscribedButton_NotWired");
            SetRect(notSubGo, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0.5f),
                new Vector2(0, 90), new Vector2(260, 60));
            ApplySprite(notSubGo.GetComponent<Image>(), "dropdown_bg.png", Image.Type.Sliced);
            var notSubLabel = notSubGo.GetComponentInChildren<TMP_Text>();
            notSubLabel.text = "Not Subscribed";
            notSubLabel.fontSize = 20;
            notSubLabel.color = Cream;
            notSubGo.GetComponent<Button>().interactable = false;

            return usernameLabel;
        }

        /// <summary>Level/Rank badges — placeholder only, see BuildProfileScene's log message.</summary>
        private static void CreateProfileBadges(GameObject canvas)
        {
            var badges = new GameObject("ProfileBadges_NotWired", typeof(RectTransform));
            badges.transform.SetParent(canvas.transform, false);
            SetRect(badges, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);

            CreateStatBadge(badges, "icon_king.png", "Level —", new Vector2(1f, 1f), new Vector2(-620, -220));
            CreateStatBadge(badges, "icon_rank.png", "Rank —", new Vector2(1f, 1f), new Vector2(-350, -220));
        }

        private static void CreateStatBadge(GameObject parent, string iconFile, string text, Vector2 anchor,
            Vector2 offset)
        {
            var panel = CreateUIElement("GameObject/UI/Panel", parent, $"Badge_{iconFile}");
            SetRect(panel, anchor, anchor, new Vector2(0.5f, 0.5f), offset, new Vector2(220, 90));
            ApplySprite(panel.GetComponent<Image>(), "panel_navy.png", Image.Type.Sliced);

            var icon = CreateUIElement("GameObject/UI/Image", panel, "Icon");
            SetRect(icon, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(55, 0), new Vector2(56, 56));
            ApplySprite(icon.GetComponent<Image>(), iconFile);

            var label = CreateLabel(panel, "Label", text,
                new Vector2(0f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-70, 60), new Vector2(35, 0),
                TextAlignmentOptions.Left);
            label.color = Cream;
            label.fontSize = 24;
        }

        /// <summary>Games Played / Win-Lose Ratio / Best Streak — placeholder only, no backing endpoint yet.</summary>
        private static void CreateProfileStatsPanel(GameObject canvas)
        {
            var panel = CreateUIElement("GameObject/UI/Panel", canvas, "StatsPanel_NotWired");
            SetRect(panel, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f),
                new Vector2(-60, -340), new Vector2(560, 320));
            ApplySprite(panel.GetComponent<Image>(), "panel_navy.png", Image.Type.Sliced);

            var rows = new[] { "Games Played  —", "Win/Lose Ratio  —", "Best Round Win Streak  —" };
            for (var i = 0; i < rows.Length; i++)
            {
                var row = CreateLabel(panel, $"Row_{i}", rows[i],
                    new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(-60, 70), new Vector2(0, -30 - i * 95),
                    TextAlignmentOptions.Left);
                row.color = Cream;
                row.fontSize = 26;
            }
        }

        private static void CreateProfileBackButton(GameObject canvas)
        {
            var go = CreateUIElement("GameObject/UI/Button - TextMeshPro", canvas, "BackToTableButton");
            SetRect(go, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0.5f),
                new Vector2(0, 80), new Vector2(280, 76));
            ApplySprite(go.GetComponent<Image>(), "button_gold.png", Image.Type.Sliced);
            var label = go.GetComponentInChildren<TMP_Text>();
            label.text = "Back to Table";
            label.color = new Color(0.15f, 0.1f, 0.02f);

            var button = go.GetComponent<Button>();
            var nav = go.AddComponent<SceneNavigationButton>();
            BindSerialized(nav, "button", button);
            BindString(nav, "targetSceneName", "Table");
        }

        // ---- Background / structure ---------------------------------------

        private static void CreateCamera()
        {
            var camGo = new GameObject("Main Camera", typeof(Camera), typeof(AudioListener));
            camGo.tag = "MainCamera";
            var cam = camGo.GetComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.02f, 0.09f, 0.18f);
            cam.orthographic = false;
        }

        private static GameObject CreateCanvas()
        {
            Selection.activeGameObject = null;
            EditorApplication.ExecuteMenuItem("GameObject/UI/Canvas");
            var canvas = Selection.activeGameObject;
            canvas.name = "Canvas";

            var scaler = canvas.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 0.5f;

            return canvas;
        }

        private static void CreateTableBackground(GameObject canvas)
        {
            var felt = CreateUIElement("GameObject/UI/Image", canvas, "TableFelt");
            SetRect(felt, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            ApplySprite(felt.GetComponent<Image>(), "table_felt.png");
            felt.transform.SetAsFirstSibling();

            var compass = CreateUIElement("GameObject/UI/Image", canvas, "SuitCompass");
            SetRect(compass, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(0, 40), new Vector2(360, 360));
            ApplySprite(compass.GetComponent<Image>(), "compass_center.png");
            compass.transform.SetSiblingIndex(1);
        }

        private sealed class HudRefs
        {
            public TMP_Text phaseLabel, turnLabel, trumpLabel, errorLabel;
            public readonly TMP_Text[] seatNameLabels = new TMP_Text[4];
            public readonly TMP_Text[] seatTrickLabels = new TMP_Text[4];
        }

        private static HudRefs CreateHud(GameObject canvas)
        {
            var hud = new HudRefs();
            var hudRoot = new GameObject("HUD", typeof(RectTransform));
            hudRoot.transform.SetParent(canvas.transform, false);
            SetRect(hudRoot, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);

            hud.phaseLabel = CreateLabel(hudRoot, "PhaseLabel", "Phase",
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(260, 60), new Vector2(250, -30),
                TextAlignmentOptions.TopLeft);
            hud.phaseLabel.color = Gold;

            hud.turnLabel = CreateLabel(hudRoot, "TurnLabel", "",
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(500, 60), new Vector2(0, -20),
                TextAlignmentOptions.Top);
            hud.turnLabel.color = Cream;

            hud.trumpLabel = CreateLabel(hudRoot, "TrumpLabel", "",
                new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(500, 60), new Vector2(-260, -30),
                TextAlignmentOptions.TopRight);
            hud.trumpLabel.color = Gold;

            hud.errorLabel = CreateLabel(hudRoot, "ErrorLabel", "",
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(700, 40), new Vector2(0, -90),
                TextAlignmentOptions.Top);
            hud.errorLabel.color = new Color(0.9f, 0.25f, 0.2f);

            // Local player bottom-LEFT (matches reference "Player 1 (You)" corner
            // placement) so it never overlaps the bottom-center hand bar / bid panel.
            var seatPositions = new (Vector2 anchor, Vector2 offset)[]
            {
                (new Vector2(0f, 0f), new Vector2(150, 240)),   // seat 0: you, bottom-left
                (new Vector2(0f, 0.5f), new Vector2(150, 60)),  // seat 1: left
                (new Vector2(0.5f, 1f), new Vector2(0, -150)),  // seat 2: top
                (new Vector2(1f, 0.5f), new Vector2(-150, 60)), // seat 3: right
            };

            for (var i = 0; i < 4; i++)
            {
                var (anchor, offset) = seatPositions[i];
                CreateSeatPanel(hudRoot, i, anchor, offset, hud);
            }

            return hud;
        }

        private static void CreateSeatPanel(GameObject parent, int index, Vector2 anchor, Vector2 offset, HudRefs hud)
        {
            var seatPanel = new GameObject($"SeatPanel_{index}", typeof(RectTransform));
            seatPanel.transform.SetParent(parent.transform, false);
            SetRect(seatPanel, anchor, anchor, new Vector2(0.5f, 0.5f), offset, new Vector2(170, 200));

            var avatar = CreateUIElement("GameObject/UI/Image", seatPanel, "Avatar");
            SetRect(avatar, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 0.5f),
                new Vector2(0, -78), new Vector2(150, 150));
            ApplySprite(avatar.GetComponent<Image>(), "avatar_placeholder.png");

            var trickBadge = CreateUIElement("GameObject/UI/Image", seatPanel, "TrickBadge");
            SetRect(trickBadge, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 0.5f),
                new Vector2(-16, -22), new Vector2(56, 56));
            ApplySprite(trickBadge.GetComponent<Image>(), "badge_circle_gold.png");

            hud.seatTrickLabels[index] = CreateLabel(trickBadge, "TrickLabel", "0",
                Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, TextAlignmentOptions.Center);
            hud.seatTrickLabels[index].color = new Color(0.12f, 0.08f, 0.02f);
            hud.seatTrickLabels[index].fontSize = 30;

            hud.seatNameLabels[index] = CreateLabel(seatPanel, "NameLabel", $"Seat {index}",
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0, 40), new Vector2(0, 20),
                TextAlignmentOptions.Center);
            hud.seatNameLabels[index].color = Gold;
            hud.seatNameLabels[index].fontSize = 24;
        }

        /// <summary>
        /// Cosmetic-only badges matching the reference's icon rail (Game's
        /// Scores, Game's King, Game's Kooz, Last Trick, Rank, settings,
        /// chat). None of these read live data yet — no server message or
        /// TableUIController field backs them. Swap for real bindings once
        /// those features exist; see the "What's genuinely NOT done" table
        /// in mobile/Estimation/README.md.
        /// </summary>
        private static void CreateDecorativeBadges(GameObject canvas)
        {
            var rail = new GameObject("DecorativeBadges_NotWired", typeof(RectTransform));
            rail.transform.SetParent(canvas.transform, false);
            SetRect(rail, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);

            var topIcons = new[] { "icon_score.png", "icon_king.png", "icon_kooz.png", "icon_last_trick.png" };
            for (var i = 0; i < topIcons.Length; i++)
            {
                var icon = CreateUIElement("GameObject/UI/Image", rail, $"Badge_{topIcons[i]}");
                SetRect(icon, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0.5f, 0.5f),
                    new Vector2(230 + i * 70, -30), new Vector2(56, 56));
                ApplySprite(icon.GetComponent<Image>(), topIcons[i]);
            }

            var rankIcon = CreateUIElement("GameObject/UI/Image", rail, "Badge_Rank");
            SetRect(rankIcon, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0.5f, 0.5f),
                new Vector2(60, -100), new Vector2(60, 60));
            ApplySprite(rankIcon.GetComponent<Image>(), "icon_rank.png");

            var settingsIcon = CreateUIElement("GameObject/UI/Image", rail, "Icon_Settings");
            SetRect(settingsIcon, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0.5f, 0.5f),
                new Vector2(50, 220), new Vector2(52, 52));
            ApplySprite(settingsIcon.GetComponent<Image>(), "icon_settings.png");

            var chatIcon = CreateUIElement("GameObject/UI/Image", rail, "Icon_Chat");
            SetRect(chatIcon, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0.5f, 0.5f),
                new Vector2(50, 160), new Vector2(52, 52));
            ApplySprite(chatIcon.GetComponent<Image>(), "icon_chat.png");
        }

        /// <summary>
        /// Top-left avatar button that opens Profile.unity. Functional (not
        /// decorative) — wired via SceneNavigationButton, whose listener is
        /// added at runtime rather than baked into the scene file.
        /// </summary>
        private static void CreateProfileNavButton(GameObject canvas)
        {
            var go = CreateUIElement("GameObject/UI/Image", canvas, "ProfileNavButton");
            SetRect(go, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0.5f, 0.5f),
                new Vector2(70, -70), new Vector2(90, 90));
            ApplySprite(go.GetComponent<Image>(), "avatar_placeholder.png");

            var button = go.AddComponent<Button>();
            var nav = go.AddComponent<SceneNavigationButton>();
            BindSerialized(nav, "button", button);
            BindString(nav, "targetSceneName", "Profile");
        }

        private sealed class ModalRefs
        {
            public GameObject root;
            public Button yes, no;
        }

        private static ModalRefs CreateDashCallModal(GameObject canvas)
        {
            var modal = new ModalRefs();
            var root = CreateUIElement("GameObject/UI/Panel", canvas, "DashCallModal");
            SetRect(root, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            root.GetComponent<Image>().color = new Color(0f, 0f, 0f, 0.7f);
            modal.root = root;

            var box = CreateUIElement("GameObject/UI/Panel", root, "Box");
            SetRect(box, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(600, 320));
            ApplySprite(box.GetComponent<Image>(), "modal_box.png", Image.Type.Sliced);

            var question = CreateLabel(box, "Question", "Dash Call?",
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0, 100), new Vector2(0, -30),
                TextAlignmentOptions.Center);
            question.fontSize = 44;
            question.color = Gold;

            var yesGo = CreateUIElement("GameObject/UI/Button - TextMeshPro", box, "YesButton");
            SetRect(yesGo, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0.5f),
                new Vector2(-140, 60), new Vector2(220, 80));
            ApplySprite(yesGo.GetComponent<Image>(), "button_gold.png", Image.Type.Sliced);
            var yesLabel = yesGo.GetComponentInChildren<TMP_Text>();
            yesLabel.text = "Yes";
            yesLabel.color = new Color(0.15f, 0.1f, 0.02f);
            modal.yes = yesGo.GetComponent<Button>();

            var noGo = CreateUIElement("GameObject/UI/Button - TextMeshPro", box, "NoButton");
            SetRect(noGo, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0.5f),
                new Vector2(140, 60), new Vector2(220, 80));
            ApplySprite(noGo.GetComponent<Image>(), "button_gold.png", Image.Type.Sliced);
            var noLabel = noGo.GetComponentInChildren<TMP_Text>();
            noLabel.text = "No";
            noLabel.color = new Color(0.15f, 0.1f, 0.02f);
            modal.no = noGo.GetComponent<Button>();

            return modal;
        }

        private sealed class RoundPanelRefs
        {
            public GameObject root;
            public TMP_Text text;
        }

        private static RoundPanelRefs CreateRoundCompletePanel(GameObject canvas)
        {
            var result = new RoundPanelRefs();
            var root = CreateUIElement("GameObject/UI/Panel", canvas, "RoundCompletePanel");
            SetRect(root, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            root.GetComponent<Image>().color = new Color(0f, 0f, 0f, 0.8f);
            result.root = root;

            var box = CreateUIElement("GameObject/UI/Panel", root, "Box");
            SetRect(box, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(760, 560));
            ApplySprite(box.GetComponent<Image>(), "modal_box.png", Image.Type.Sliced);

            result.text = CreateLabel(box, "ResultText", "",
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(680, 480), Vector2.zero,
                TextAlignmentOptions.Center);
            result.text.fontSize = 32;
            result.text.color = Cream;

            return result;
        }

        private static void CreateHandBar(GameObject canvas, out HandUIController handController)
        {
            var handBar = CreateUIElement("GameObject/UI/Panel", canvas, "HandBar");
            SetRect(handBar, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0, 0), new Vector2(0, 210));
            handBar.GetComponent<Image>().color = new Color(0f, 0f, 0f, 0.3f);

            var layout = handBar.AddComponent<HorizontalLayoutGroup>();
            layout.childAlignment = TextAnchor.MiddleCenter;
            layout.spacing = 8;
            layout.padding = new RectOffset(20, 20, 20, 20);
            layout.childForceExpandWidth = false;
            layout.childForceExpandHeight = false;

            var cardPrefab = CreateCardButtonPrefab();

            handController = handBar.AddComponent<HandUIController>();
            BindSerialized(handController, "handContainer", handBar.transform);
            BindSerialized(handController, "cardButtonPrefab", cardPrefab);
        }

        private static GameObject CreateCardButtonPrefab()
        {
            var temp = CreateUIElement("GameObject/UI/Button - TextMeshPro", null, "CardButton");
            SetRect(temp, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(112, 162));
            ApplySprite(temp.GetComponent<Image>(), "card_face_frame.png");

            var tmp = temp.GetComponentInChildren<TMP_Text>();
            tmp.text = "A\n♠";
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.enableAutoSizing = true;
            tmp.fontSizeMin = 14;
            tmp.fontSizeMax = 40;

            var prefab = PrefabUtility.SaveAsPrefabAsset(temp, PrefabPath);
            Object.DestroyImmediate(temp);
            return prefab;
        }

        private static void CreateBidPanel(GameObject canvas, out BiddingUIController biddingController)
        {
            var panel = CreateUIElement("GameObject/UI/Panel", canvas, "BidPanel");
            SetRect(panel, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0, 230), new Vector2(700, 220));
            ApplySprite(panel.GetComponent<Image>(), "panel_navy.png", Image.Type.Sliced);

            var trickLabel = CreateLabel(panel, "TrickCountLabel", "4",
                new Vector2(0.15f, 0.6f), new Vector2(0.15f, 0.6f), new Vector2(100, 60), Vector2.zero,
                TextAlignmentOptions.Center);
            trickLabel.fontSize = 40;
            trickLabel.color = Gold;

            var downGo = CreateUIElement("GameObject/UI/Button - TextMeshPro", panel, "TrickDownButton");
            SetRect(downGo, new Vector2(0.02f, 0.6f), new Vector2(0.02f, 0.6f), new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(70, 70));
            ApplySprite(downGo.GetComponent<Image>(), "button_gold.png", Image.Type.Sliced);
            var downLabel = downGo.GetComponentInChildren<TMP_Text>();
            downLabel.text = "-";
            downLabel.color = new Color(0.15f, 0.1f, 0.02f);

            var upGo = CreateUIElement("GameObject/UI/Button - TextMeshPro", panel, "TrickUpButton");
            SetRect(upGo, new Vector2(0.30f, 0.6f), new Vector2(0.30f, 0.6f), new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(70, 70));
            ApplySprite(upGo.GetComponent<Image>(), "button_gold.png", Image.Type.Sliced);
            var upLabel = upGo.GetComponentInChildren<TMP_Text>();
            upLabel.text = "+";
            upLabel.color = new Color(0.15f, 0.1f, 0.02f);

            var dropdownGo = CreateUIElement("GameObject/UI/Dropdown - TextMeshPro", panel, "TrumpDropdown");
            SetRect(dropdownGo, new Vector2(0.55f, 0.6f), new Vector2(0.55f, 0.6f), new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(260, 60));
            ApplySprite(dropdownGo.GetComponent<Image>(), "dropdown_bg.png", Image.Type.Sliced);
            var dropdown = dropdownGo.GetComponent<TMP_Dropdown>();
            dropdown.ClearOptions();
            // Order must match the C# Trump enum: Sans, Spades, Hearts, Diamonds, Clubs.
            dropdown.AddOptions(new List<string> { "Sans", "Spades", "Hearts", "Diamonds", "Clubs" });

            var highestLabel = CreateLabel(panel, "CurrentHighestLabel", "No bids yet",
                new Vector2(0.5f, 0.2f), new Vector2(0.5f, 0.2f), new Vector2(600, 40), Vector2.zero,
                TextAlignmentOptions.Center);
            highestLabel.color = Cream;

            var bidGo = CreateUIElement("GameObject/UI/Button - TextMeshPro", panel, "BidButton");
            SetRect(bidGo, new Vector2(0.85f, 0.75f), new Vector2(0.85f, 0.75f), new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(150, 60));
            ApplySprite(bidGo.GetComponent<Image>(), "button_gold.png", Image.Type.Sliced);
            var bidLabel = bidGo.GetComponentInChildren<TMP_Text>();
            bidLabel.text = "Bid";
            bidLabel.color = new Color(0.15f, 0.1f, 0.02f);

            var passGo = CreateUIElement("GameObject/UI/Button - TextMeshPro", panel, "PassButton");
            SetRect(passGo, new Vector2(0.85f, 0.45f), new Vector2(0.85f, 0.45f), new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(150, 60));
            ApplySprite(passGo.GetComponent<Image>(), "button_gold.png", Image.Type.Sliced);
            var passLabel = passGo.GetComponentInChildren<TMP_Text>();
            passLabel.text = "Pass";
            passLabel.color = new Color(0.15f, 0.1f, 0.02f);

            biddingController = panel.AddComponent<BiddingUIController>();
            BindSerialized(biddingController, "panelRoot", panel);
            BindSerialized(biddingController, "trickCountLabel", trickLabel);
            BindSerialized(biddingController, "trickUpButton", upGo.GetComponent<Button>());
            BindSerialized(biddingController, "trickDownButton", downGo.GetComponent<Button>());
            BindSerialized(biddingController, "trumpDropdown", dropdown);
            BindSerialized(biddingController, "bidButton", bidGo.GetComponent<Button>());
            BindSerialized(biddingController, "passButton", passGo.GetComponent<Button>());
            BindSerialized(biddingController, "currentHighestLabel", highestLabel);
        }

        // ---- Helpers -----------------------------------------------------

        private static Sprite LoadSprite(string fileName) =>
            AssetDatabase.LoadAssetAtPath<Sprite>($"{ArtPath}/{fileName}");

        private static void ApplySprite(Image image, string fileName, Image.Type type = Image.Type.Simple)
        {
            var sprite = LoadSprite(fileName);
            if (sprite == null)
            {
                Debug.LogWarning($"[Estimation] Sprite '{fileName}' not found under {ArtPath}. " +
                                   "Did the art get imported yet? Try Assets > Reimport All, then re-run this command.");
                return;
            }
            image.sprite = sprite;
            image.type = type;
            image.color = Color.white;
        }

        private static GameObject CreateUIElement(string menuPath, GameObject parent, string newName)
        {
            Selection.activeGameObject = parent;
            EditorApplication.ExecuteMenuItem(menuPath);
            var go = Selection.activeGameObject;
            go.name = newName;
            return go;
        }

        private static TMP_Text CreateLabel(GameObject parent, string name, string text,
            Vector2 anchorMin, Vector2 anchorMax, Vector2 sizeDelta, Vector2 anchoredPosition,
            TextAlignmentOptions alignment)
        {
            var go = CreateUIElement("GameObject/UI/Text - TextMeshPro", parent, name);
            SetRect(go, anchorMin, anchorMax, new Vector2(0.5f, 0.5f), anchoredPosition, sizeDelta);

            var tmp = go.GetComponent<TMP_Text>();
            tmp.text = text;
            tmp.alignment = alignment;
            tmp.fontSize = 28;
            tmp.color = Color.white;
            return tmp;
        }

        private static void SetRect(GameObject go, Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot,
            Vector2 anchoredPosition, Vector2 sizeDelta)
        {
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.pivot = pivot;
            rt.anchoredPosition = anchoredPosition;
            rt.sizeDelta = sizeDelta;
        }

        private static void BindSerialized(Object target, string fieldName, Object value)
        {
            var so = new SerializedObject(target);
            var prop = so.FindProperty(fieldName);
            if (prop == null)
            {
                Debug.LogError($"[Estimation] Field '{fieldName}' not found on {target.GetType().Name}. " +
                                "The script and scene builder have drifted apart — check the field name.");
                return;
            }
            prop.objectReferenceValue = value;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void BindString(Object target, string fieldName, string value)
        {
            var so = new SerializedObject(target);
            var prop = so.FindProperty(fieldName);
            if (prop == null)
            {
                Debug.LogError($"[Estimation] Field '{fieldName}' not found on {target.GetType().Name}.");
                return;
            }
            prop.stringValue = value;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void BindArray(Object target, string fieldName, Object[] values)
        {
            var so = new SerializedObject(target);
            var prop = so.FindProperty(fieldName);
            prop.arraySize = values.Length;
            for (var i = 0; i < values.Length; i++)
                prop.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void AddSceneToBuildSettings(string scenePath)
        {
            var scenes = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            if (scenes.FindIndex(s => s.path == scenePath) < 0)
                scenes.Add(new EditorBuildSettingsScene(scenePath, true));
            EditorBuildSettings.scenes = scenes.ToArray();
        }

        private static bool TmpEssentialsPresent()
        {
            return Resources.Load<TMP_Settings>("TMP Settings") != null;
        }
    }
}
