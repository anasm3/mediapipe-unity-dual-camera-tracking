#if UNITY_EDITOR
using UnityEngine;
using UnityEditor;
using UnityEngine.UI;
using UnityEngine.EventSystems;

namespace MediaPipeIntegration
{
    /// <summary>
    /// Editor utility to create the Camera Setup Panel prefab.
    /// Access via: Tools > MediaPipe > Create Camera Setup Panel Prefab
    /// </summary>
    public class CameraSetupPanelCreator
    {
        [MenuItem("Tools/MediaPipe/Create Camera Setup Panel Prefab")]
        public static void CreatePrefab()
        {
            // Create folder if needed
            string prefabFolder = "Assets/Prefabs/MediaPipe";
            if (!AssetDatabase.IsValidFolder("Assets/Prefabs"))
                AssetDatabase.CreateFolder("Assets", "Prefabs");
            if (!AssetDatabase.IsValidFolder(prefabFolder))
                AssetDatabase.CreateFolder("Assets/Prefabs", "MediaPipe");
            
            // Create main Canvas
            GameObject canvas = CreateCanvas();
            
            // Create EventSystem as child of canvas (so it's part of prefab)
            CreateEventSystem(canvas.transform);
            
            // Create Camera Option prefab first
            GameObject optionPrefab = CreateCameraOptionPrefab(prefabFolder);
            
            // Create the main panel
            GameObject panel = CreateMainPanel(canvas.transform, optionPrefab);
            
            // Save Canvas as prefab
            string prefabPath = $"{prefabFolder}/CameraSetupCanvas.prefab";
            PrefabUtility.SaveAsPrefabAsset(canvas, prefabPath);
            
            Debug.Log($"[CameraSetupPanelCreator] Created prefab at: {prefabPath}");
            Debug.Log($"[CameraSetupPanelCreator] Camera Option prefab at: {prefabFolder}/CameraOptionPrefab.prefab");
            
            // Select the created prefab
            Selection.activeObject = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
            
            // Clean up scene object
            Object.DestroyImmediate(canvas);
            
            EditorUtility.DisplayDialog("Prefab Created", 
                $"Camera Setup Panel prefab created!\n\n" +
                $"Location: {prefabPath}\n\n" +
                "Drag it into your scene to use it.\n" +
                "Make sure to disable or remove CameraSetupWizard if using this instead.\n\n" +
                "EventSystem is included in the prefab for input handling.",
                "OK");
        }
        
        private static GameObject CreateCanvas()
        {
            GameObject canvasObj = new GameObject("CameraSetupCanvas");
            
            Canvas canvas = canvasObj.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 100; // On top of everything
            
            CanvasScaler scaler = canvasObj.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            
            canvasObj.AddComponent<GraphicRaycaster>();
            
            return canvasObj;
        }
        
        private static void CreateEventSystem(Transform parent)
        {
            // NOTE: EventSystem is NOT created in the prefab because:
            // 1. The scene likely already has an EventSystem
            // 2. The correct input module depends on project settings (old vs new Input System)
            // If you need an EventSystem, add one via: GameObject > UI > Event System
            Debug.Log("[CameraSetupPanelCreator] EventSystem NOT included in prefab. " +
                      "If UI doesn't respond, add an EventSystem to your scene: GameObject > UI > Event System");
        }
        
