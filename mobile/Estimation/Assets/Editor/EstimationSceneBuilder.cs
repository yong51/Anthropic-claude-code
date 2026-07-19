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
    /// Docs/UnitySetupGuide.md Part 2 ("Scene Assembly").
    ///
    /// This deliberately does NOT ship a hand-authored .unity YAML file —
    /// hand-writing Unity's scene serialization format outside the editor
    /// is error-prone and unverifiable without running Unity. Instead this
    /// runs INSIDE your real Unity install and drives Unity's own UI
    /// creation code (via EditorApplication.ExecuteMenuItem, the same
    /// commands "GameObject > UI > ..." runs), so the result is guaranteed
    /// well-formed for whatever Unity/TMP version you have installed.
    ///
    /// Layout is functional (every reference wired, nothing null at
    /// runtime), not final visual polish — there's no card art yet
    /// (see mobile/Estimation/README.md for what's still open).
    /// </summary>
    public static class EstimationSceneBuilder
    {
        public const string ScenePath = "Assets/Scenes/Table.unity";
        private const string PrefabPath = "Assets/Prefabs/CardButton.prefab";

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
            var hud = CreateHud(canvas);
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

            Debug.Log("[Estimation] Table.unity assembled, wired, and added to Build Settings. " +
                       "Start the backend (see docs/Testing_Install_Publishing_Guide.md), then press " +
                       "Play, or use the Estimation > Build menu for Android/iOS.");
        }

        // ---- Structure -------------------------------------------------

        private static void CreateCamera()
        {
            var camGo = new GameObject("Main Camera", typeof(Camera), typeof(AudioListener));
            camGo.tag = "MainCamera";
            var cam = camGo.GetComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.05f, 0.25f, 0.14f);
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
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(260, 60), new Vector2(160, -30),
                TextAlignmentOptions.TopLeft);
            hud.turnLabel = CreateLabel(hudRoot, "TurnLabel", "",
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(500, 60), new Vector2(0, -20),
                TextAlignmentOptions.Top);
            hud.trumpLabel = CreateLabel(hudRoot, "TrumpLabel", "",
                new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(500, 60), new Vector2(-260, -30),
                TextAlignmentOptions.TopRight);
            hud.errorLabel = CreateLabel(hudRoot, "ErrorLabel", "",
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(700, 40), new Vector2(0, -90),
                TextAlignmentOptions.Top);
            hud.errorLabel.color = new Color(0.9f, 0.2f, 0.2f);

            var seatPositions = new (Vector2 anchor, Vector2 offset)[]
            {
                (new Vector2(0.5f, 0f), new Vector2(0, 230)),   // bottom: local player, above hand bar
                (new Vector2(0f, 0.5f), new Vector2(160, 0)),   // left
                (new Vector2(0.5f, 1f), new Vector2(0, -160)),  // top
                (new Vector2(1f, 0.5f), new Vector2(-160, 0)),  // right
            };

            for (var i = 0; i < 4; i++)
            {
                var (anchor, offset) = seatPositions[i];
                var seatPanel = CreateUIElement("GameObject/UI/Panel", hudRoot, $"SeatPanel_{i}");
                SetRect(seatPanel, anchor, anchor, new Vector2(0.5f, 0.5f), offset, new Vector2(220, 90));
                seatPanel.GetComponent<Image>().color = new Color(0f, 0f, 0f, 0.35f);

                hud.seatNameLabels[i] = CreateLabel(seatPanel, "NameLabel", $"Seat {i}",
                    new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0, 40), new Vector2(0, -5),
                    TextAlignmentOptions.Top);
                hud.seatTrickLabels[i] = CreateLabel(seatPanel, "TrickLabel", "0",
                    new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0, 35), new Vector2(0, 5),
                    TextAlignmentOptions.Bottom);
            }

            return hud;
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
            root.GetComponent<Image>().color = new Color(0f, 0f, 0f, 0.75f);
            modal.root = root;

            var box = CreateUIElement("GameObject/UI/Panel", root, "Box");
            SetRect(box, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(600, 320));
            box.GetComponent<Image>().color = new Color(0.12f, 0.12f, 0.14f, 0.98f);

            var question = CreateLabel(box, "Question", "Dash Call?",
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0, 100), new Vector2(0, -30),
                TextAlignmentOptions.Center);
            question.fontSize = 44;

            var yesGo = CreateUIElement("GameObject/UI/Button - TextMeshPro", box, "YesButton");
            SetRect(yesGo, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0.5f),
                new Vector2(-140, 60), new Vector2(220, 80));
            yesGo.GetComponentInChildren<TMP_Text>().text = "Yes";
            modal.yes = yesGo.GetComponent<Button>();

            var noGo = CreateUIElement("GameObject/UI/Button - TextMeshPro", box, "NoButton");
            SetRect(noGo, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0.5f),
                new Vector2(140, 60), new Vector2(220, 80));
            noGo.GetComponentInChildren<TMP_Text>().text = "No";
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
            root.GetComponent<Image>().color = new Color(0f, 0f, 0f, 0.85f);
            result.root = root;

            result.text = CreateLabel(root, "ResultText", "",
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(700, 500), Vector2.zero,
                TextAlignmentOptions.Center);
            result.text.fontSize = 32;

            return result;
        }

        private static void CreateHandBar(GameObject canvas, out HandUIController handController)
        {
            var handBar = CreateUIElement("GameObject/UI/Panel", canvas, "HandBar");
            SetRect(handBar, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0, 0), new Vector2(0, 200));
            handBar.GetComponent<Image>().color = new Color(0f, 0f, 0f, 0.25f);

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
                Vector2.zero, new Vector2(110, 160));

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
                new Vector2(0, 220), new Vector2(700, 220));
            panel.GetComponent<Image>().color = new Color(0.08f, 0.08f, 0.1f, 0.95f);

            var trickLabel = CreateLabel(panel, "TrickCountLabel", "4",
                new Vector2(0.15f, 0.6f), new Vector2(0.15f, 0.6f), new Vector2(100, 60), Vector2.zero,
                TextAlignmentOptions.Center);
            trickLabel.fontSize = 40;

            var downGo = CreateUIElement("GameObject/UI/Button - TextMeshPro", panel, "TrickDownButton");
            SetRect(downGo, new Vector2(0.02f, 0.6f), new Vector2(0.02f, 0.6f), new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(70, 70));
            downGo.GetComponentInChildren<TMP_Text>().text = "-";

            var upGo = CreateUIElement("GameObject/UI/Button - TextMeshPro", panel, "TrickUpButton");
            SetRect(upGo, new Vector2(0.30f, 0.6f), new Vector2(0.30f, 0.6f), new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(70, 70));
            upGo.GetComponentInChildren<TMP_Text>().text = "+";

            var dropdownGo = CreateUIElement("GameObject/UI/Dropdown - TextMeshPro", panel, "TrumpDropdown");
            SetRect(dropdownGo, new Vector2(0.55f, 0.6f), new Vector2(0.55f, 0.6f), new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(260, 60));
            var dropdown = dropdownGo.GetComponent<TMP_Dropdown>();
            dropdown.ClearOptions();
            // Order must match the C# Trump enum: Sans, Spades, Hearts, Diamonds, Clubs.
            dropdown.AddOptions(new List<string> { "Sans", "Spades", "Hearts", "Diamonds", "Clubs" });

            var highestLabel = CreateLabel(panel, "CurrentHighestLabel", "No bids yet",
                new Vector2(0.5f, 0.2f), new Vector2(0.5f, 0.2f), new Vector2(600, 40), Vector2.zero,
                TextAlignmentOptions.Center);

            var bidGo = CreateUIElement("GameObject/UI/Button - TextMeshPro", panel, "BidButton");
            SetRect(bidGo, new Vector2(0.85f, 0.75f), new Vector2(0.85f, 0.75f), new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(150, 60));
            bidGo.GetComponentInChildren<TMP_Text>().text = "Bid";

            var passGo = CreateUIElement("GameObject/UI/Button - TextMeshPro", panel, "PassButton");
            SetRect(passGo, new Vector2(0.85f, 0.45f), new Vector2(0.85f, 0.45f), new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(150, 60));
            passGo.GetComponentInChildren<TMP_Text>().text = "Pass";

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
