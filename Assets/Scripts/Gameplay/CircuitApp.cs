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
        bool desktop;
        CanvasScaler scaler;
        GameObject table;

        static readonly Color Accent = new(0.15f, 0.55f, 0.95f);
        static readonly Color PanelColor = new(0.06f, 0.08f, 0.12f, 0.86f);
        static readonly Color ButtonColor = new(0.16f, 0.19f, 0.25f, 0.95f);

        static Color PartColor(Tool t) => t switch
        {
            Tool.Wire => new Color(0.4f, 0.7f, 1f),
            Tool.Battery => new Color(1f, 0.7f, 0.25f),
            Tool.Bulb => new Color(1f, 0.9f, 0.5f),
            Tool.Led => new Color(1f, 0.4f, 0.35f),
            Tool.Resistor => new Color(0.85f, 0.75f, 0.55f),
            Tool.Switch => new Color(0.6f, 0.9f, 0.6f),
            _ => new Color(0.9f, 0.5f, 0.5f),
        };

        void Start()
        {
            cam = Camera.main;
            raycaster = FindAnyObjectByType<ARRaycastManager>();
            planeManager = FindAnyObjectByType<ARPlaneManager>();
            font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            desktop = Application.isEditor || !Application.isMobilePlatform || Application.platform == RuntimePlatform.WebGLPlayer;
            SetupLighting();
            PostFx.Create(!desktop);

            var boardGo = new GameObject("CircuitBoard");
            board = boardGo.AddComponent<CircuitBoard>();
            board.Build();
            board.Changed += OnCircuitChanged;
            boardGo.SetActive(false);

            BuildUI();
            LoadLevel(0);

            if (desktop) Invoke(nameof(PlaceInFrontOfCamera), 0.5f);
        }

        static bool ArAvailable() =>
            !Application.isEditor && ARSession.state != ARSessionState.Unsupported && ARSession.state != ARSessionState.None;

        void Update()
        {
            if (scaler) scaler.matchWidthOrHeight = Screen.width > Screen.height ? 1f : 0f;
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
            if (!ArAvailable() && cam.transform.parent) cam.transform.parent.rotation = Quaternion.Euler(Screen.width > Screen.height ? 38f : 33f, 0, 0);
            var flatForward = Vector3.ProjectOnPlane(cam.transform.forward, Vector3.up).normalized;
            if (flatForward.sqrMagnitude < 0.01f) flatForward = Vector3.forward;
            PlaceBoard(cam.transform.position + flatForward * (Screen.width > Screen.height ? 0.36f : 0.47f) + Vector3.down * 0.3f);
        }

        void PlaceBoard(Vector3 position)
        {
            board.transform.position = position;
            var toBoard = Vector3.ProjectOnPlane(position - cam.transform.position, Vector3.up);
            board.transform.rotation = toBoard.sqrMagnitude > 1e-4f ? Quaternion.LookRotation(toBoard) : Quaternion.identity;
            board.gameObject.SetActive(true);
            boardPlaced = true;
            if (desktop) BuildDesk();
            SetPlanesVisible(false);
            UpdateStatus();
        }

        void SetupLighting()
        {
            var sun = FindAnyObjectByType<Light>();
            if (sun)
            {
                sun.shadows = LightShadows.Soft;
                sun.shadowStrength = desktop ? 0.75f : 0.5f;
                sun.intensity = 1.15f;
                sun.color = new Color(1f, 0.96f, 0.9f);
            }
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.55f, 0.6f, 0.7f);
            RenderSettings.ambientEquatorColor = new Color(0.4f, 0.38f, 0.36f);
            RenderSettings.ambientGroundColor = new Color(0.2f, 0.18f, 0.16f);
            if (desktop) cam.backgroundColor = new Color(0.07f, 0.08f, 0.11f);
        }

        /// <summary>Desktop stand-in for a real table: a wooden desk under the board.</summary>
        void BuildDesk()
        {
            if (table == null)
            {
                table = GameObject.CreatePrimitive(PrimitiveType.Cube);
                table.name = "Desk";
                Destroy(table.GetComponent<Collider>());
                const int w = 512;
                var tex = new Texture2D(w, w, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Repeat };
                var px = new Color32[w * w];
                for (int y = 0; y < w; y++)
                    for (int x = 0; x < w; x++)
                    {
                        float grain = Mathf.PerlinNoise(x * 0.004f, y * 0.08f) * 0.6f + Mathf.PerlinNoise(x * 0.02f, y * 0.5f) * 0.25f;
                        float ring = Mathf.Sin(grain * 40f) * 0.5f + 0.5f;
                        px[y * w + x] = Color.Lerp(new Color(0.42f, 0.25f, 0.14f), new Color(0.62f, 0.4f, 0.24f), ring * 0.6f + grain * 0.4f);
                    }
                tex.SetPixels32(px); tex.Apply(true);
                var mat = Materials.Textured(tex, 0.35f);
                mat.mainTextureScale = new Vector2(2, 2);
                table.GetComponent<Renderer>().sharedMaterial = mat;
                table.transform.localScale = new Vector3(2.4f, 0.04f, 1.6f);
            }
            table.transform.SetPositionAndRotation(board.transform.position + Vector3.down * 0.031f + board.transform.forward * 0.3f, board.transform.rotation);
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
            scaler = canvasGo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1080, 1920);
            scaler.matchWidthOrHeight = 0.5f;
            var root = canvasGo.GetComponent<RectTransform>();

            var top = Panel(root, new Vector2(0, 1), new Vector2(1, 1), new Vector2(24, -340), new Vector2(-24, -40));
            var accentBar = new GameObject("Accent", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            accentBar.rectTransform.SetParent(top, false);
            SetAnchors(accentBar.rectTransform, new Vector2(0, 0.15f), new Vector2(0, 0.85f), new Vector2(10, 0), new Vector2(18, 0));
            accentBar.sprite = UiKit.Rounded; accentBar.type = Image.Type.Sliced; accentBar.pixelsPerUnitMultiplier = 6; accentBar.color = Accent; accentBar.raycastTarget = false;
            titleText = Label(top, 54, FontStyle.Bold, TextAnchor.UpperLeft, new Vector2(0, 0.62f), Vector2.one);
            goalText = Label(top, 38, FontStyle.Normal, TextAnchor.UpperLeft, Vector2.zero, new Vector2(1, 0.64f));

            readoutPanel = Panel(root, new Vector2(1, 1), new Vector2(1, 1), new Vector2(-420, -640), new Vector2(-30, -350)).gameObject;
            readoutText = Label(readoutPanel.transform, 36, FontStyle.Normal, TextAnchor.UpperLeft, Vector2.zero, Vector2.one);
            readoutPanel.SetActive(false);

            var status = Panel(root, new Vector2(0, 0), new Vector2(1, 0), new Vector2(24, 330), new Vector2(-24, 430));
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
                var label = b.GetComponentInChildren<Text>().rectTransform;
                SetAnchors(label, Vector2.zero, new Vector2(1, 0.38f), new Vector2(6, 8), new Vector2(-6, 0));
                var icon = new GameObject("Icon", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
                icon.rectTransform.SetParent(b.transform, false);
                SetAnchors(icon.rectTransform, new Vector2(0.15f, 0.38f), new Vector2(0.85f, 0.95f), Vector2.zero, Vector2.zero);
                icon.sprite = UiKit.Icon(t); icon.preserveAspect = true; icon.raycastTarget = false;
                icon.color = PartColor(t);
            }
            SelectTool(tools.Length > 0 ? tools[0] : Tool.Wire);
        }

        void SelectTool(Tool t)
        {
            tool = t;
            foreach (var kv in paletteImages)
            {
                kv.Value.color = kv.Key == t ? Accent : ButtonColor;
                kv.Value.transform.localScale = Vector3.one * (kv.Key == t ? 1.06f : 1f);
            }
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
            var img = go.GetComponent<Image>();
            img.sprite = UiKit.Rounded; img.type = Image.Type.Sliced; img.color = PanelColor;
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
            var shadow = go.AddComponent<Shadow>();
            shadow.effectColor = new Color(0, 0, 0, 0.5f);
            shadow.effectDistance = new Vector2(2, -2);
            return text;
        }

        Button Button(Transform parent, string label, UnityEngine.Events.UnityAction onClick)
        {
            var go = new GameObject(label, typeof(RectTransform), typeof(Image), typeof(Button));
            go.transform.SetParent(parent, false);
            var img = go.GetComponent<Image>();
            img.sprite = UiKit.Rounded; img.type = Image.Type.Sliced; img.color = ButtonColor;
            var button = go.GetComponent<Button>();
            var colors = button.colors; colors.pressedColor = new Color(0.8f, 0.8f, 0.8f); button.colors = colors;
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
