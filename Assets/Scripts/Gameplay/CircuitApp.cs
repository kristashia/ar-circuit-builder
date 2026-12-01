using System.Collections.Generic;
using CircuitBuilder.Simulation;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR.ARSubsystems;

namespace CircuitBuilder.Gameplay
{
    /// <summary>Entry point: builds the UI, places the board on a detected surface, routes taps, and runs the levels.</summary>
    public sealed class CircuitApp : MonoBehaviour
    {
        Camera cam;
        ARRaycastManager raycaster;
        ARPlaneManager planeManager;
        CircuitBoard board;
        bool boardPlaced;
        int levelIndex;
        bool levelDone;
        Tool tool = Tool.Wire;
        PartView selected;

        Text titleText, goalText, statusText, readoutText, lessonText;
        GameObject lessonPanel, nextButton, readoutPanel;
        RectTransform paletteRow;
        readonly Dictionary<Tool, Image> paletteImages = new();
        readonly List<ARRaycastHit> arHits = new();
        readonly List<RaycastResult> uiHits = new();
        Font font;

        static readonly Color Accent = new(0.15f, 0.55f, 0.95f);
        static readonly Color PanelColor = new(0.05f, 0.07f, 0.1f, 0.82f);

        void Start()
        {
            cam = Camera.main;
            raycaster = FindAnyObjectByType<ARRaycastManager>();
            planeManager = FindAnyObjectByType<ARPlaneManager>();
            font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

            var boardGo = new GameObject("CircuitBoard");
            board = boardGo.AddComponent<CircuitBoard>();
            board.Build();
            board.Changed += OnCircuitChanged;
            boardGo.SetActive(false);

            BuildUI();
            LoadLevel(0);

            if (!ArAvailable()) Invoke(nameof(PlaceInFrontOfCamera), 0.5f);
        }

        static bool ArAvailable() =>
            !Application.isEditor && ARSession.state != ARSessionState.Unsupported && ARSession.state != ARSessionState.None;

        void Update()
        {
            var pointer = Pointer.current;
            if (pointer == null || !pointer.press.wasPressedThisFrame) return;
            Vector2 pos = pointer.position.ReadValue();
            if (IsOverUI(pos)) return;

            if (!boardPlaced) { TryPlaceBoard(pos); return; }

            if (Physics.Raycast(cam.ScreenPointToRay(pos), out var hit, 5f) && hit.collider.TryGetComponent<EdgeSlot>(out var slot))
                HandleSlotTap(slot);
        }

        bool IsOverUI(Vector2 pos)
        {
            if (EventSystem.current == null) return false;
            uiHits.Clear();
            EventSystem.current.RaycastAll(new PointerEventData(EventSystem.current) { position = pos }, uiHits);
            return uiHits.Count > 0;
        }

        void TryPlaceBoard(Vector2 screenPos)
        {
            if (raycaster == null || !ArAvailable()) { PlaceInFrontOfCamera(); return; }
            if (!raycaster.Raycast(screenPos, arHits, TrackableType.PlaneWithinPolygon)) return;
            PlaceBoard(arHits[0].pose.position);
        }

        void PlaceInFrontOfCamera()
        {
            if (boardPlaced) return;
            if (!ArAvailable() && cam.transform.parent) cam.transform.parent.rotation = Quaternion.Euler(34f, 0, 0);
            var flatForward = Vector3.ProjectOnPlane(cam.transform.forward, Vector3.up).normalized;
            if (flatForward.sqrMagnitude < 0.01f) flatForward = Vector3.forward;
            PlaceBoard(cam.transform.position + flatForward * 0.45f + Vector3.down * 0.3f);
        }

        void PlaceBoard(Vector3 position)
        {
            board.transform.position = position;
            var toBoard = Vector3.ProjectOnPlane(position - cam.transform.position, Vector3.up);
            board.transform.rotation = toBoard.sqrMagnitude > 1e-4f ? Quaternion.LookRotation(toBoard) : Quaternion.identity;
            board.gameObject.SetActive(true);
            boardPlaced = true;
            SetPlanesVisible(false);
            UpdateStatus();
        }

        void SetPlanesVisible(bool visible)
        {
            if (planeManager == null) return;
            planeManager.enabled = visible;
            foreach (var plane in planeManager.trackables) plane.gameObject.SetActive(visible);
        }