        private static GameObject CreateMainPanel(Transform parent, GameObject optionPrefab)
        {
            // Semi-transparent background overlay
            GameObject overlay = new GameObject("Overlay");
            overlay.transform.SetParent(parent);
            RectTransform overlayRect = overlay.AddComponent<RectTransform>();
            overlayRect.anchorMin = Vector2.zero;
            overlayRect.anchorMax = Vector2.one;
            overlayRect.offsetMin = Vector2.zero;
            overlayRect.offsetMax = Vector2.zero;
            
            Image overlayImg = overlay.AddComponent<Image>();
            overlayImg.color = new Color(0, 0, 0, 0.7f);
            
            // Main panel
            GameObject panel = new GameObject("CameraSetupPanel");
            panel.transform.SetParent(overlay.transform);
            RectTransform panelRect = panel.AddComponent<RectTransform>();
            panelRect.anchorMin = new Vector2(0.1f, 0.1f);
            panelRect.anchorMax = new Vector2(0.9f, 0.9f);
            panelRect.offsetMin = Vector2.zero;
            panelRect.offsetMax = Vector2.zero;
            
            Image panelImg = panel.AddComponent<Image>();
            panelImg.color = new Color(0.15f, 0.15f, 0.2f, 1f);
            
            // Add the CameraSetupPanel script
            CameraSetupPanel setupPanel = panel.AddComponent<CameraSetupPanel>();
            
            // Title
            GameObject title = CreateText(panel.transform, "Title", "Camera Setup", 32, TextAnchor.MiddleCenter);
            RectTransform titleRect = title.GetComponent<RectTransform>();
            titleRect.anchorMin = new Vector2(0, 0.9f);
            titleRect.anchorMax = new Vector2(1, 1f);
            titleRect.offsetMin = new Vector2(20, 0);
            titleRect.offsetMax = new Vector2(-20, -10);
            
            // Instructions
            GameObject instructions = CreateText(panel.transform, "Instructions", 
                "Click 'Hands' to assign a camera for hand tracking.\nClick 'Face' to assign a camera for face tracking.", 
                16, TextAnchor.MiddleCenter);
            RectTransform instrRect = instructions.GetComponent<RectTransform>();
            instrRect.anchorMin = new Vector2(0, 0.82f);
            instrRect.anchorMax = new Vector2(1, 0.9f);
            instrRect.offsetMin = new Vector2(20, 0);
            instrRect.offsetMax = new Vector2(-20, 0);
            
            // Scroll view for camera list
            GameObject scrollView = CreateScrollView(panel.transform);
            RectTransform scrollRect = scrollView.GetComponent<RectTransform>();
            scrollRect.anchorMin = new Vector2(0.02f, 0.15f);
            scrollRect.anchorMax = new Vector2(0.98f, 0.8f);
            scrollRect.offsetMin = Vector2.zero;
            scrollRect.offsetMax = Vector2.zero;
            
            Transform content = scrollView.transform.Find("Viewport/Content");
            
            // Status text
            GameObject status = CreateText(panel.transform, "StatusText", "Initializing cameras...", 18, TextAnchor.MiddleCenter);
            RectTransform statusRect = status.GetComponent<RectTransform>();
            statusRect.anchorMin = new Vector2(0, 0.08f);
            statusRect.anchorMax = new Vector2(1, 0.14f);
            statusRect.offsetMin = new Vector2(20, 0);
            statusRect.offsetMax = new Vector2(-20, 0);
            
            // Apply button
            GameObject applyBtn = CreateButton(panel.transform, "ApplyButton", "Start Tracking", 
                new Color(0.2f, 0.6f, 0.2f, 1f));
            RectTransform applyRect = applyBtn.GetComponent<RectTransform>();
            applyRect.anchorMin = new Vector2(0.3f, 0.02f);
            applyRect.anchorMax = new Vector2(0.7f, 0.07f);
            applyRect.offsetMin = Vector2.zero;
            applyRect.offsetMax = Vector2.zero;
            
            // Wire up references using SerializedObject
            SerializedObject so = new SerializedObject(setupPanel);
            so.FindProperty("cameraListContent").objectReferenceValue = content;
            so.FindProperty("cameraOptionPrefab").objectReferenceValue = optionPrefab;
            so.FindProperty("applyButton").objectReferenceValue = applyBtn.GetComponent<Button>();
            so.FindProperty("statusText").objectReferenceValue = status.GetComponent<Text>();
            so.ApplyModifiedPropertiesWithoutUndo();
            
            return panel;
        }
        