        void HandleSlotTap(EdgeSlot slot)
        {
            var existing = board.GetPart(slot);
            if (tool == Tool.Erase)
            {
                if (existing == selected) selected = null;
                board.Remove(slot);
                return;
            }
            if (existing != null)
            {
                selected = existing;
                existing.Interact();
                UpdateReadout();
                return;
            }
            selected = board.Place(slot, PartCatalog.Kind(tool));
            UpdateReadout();
        }

        void OnCircuitChanged()
        {
            UpdateReadout();
            UpdateStatus();
            var level = CircuitLevels.All[levelIndex];
            if (!levelDone && level.IsComplete(board))
            {
                levelDone = true;
                lessonText.text = $"<b>Level complete!</b>\n\n{level.Lesson}";
                lessonPanel.SetActive(true);
                nextButton.SetActive(levelIndex < CircuitLevels.All.Length - 1);
            }
        }

        void UpdateStatus()
        {
            if (!boardPlaced) { statusText.text = ArAvailable() ? "Move your phone to find a table, then tap it to place the board" : "Loading…"; return; }
            var r = board.LastResult;
            int burnt = 0;
            foreach (var p in board.Parts) if (p.Burnt) burnt++;
            statusText.text = r.ShortCircuit ? "<color=#ff5555>⚠ Short circuit! The battery is shorted by a wire.</color>"
                : burnt > 0 ? "<color=#ffaa33>An LED burnt out — too much current! Erase it or add resistance.</color>"
                : $"Tool: {PartCatalog.Label(tool)}  •  Tap a slot between two dots";
        }

        void UpdateReadout()
        {
            bool show = selected != null;
            readoutPanel.SetActive(show);
            if (show) readoutText.text = selected.Describe();
        }

        void LoadLevel(int index)
        {
            levelIndex = index;
            levelDone = false;
            selected = null;
            var level = CircuitLevels.All[index];
            titleText.text = level.Title;
            goalText.text = level.Goal;
            lessonPanel.SetActive(false);
            BuildPalette(level.Palette);
            board.Clear();
        }

        // ---------- UI construction ----------

        void BuildUI()
        {
            if (FindAnyObjectByType<EventSystem>() == null)
            {
                var es = new GameObject("EventSystem", typeof(EventSystem));
                es.AddComponent<InputSystemUIInputModule>();
            }

            var canvasGo = new GameObject("UI", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            canvasGo.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = canvasGo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1080, 1920);
            scaler.matchWidthOrHeight = 0.5f;
            var root = canvasGo.GetComponent<RectTransform>();

            var top = Panel(root, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, -330), new Vector2(0, -40));
            titleText = Label(top, 54, FontStyle.Bold, TextAnchor.UpperLeft, new Vector2(0, 0.62f), Vector2.one);
            goalText = Label(top, 38, FontStyle.Normal, TextAnchor.UpperLeft, Vector2.zero, new Vector2(1, 0.64f));

            readoutPanel = Panel(root, new Vector2(1, 1), new Vector2(1, 1), new Vector2(-420, -640), new Vector2(-30, -350)).gameObject;
            readoutText = Label(readoutPanel.transform, 36, FontStyle.Normal, TextAnchor.UpperLeft, Vector2.zero, Vector2.one);
            readoutPanel.SetActive(false);

            var status = Panel(root, new Vector2(0, 0), new Vector2(1, 0), new Vector2(0, 330), new Vector2(0, 430));
            statusText = Label(status, 34, FontStyle.Normal, TextAnchor.MiddleCenter, Vector2.zero, Vector2.one);

            var actions = new GameObject("Actions", typeof(RectTransform), typeof(HorizontalLayoutGroup)).GetComponent<RectTransform>();
            actions.SetParent(root, false);
            SetAnchors(actions, new Vector2(0, 0), new Vector2(1, 0), new Vector2(30, 440), new Vector2(-30, 540));
            ConfigureRow(actions.GetComponent<HorizontalLayoutGroup>());
            Button(actions, "Clear", () => { selected = null; board.Clear(); });
            Button(actions, "Move board", () => { boardPlaced = false; board.gameObject.SetActive(false); SetPlanesVisible(true); if (!ArAvailable()) PlaceInFrontOfCamera(); UpdateStatus(); });
            Button(actions, "Skip level", () => LoadLevel((levelIndex + 1) % CircuitLevels.All.Length));