        private static GameObject CreateCameraOptionPrefab(string folder)
        {
            GameObject option = new GameObject("CameraOptionPrefab");
            RectTransform optRect = option.AddComponent<RectTransform>();
            optRect.sizeDelta = new Vector2(0, 280);
            
            // Background
            Image bg = option.AddComponent<Image>();
            bg.color = new Color(0.2f, 0.2f, 0.25f, 1f);
            
            // Preview image
            GameObject preview = new GameObject("Preview");
            preview.transform.SetParent(option.transform);
            RectTransform previewRect = preview.AddComponent<RectTransform>();
            previewRect.anchorMin = new Vector2(0.02f, 0.15f);
            previewRect.anchorMax = new Vector2(0.6f, 0.95f);
            previewRect.offsetMin = Vector2.zero;
            previewRect.offsetMax = Vector2.zero;
            RawImage rawImg = preview.AddComponent<RawImage>();
            rawImg.color = Color.white;
            
            // Camera name
            GameObject nameText = CreateText(option.transform, "CameraName", "Camera Name", 18, TextAnchor.MiddleLeft);
            RectTransform nameRect = nameText.GetComponent<RectTransform>();
            nameRect.anchorMin = new Vector2(0.02f, 0.02f);
            nameRect.anchorMax = new Vector2(0.6f, 0.12f);
            nameRect.offsetMin = Vector2.zero;
            nameRect.offsetMax = Vector2.zero;
            
            // Hands button
            GameObject handsBtn = CreateButton(option.transform, "HandsButton", "👋 Hands", 
                new Color(0.3f, 0.5f, 0.8f, 1f));
            RectTransform handsRect = handsBtn.GetComponent<RectTransform>();
            handsRect.anchorMin = new Vector2(0.65f, 0.55f);
            handsRect.anchorMax = new Vector2(0.98f, 0.9f);
            handsRect.offsetMin = Vector2.zero;
            handsRect.offsetMax = Vector2.zero;
            
            // Face button
            GameObject faceBtn = CreateButton(option.transform, "FaceButton", "😊 Face", 
                new Color(0.8f, 0.5f, 0.3f, 1f));
            RectTransform faceRect = faceBtn.GetComponent<RectTransform>();
            faceRect.anchorMin = new Vector2(0.65f, 0.15f);
            faceRect.anchorMax = new Vector2(0.98f, 0.5f);
            faceRect.offsetMin = Vector2.zero;
            faceRect.offsetMax = Vector2.zero;
            
            // Selection indicators
            GameObject handsIndicator = CreateIndicator(option.transform, "Camera1Indicator", "HANDS ✓", Color.green);
            RectTransform handsIndRect = handsIndicator.GetComponent<RectTransform>();
            handsIndRect.anchorMin = new Vector2(0.02f, 0.85f);
            handsIndRect.anchorMax = new Vector2(0.25f, 0.95f);
            handsIndRect.offsetMin = Vector2.zero;
            handsIndRect.offsetMax = Vector2.zero;
            handsIndicator.SetActive(false);
            
            GameObject faceIndicator = CreateIndicator(option.transform, "Camera2Indicator", "FACE ✓", Color.cyan);
            RectTransform faceIndRect = faceIndicator.GetComponent<RectTransform>();
            faceIndRect.anchorMin = new Vector2(0.27f, 0.85f);
            faceIndRect.anchorMax = new Vector2(0.5f, 0.95f);
            faceIndRect.offsetMin = Vector2.zero;
            faceIndRect.offsetMax = Vector2.zero;
            faceIndicator.SetActive(false);
            
            // Add CameraOptionUI component
            CameraOptionUI optionUI = option.AddComponent<CameraOptionUI>();
            
            // Wire up references
            SerializedObject so = new SerializedObject(optionUI);
            so.FindProperty("previewImage").objectReferenceValue = rawImg;
            so.FindProperty("cameraNameText").objectReferenceValue = nameText.GetComponent<Text>();
            so.FindProperty("selectAsCamera1Button").objectReferenceValue = handsBtn.GetComponent<Button>();
            so.FindProperty("selectAsCamera2Button").objectReferenceValue = faceBtn.GetComponent<Button>();
            so.FindProperty("camera1Indicator").objectReferenceValue = handsIndicator.GetComponent<Image>();
            so.FindProperty("camera2Indicator").objectReferenceValue = faceIndicator.GetComponent<Image>();
            so.ApplyModifiedPropertiesWithoutUndo();
            
            // Save as prefab
            string prefabPath = $"{folder}/CameraOptionPrefab.prefab";
            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(option, prefabPath);
            
            Object.DestroyImmediate(option);
            
            return prefab;
        }
        