            paletteRow = new GameObject("Palette", typeof(RectTransform), typeof(HorizontalLayoutGroup)).GetComponent<RectTransform>();
            paletteRow.SetParent(root, false);
            SetAnchors(paletteRow, new Vector2(0, 0), new Vector2(1, 0), new Vector2(20, 60), new Vector2(-20, 310));
            ConfigureRow(paletteRow.GetComponent<HorizontalLayoutGroup>());

            var lesson = Panel(root, new Vector2(0.06f, 0.35f), new Vector2(0.94f, 0.68f), Vector2.zero, Vector2.zero);
            lessonPanel = lesson.gameObject;
            lessonText = Label(lesson, 40, FontStyle.Normal, TextAnchor.UpperCenter, new Vector2(0, 0.3f), Vector2.one);
            var lessonButtons = new GameObject("LessonButtons", typeof(RectTransform), typeof(HorizontalLayoutGroup)).GetComponent<RectTransform>();
            lessonButtons.SetParent(lesson, false);
            SetAnchors(lessonButtons, Vector2.zero, new Vector2(1, 0.26f), Vector2.zero, Vector2.zero);
            ConfigureRow(lessonButtons.GetComponent<HorizontalLayoutGroup>());
            Button(lessonButtons, "Keep building", () => lessonPanel.SetActive(false));
            nextButton = Button(lessonButtons, "Next level ▶", () => LoadLevel(levelIndex + 1)).gameObject;
        }

        void BuildPalette(Tool[] tools)
        {
            foreach (Transform child in paletteRow) Destroy(child.gameObject);
            paletteImages.Clear();
            foreach (var t in tools)
            {
                var captured = t;
                var b = Button(paletteRow, PartCatalog.Label(t), () => SelectTool(captured));
                paletteImages[t] = b.GetComponent<Image>();
            }
            SelectTool(tools.Length > 0 ? tools[0] : Tool.Wire);
        }

        void SelectTool(Tool t)
        {
            tool = t;
            foreach (var kv in paletteImages) kv.Value.color = kv.Key == t ? Accent : new Color(0.2f, 0.22f, 0.26f, 0.95f);
            UpdateStatus();
        }

        static void ConfigureRow(HorizontalLayoutGroup row)
        {
            row.spacing = 14;
            row.childForceExpandWidth = true;
            row.childForceExpandHeight = true;
            row.childControlWidth = true;
            row.childControlHeight = true;
        }

        static void SetAnchors(RectTransform rt, Vector2 min, Vector2 max, Vector2 offMin, Vector2 offMax)
        {
            rt.anchorMin = min; rt.anchorMax = max; rt.offsetMin = offMin; rt.offsetMax = offMax;
        }

        RectTransform Panel(Transform parent, Vector2 min, Vector2 max, Vector2 offMin, Vector2 offMax)
        {
            var go = new GameObject("Panel", typeof(RectTransform), typeof(Image));
            var rt = go.GetComponent<RectTransform>();
            rt.SetParent(parent, false);
            SetAnchors(rt, min, max, offMin, offMax);
            go.GetComponent<Image>().color = PanelColor;
            return rt;
        }

        Text Label(Transform parent, int size, FontStyle style, TextAnchor anchor, Vector2 min, Vector2 max)
        {
            var go = new GameObject("Text", typeof(RectTransform), typeof(Text));
            var rt = go.GetComponent<RectTransform>();
            rt.SetParent(parent, false);
            SetAnchors(rt, min, max, new Vector2(28, 14), new Vector2(-28, -14));
            var text = go.GetComponent<Text>();
            text.font = font;
            text.fontSize = size;
            text.fontStyle = style;
            text.alignment = anchor;
            text.color = Color.white;
            text.supportRichText = true;
            text.raycastTarget = false;
            return text;
        }

        Button Button(Transform parent, string label, UnityEngine.Events.UnityAction onClick)
        {
            var go = new GameObject(label, typeof(RectTransform), typeof(Image), typeof(Button));
            go.transform.SetParent(parent, false);
            go.GetComponent<Image>().color = new Color(0.2f, 0.22f, 0.26f, 0.95f);
            var button = go.GetComponent<Button>();
            button.onClick.AddListener(onClick);
            var text = Label(go.transform, 34, FontStyle.Bold, TextAnchor.MiddleCenter, Vector2.zero, Vector2.one);
            text.text = label;
            text.resizeTextForBestFit = true;
            text.resizeTextMinSize = 20;
            text.resizeTextMaxSize = 36;
            return button;
        }
    }
}