        private static GameObject CreateScrollView(Transform parent)
        {
            GameObject scrollView = new GameObject("ScrollView");
            scrollView.transform.SetParent(parent);
            RectTransform scrollRect = scrollView.AddComponent<RectTransform>();
            
            Image scrollBg = scrollView.AddComponent<Image>();
            scrollBg.color = new Color(0.1f, 0.1f, 0.12f, 1f);
            
            ScrollRect scroll = scrollView.AddComponent<ScrollRect>();
            scroll.horizontal = false;
            scroll.vertical = true;
            
            // Viewport
            GameObject viewport = new GameObject("Viewport");
            viewport.transform.SetParent(scrollView.transform);
            RectTransform vpRect = viewport.AddComponent<RectTransform>();
            vpRect.anchorMin = Vector2.zero;
            vpRect.anchorMax = Vector2.one;
            vpRect.offsetMin = new Vector2(5, 5);
            vpRect.offsetMax = new Vector2(-5, -5);
            
            Image vpMask = viewport.AddComponent<Image>();
            vpMask.color = Color.white;
            Mask mask = viewport.AddComponent<Mask>();
            mask.showMaskGraphic = false;
            
            // Content
            GameObject content = new GameObject("Content");
            content.transform.SetParent(viewport.transform);
            RectTransform contentRect = content.AddComponent<RectTransform>();
            contentRect.anchorMin = new Vector2(0, 1);
            contentRect.anchorMax = new Vector2(1, 1);
            contentRect.pivot = new Vector2(0.5f, 1);
            contentRect.offsetMin = Vector2.zero;
            contentRect.offsetMax = Vector2.zero;
            
            VerticalLayoutGroup vlg = content.AddComponent<VerticalLayoutGroup>();
            vlg.spacing = 10;
            vlg.padding = new RectOffset(10, 10, 10, 10);
            vlg.childControlWidth = true;
            vlg.childControlHeight = false;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;
            
            ContentSizeFitter csf = content.AddComponent<ContentSizeFitter>();
            csf.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            
            scroll.viewport = vpRect;
            scroll.content = contentRect;
            
            return scrollView;
        }
        
        private static GameObject CreateText(Transform parent, string name, string text, int fontSize, TextAnchor alignment)
        {
            GameObject textObj = new GameObject(name);
            textObj.transform.SetParent(parent);
            RectTransform rect = textObj.AddComponent<RectTransform>();
            
            Text txt = textObj.AddComponent<Text>();
            txt.text = text;
            txt.fontSize = fontSize;
            txt.alignment = alignment;
            txt.color = Color.white;
            txt.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            
            return textObj;
        }
        
        private static GameObject CreateButton(Transform parent, string name, string text, Color color)
        {
            GameObject btnObj = new GameObject(name);
            btnObj.transform.SetParent(parent);
            RectTransform rect = btnObj.AddComponent<RectTransform>();
            
            Image img = btnObj.AddComponent<Image>();
            img.color = color;
            
            Button btn = btnObj.AddComponent<Button>();
            ColorBlock colors = btn.colors;
            colors.highlightedColor = color * 1.2f;
            colors.pressedColor = color * 0.8f;
            btn.colors = colors;
            
            // Button text
            GameObject textObj = CreateText(btnObj.transform, "Text", text, 20, TextAnchor.MiddleCenter);
            RectTransform textRect = textObj.GetComponent<RectTransform>();
            textRect.anchorMin = Vector2.zero;
            textRect.anchorMax = Vector2.one;
            textRect.offsetMin = Vector2.zero;
            textRect.offsetMax = Vector2.zero;
            
            return btnObj;
        }
        
        private static GameObject CreateIndicator(Transform parent, string name, string text, Color color)
        {
            GameObject indicator = new GameObject(name);
            indicator.transform.SetParent(parent);
            RectTransform rect = indicator.AddComponent<RectTransform>();
            
            Image img = indicator.AddComponent<Image>();
            img.color = color;
            
            GameObject textObj = CreateText(indicator.transform, "Text", text, 12, TextAnchor.MiddleCenter);
            RectTransform textRect = textObj.GetComponent<RectTransform>();
            textRect.anchorMin = Vector2.zero;
            textRect.anchorMax = Vector2.one;
            textRect.offsetMin = Vector2.zero;
            textRect.offsetMax = Vector2.zero;
            textObj.GetComponent<Text>().color = Color.black;
            
            return indicator;
        }
    }
}
#endif
