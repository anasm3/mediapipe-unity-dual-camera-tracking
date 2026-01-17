using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;

namespace MediaPipeIntegration
{
    /// <summary>
    /// Camera Setup Wizard - Shows a UI popup at startup to let user select cameras.
    /// Displays live previews of all connected cameras so user can pick the right ones.
    /// </summary>
    public class CameraSetupWizard : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private DualCameraMediaPipeProvider dualCameraProvider;
        
        [Header("UI Settings")]
        [SerializeField] private bool showOnStart = false; // Set to false to avoid conflict with DualCameraProvider
        public bool ShowOnStart => showOnStart;
        [SerializeField] private int previewWidth = 320;
        [SerializeField] private int previewHeight = 240;
        
        [Header("Camera Init Settings")]
        [Tooltip("How long to wait for each camera to initialize (seconds)")]
        [SerializeField] private float cameraInitTimeout = 10f;
        [Tooltip("Request camera at higher resolution for better detection")]
        [SerializeField] private int cameraRequestWidth = 640;
        [SerializeField] private int cameraRequestHeight = 480;
        
        // State
        private bool _isWizardOpen = false;
        private List<WebCamTexture> _previewTextures = new List<WebCamTexture>();
        private List<bool> _cameraReady = new List<bool>();
        private List<string> _cameraStatus = new List<string>();
        private WebCamDevice[] _devices;
        private int _selectedCamera1 = 0;
        private int _selectedCamera2 = 1;
        private bool _setupComplete = false;
        private string _statusMessage = "";
        private Vector2 _scrollPosition;
        private bool _isInitializing = false;
        private int _camerasInitialized = 0;
        
        // Android-specific: only preview one camera at a time
        private int _previewingCameraIndex = -1;
        private bool _isAndroid = false;
        
        // Styles
        private GUIStyle _headerStyle;
        private GUIStyle _boxStyle;
        private GUIStyle _buttonStyle;
        private GUIStyle _selectedButtonStyle;
        private GUIStyle _statusStyle;
        private bool _stylesInitialized = false;
        
        // For showing camera frames even when texture size is not reported correctly
        private List<Texture2D> _frameCopies = new List<Texture2D>();
        
        // Touch scrolling for mobile
        private Vector2 _lastTouchPosition;
        private bool _isTouchScrolling = false;
        
        private void Start()
        {
            if (dualCameraProvider == null)
            {
                dualCameraProvider = FindObjectOfType<DualCameraMediaPipeProvider>();
            }
            
            // Open wizard if configured to show on start
            // Note: DualCameraMediaPipeProvider checks for this wizard and skips auto-init
            if (showOnStart)
            {
                OpenWizard();
            }
        }
        
        public void OpenWizard()
        {
            _isWizardOpen = true;
            _setupComplete = false;
            _devices = WebCamTexture.devices;
            
            // Clean up any existing previews
            StopAllPreviews();
            
            if (_devices.Length == 0)
            {
                _statusMessage = "ERROR: No cameras detected!\n\nPlease:\n1. Connect your cameras\n2. Make sure no other app is using them\n3. Click 'Refresh Cameras'";
                return;
            }
            
            _statusMessage = $"Found {_devices.Length} camera(s). Initializing previews...";
            
            // Auto-select if we have at least 2 cameras
            if (_devices.Length >= 2)
            {
                _selectedCamera1 = 0;
                _selectedCamera2 = 1;
            }
            else
            {
                _selectedCamera1 = 0;
                _selectedCamera2 = 0;
            }
            
            // Log detected cameras
            Debug.Log($"[CameraSetupWizard] Found {_devices.Length} cameras:");
            for (int i = 0; i < _devices.Length; i++)
            {
                Debug.Log($"  [{i}] {_devices[i].name}");
            }
            
            // Start preview for all cameras with coroutine for proper initialization
            StartCoroutine(InitializeAllCameras());
        }
        
        private IEnumerator InitializeAllCameras()
        {
            _isInitializing = true;
            _camerasInitialized = 0;
            
            StopAllPreviews();
            
            // Check if running on Android
            #if UNITY_ANDROID && !UNITY_EDITOR
            _isAndroid = true;
            #else
            _isAndroid = false;
            #endif
            
            // Initialize tracking lists
            _cameraReady.Clear();
            _cameraStatus.Clear();
            _frameCopies.Clear();
            
            for (int i = 0; i < _devices.Length; i++)
            {
                _cameraReady.Add(false);
                _cameraStatus.Add(_isAndroid ? "Tap 'Preview' to test" : "Initializing...");
                _frameCopies.Add(null);
                _previewTextures.Add(null); // Placeholder for Android
            }
            
            if (_isAndroid)
            {
                // On Android, only preview the first camera initially
                // User can switch between cameras using "Preview" buttons
                Debug.Log("[CameraSetupWizard] Android detected - using single-camera preview mode");
                _previewingCameraIndex = 0;
                yield return StartCoroutine(InitializeSingleCamera(0));
                
                _isInitializing = false;
                _statusMessage = $"Found {_devices.Length} camera(s).\nAndroid: Tap 'Preview' to test each camera.\nNote: Android only allows one camera at a time.";
            }
            else
            {
                // On Windows/Editor, preview all cameras simultaneously
                for (int i = 0; i < _devices.Length; i++)
                {
                    yield return StartCoroutine(InitializeCamera(i));
                }
                
                _isInitializing = false;
                
                int readyCount = 0;
                foreach (bool ready in _cameraReady)
                {
                    if (ready) readyCount++;
                }
                
                if (readyCount > 0)
                {
                    _statusMessage = $"Found {_devices.Length} camera(s). {readyCount} ready. Select which camera to use for each purpose.";
                }
                else
                {
                    _statusMessage = "WARNING: No cameras could be initialized!\n\nPossible causes:\n• Cameras in use by another app\n• Permission issues\n• Driver problems";
                }
            }
        }
        
        /// <summary>
        /// Initializes a single camera while stopping others (for Android).
        /// </summary>
        private IEnumerator InitializeSingleCamera(int index)
        {
            // Stop any currently playing camera
            for (int i = 0; i < _previewTextures.Count; i++)
            {
                if (_previewTextures[i] != null && _previewTextures[i].isPlaying)
                {
                    _previewTextures[i].Stop();
                    Destroy(_previewTextures[i]);
                    _previewTextures[i] = null;
                    _cameraReady[i] = false;
                    _cameraStatus[i] = "Tap 'Preview' to test";
                }
            }
            
            _previewingCameraIndex = index;
            yield return StartCoroutine(InitializeCamera(index));
        }
        
        private IEnumerator InitializeCamera(int index)
        {
            var device = _devices[index];
            _cameraStatus[index] = "Starting...";
            
            Debug.Log($"[CameraSetupWizard] Initializing camera {index}: {device.name}");
            
            WebCamTexture texture = null;
            bool initError = false;
            string errorMessage = "";
            
            // Try to create and start the camera (no yield here)
            try
            {
                texture = new WebCamTexture(device.name, cameraRequestWidth, cameraRequestHeight, 30);
                
                // Set at index (list should already be sized correctly)
                if (index < _previewTextures.Count)
                {
                    _previewTextures[index] = texture;
                }
                else
                {
                    // Fallback: expand list if needed
                    while (_previewTextures.Count <= index)
                    {
                        _previewTextures.Add(null);
                    }
                    _previewTextures[index] = texture;
                }
                
                texture.Play();
            }
            catch (System.Exception e)
            {
                initError = true;
                errorMessage = e.Message;
            }
            
            if (initError)
            {
                _cameraStatus[index] = $"Error: {errorMessage}";
                Debug.LogError($"[CameraSetupWizard] Camera {index} error: {errorMessage}");
                yield break;
            }
            
            // Wait for camera to initialize (yield is safe here, outside try-catch)
            float elapsed = 0f;
            bool ready = false;
            
            while (elapsed < cameraInitTimeout && !ready)
            {
                // Check if texture has valid dimensions or is updating
                if (texture != null && texture.width > 16 && texture.height > 16)
                {
                    ready = true;
                    Debug.Log($"[CameraSetupWizard] Camera {index} ready: {texture.width}x{texture.height}");
                }
                else if (texture != null && texture.didUpdateThisFrame)
                {
                    ready = true;
                    Debug.Log($"[CameraSetupWizard] Camera {index} updating (size: {texture.width}x{texture.height})");
                }
                
                _cameraStatus[index] = $"Waiting... ({elapsed:F1}s)";
                elapsed += 0.2f;
                yield return new WaitForSeconds(0.2f);
            }
            
            if (ready && texture != null)
            {
                _cameraReady[index] = true;
                _cameraStatus[index] = $"Ready ({texture.width}x{texture.height})";
                _camerasInitialized++;
                
                // Create a copy texture for display
                _frameCopies[index] = new Texture2D(
                    Mathf.Max(texture.width, previewWidth), 
                    Mathf.Max(texture.height, previewHeight), 
                    TextureFormat.RGBA32, false);
                
                Debug.Log($"[CameraSetupWizard] Camera {index} initialized successfully");
            }
            else
            {
                _cameraStatus[index] = "Timeout - Try refreshing";
                Debug.LogWarning($"[CameraSetupWizard] Camera {index} timed out after {cameraInitTimeout}s");
            }
        }
        
        private void StopAllPreviews()
        {
            foreach (var texture in _previewTextures)
            {
                if (texture != null)
                {
                    texture.Stop();
                    Destroy(texture);
                }
            }
            _previewTextures.Clear();
            
            foreach (var copy in _frameCopies)
            {
                if (copy != null)
                {
                    Destroy(copy);
                }
            }
            _frameCopies.Clear();
            
            _cameraReady.Clear();
            _cameraStatus.Clear();
        }
        
        private void Update()
        {
            // Update frame copies for cameras that are playing
            for (int i = 0; i < _previewTextures.Count; i++)
            {
                var texture = _previewTextures[i];
                if (texture != null && texture.isPlaying && i < _frameCopies.Count && _frameCopies[i] != null)
                {
                    try
                    {
                        if (texture.didUpdateThisFrame && texture.width > 16)
                        {
                            // Resize copy texture if needed
                            if (_frameCopies[i].width != texture.width || _frameCopies[i].height != texture.height)
                            {
                                Destroy(_frameCopies[i]);
                                _frameCopies[i] = new Texture2D(texture.width, texture.height, TextureFormat.RGBA32, false);
                            }
                            
                            // Copy current frame
                            _frameCopies[i].SetPixels32(texture.GetPixels32());
                            _frameCopies[i].Apply();
                        }
                    }
                    catch { }
                }
            }
        }
        
        private void InitStyles()
        {
            if (_stylesInitialized) return;
            
            _headerStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 24,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter
            };
            
            _boxStyle = new GUIStyle(GUI.skin.box)
            {
                padding = new RectOffset(10, 10, 10, 10)
            };
            
            _buttonStyle = new GUIStyle(GUI.skin.button)
            {
                fontSize = 14,
                padding = new RectOffset(10, 10, 8, 8)
            };
            
            _selectedButtonStyle = new GUIStyle(_buttonStyle)
            {
                fontStyle = FontStyle.Bold
            };
            
            _statusStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 12,
                fontStyle = FontStyle.Italic,
                alignment = TextAnchor.MiddleCenter
            };
            
            _stylesInitialized = true;
        }
        
        /// <summary>
        /// Handles touch-based scrolling for mobile devices.
        /// IMGUI's built-in scroll doesn't handle touch well on Android.
        /// </summary>
        private void HandleTouchScroll()
        {
            if (Input.touchCount > 0)
            {
                Touch touch = Input.GetTouch(0);
                
                switch (touch.phase)
                {
                    case TouchPhase.Began:
                        _lastTouchPosition = touch.position;
                        _isTouchScrolling = true;
                        break;
                        
                    case TouchPhase.Moved:
                        if (_isTouchScrolling)
                        {
                            Vector2 delta = touch.position - _lastTouchPosition;
                            // Scroll in opposite direction of drag (natural scrolling)
                            _scrollPosition.y -= delta.y;
                            _lastTouchPosition = touch.position;
                        }
                        break;
                        
                    case TouchPhase.Ended:
                    case TouchPhase.Canceled:
                        _isTouchScrolling = false;
                        break;
                }
            }
        }
        
        /// <summary>
        /// Draws a "Camera Selection" button in the bottom-left when wizard is closed.
        /// On Android, also draws a "Switch Camera" button to toggle between hand/face cameras.
        /// </summary>
        private void DrawCameraSelectionButton()
        {
            // Button style
            GUIStyle buttonStyle = new GUIStyle(GUI.skin.button)
            {
                fontSize = 14,
                fontStyle = FontStyle.Bold,
                padding = new RectOffset(15, 15, 10, 10)
            };
            
            // Position in bottom-left corner
            float buttonWidth = 160;
            float buttonHeight = 40;
            float margin = 20;
            float spacing = 10;
            
            // Camera Selection button (bottom)
            Rect selectionRect = new Rect(margin, Screen.height - buttonHeight - margin, buttonWidth, buttonHeight);
            
            #if UNITY_ANDROID && !UNITY_EDITOR
            // On Android, show "Switch Camera" button ABOVE the selection button
            Rect switchRect = new Rect(margin, Screen.height - (buttonHeight * 2) - margin - spacing, buttonWidth, buttonHeight);
            
            // Get current camera mode from provider
            string switchLabel = "Switch Camera";
            if (dualCameraProvider != null)
            {
                bool isUsingHandCamera = dualCameraProvider.IsUsingCamera1;
                switchLabel = isUsingHandCamera ? "► Face Cam" : "► Hand Cam";
            }
            
            GUI.color = new Color(0.8f, 0.5f, 1f);  // Purple tint
            if (GUI.Button(switchRect, switchLabel, buttonStyle))
            {
                if (dualCameraProvider != null)
                {
                    dualCameraProvider.SwitchActiveCamera();
                }
            }
            #endif
            
            // Draw Camera Selection button
            GUI.color = new Color(0.2f, 0.6f, 1f);  // Blue tint
            if (GUI.Button(selectionRect, "Camera Selection", buttonStyle))
            {
                // Reload current scene to restart camera selection
                SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
            }
            GUI.color = Color.white;
        }
        
        private void OnGUI()
        {
            // Always show Camera Selection button when wizard is closed
            if (!_isWizardOpen && _setupComplete)
            {
                DrawCameraSelectionButton();
                return;
            }
            
            if (!_isWizardOpen) return;
            
            // Handle touch scrolling on mobile
            HandleTouchScroll();
            
            InitStyles();
            
            // Semi-transparent background
            GUI.color = new Color(0, 0, 0, 0.85f);
            GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), Texture2D.whiteTexture);
            GUI.color = Color.white;
            
            // Calculate window size
            float windowWidth = Mathf.Min(950, Screen.width - 40);
            float windowHeight = Mathf.Min(750, Screen.height - 40);
            float windowX = (Screen.width - windowWidth) / 2;
            float windowY = (Screen.height - windowHeight) / 2;
            
            GUILayout.BeginArea(new Rect(windowX, windowY, windowWidth, windowHeight));
            
            // Background box
            GUI.Box(new Rect(0, 0, windowWidth, windowHeight), "", _boxStyle);
            
            GUILayout.BeginVertical();
            GUILayout.Space(15);
            
            // Title
            GUILayout.Label("Camera Setup Wizard", _headerStyle);
            GUILayout.Space(10);
            
            // Status message
            GUILayout.BeginHorizontal();
            GUILayout.FlexibleSpace();
            GUILayout.Label(_statusMessage, new GUIStyle(GUI.skin.label) { 
                fontSize = 14, 
                wordWrap = true,
                alignment = TextAnchor.MiddleCenter
            }, GUILayout.MaxWidth(windowWidth - 40));
            GUILayout.FlexibleSpace();
            GUILayout.EndHorizontal();
            
            // Show initialization progress
            if (_isInitializing)
            {
                GUILayout.Space(5);
                GUILayout.BeginHorizontal();
                GUILayout.FlexibleSpace();
                GUILayout.Label($"Initializing cameras... ({_camerasInitialized}/{_devices?.Length ?? 0})", _statusStyle);
                GUILayout.FlexibleSpace();
                GUILayout.EndHorizontal();
            }
            
            GUILayout.Space(15);
            
            // Camera previews with scroll (reserve space for summary + buttons at bottom)
            _scrollPosition = GUILayout.BeginScrollView(_scrollPosition, GUILayout.Height(windowHeight - 300));
            
            if (_devices != null && _devices.Length > 0)
            {
                for (int i = 0; i < _devices.Length; i++)
                {
                    DrawCameraOption(i);
                    GUILayout.Space(10);
                }
            }
            
            GUILayout.EndScrollView();
            
            GUILayout.FlexibleSpace();
            
            // Summary
            GUILayout.BeginHorizontal();
            GUILayout.FlexibleSpace();
            
            if (_devices != null && _devices.Length > 0)
            {
                string cam1Name = _devices.Length > _selectedCamera1 ? _devices[_selectedCamera1].name : "None";
                string cam2Name = _devices.Length > _selectedCamera2 ? _devices[_selectedCamera2].name : "None";
                
                // Truncate long names
                if (cam1Name.Length > 30) cam1Name = cam1Name.Substring(0, 27) + "...";
                if (cam2Name.Length > 30) cam2Name = cam2Name.Substring(0, 27) + "...";
                
                GUILayout.BeginVertical(_boxStyle);
                GUILayout.Label("Selected Configuration:", new GUIStyle(GUI.skin.label) { fontStyle = FontStyle.Bold });
                GUILayout.Label($"Camera 1 (Hands): [{_selectedCamera1}] {cam1Name}");
                GUILayout.Label($"Camera 2 (Face):  [{_selectedCamera2}] {cam2Name}");
                
                if (_selectedCamera1 == _selectedCamera2)
                {
                    GUI.color = Color.yellow;
                    GUILayout.Label("Note: Same camera for both = single camera mode");
                    GUI.color = Color.white;
                }
                GUILayout.EndVertical();
            }
            
            GUILayout.FlexibleSpace();
            GUILayout.EndHorizontal();
            
            GUILayout.Space(15);
            
            // Buttons
            GUILayout.BeginHorizontal();
            GUILayout.FlexibleSpace();
            
            GUI.enabled = !_isInitializing;
            if (GUILayout.Button("Refresh Cameras", _buttonStyle, GUILayout.Width(150), GUILayout.Height(40)))
            {
                OpenWizard();
            }
            
            GUILayout.Space(20);
            
            GUI.enabled = !_isInitializing && _devices != null && _devices.Length > 0 && _camerasInitialized > 0;
            GUI.color = new Color(0.3f, 0.8f, 0.3f);
            if (GUILayout.Button("Start Tracking", _buttonStyle, GUILayout.Width(150), GUILayout.Height(40)))
            {
                ApplySetup();
            }
            GUI.color = Color.white;
            GUI.enabled = true;
            
            GUILayout.FlexibleSpace();
            GUILayout.EndHorizontal();
            
            GUILayout.Space(15);
            GUILayout.EndVertical();
            GUILayout.EndArea();
        }
        
        private void DrawCameraOption(int index)
        {
            var device = _devices[index];
            bool isCam1Selected = _selectedCamera1 == index;
            bool isCam2Selected = _selectedCamera2 == index;
            bool isReady = index < _cameraReady.Count && _cameraReady[index];
            string status = index < _cameraStatus.Count ? _cameraStatus[index] : "Unknown";
            
            // Highlight selected cameras
            if (isCam1Selected || isCam2Selected)
            {
                GUI.color = new Color(0.2f, 0.3f, 0.4f, 1f);
            }
            
            GUILayout.BeginHorizontal(_boxStyle);
            GUI.color = Color.white;
            
            // Camera preview
            GUILayout.BeginVertical(GUILayout.Width(previewWidth));
            
            // Try to show preview
            bool showedPreview = false;
            
            // First try the frame copy
            if (index < _frameCopies.Count && _frameCopies[index] != null)
            {
                GUILayout.Box(_frameCopies[index], GUILayout.Width(previewWidth), GUILayout.Height(previewHeight));
                showedPreview = true;
            }
            // Then try direct texture
            else if (index < _previewTextures.Count && _previewTextures[index] != null)
            {
                var texture = _previewTextures[index];
                if (texture.isPlaying && texture.width > 16)
                {
                    GUILayout.Box(texture, GUILayout.Width(previewWidth), GUILayout.Height(previewHeight));
                    showedPreview = true;
                }
            }
            
            // Show status if no preview
            if (!showedPreview)
            {
                GUI.color = isReady ? Color.green : Color.gray;
                GUILayout.Box(status, GUILayout.Width(previewWidth), GUILayout.Height(previewHeight));
                GUI.color = Color.white;
            }
            
            GUILayout.EndVertical();
            
            GUILayout.Space(15);
            
            // Camera info and selection buttons
            GUILayout.BeginVertical();
            GUILayout.Space(10);
            
            // Camera name header
            GUILayout.Label($"Camera [{index}]", new GUIStyle(GUI.skin.label) { fontSize = 16, fontStyle = FontStyle.Bold });
            
            // Device name (truncated if too long)
            string displayName = device.name;
            if (displayName.Length > 40) displayName = displayName.Substring(0, 37) + "...";
            GUILayout.Label(displayName);
            
            // Status
            GUI.color = isReady ? Color.green : Color.yellow;
            GUILayout.Label($"Status: {status}", _statusStyle);
            GUI.color = Color.white;
            
            GUILayout.Space(10);
            
            // On Android, show a "Preview" button to switch which camera is being previewed
            if (_isAndroid)
            {
                bool isPreviewing = (_previewingCameraIndex == index);
                GUI.enabled = !_isInitializing;
                GUI.color = isPreviewing ? Color.green : Color.white;
                string previewLabel = isPreviewing ? "● Previewing" : "Preview";
                if (GUILayout.Button(previewLabel, _buttonStyle, GUILayout.Height(30)))
                {
                    if (!isPreviewing)
                    {
                        StartCoroutine(InitializeSingleCamera(index));
                    }
                }
                GUI.color = Color.white;
                GUI.enabled = true;
                GUILayout.Space(5);
            }
            
            // Camera 1 button (Hands)
            GUI.enabled = isReady;
            GUI.color = isCam1Selected ? Color.cyan : Color.white;
            string cam1Label = isCam1Selected ? "[ HANDS - Selected ]" : "Set as HANDS Camera";
            if (GUILayout.Button(cam1Label, isCam1Selected ? _selectedButtonStyle : _buttonStyle, GUILayout.Height(35)))
            {
                _selectedCamera1 = index;
            }
            GUI.color = Color.white;
            
            GUILayout.Space(5);
            
            // Camera 2 button (Face)
            GUI.color = isCam2Selected ? Color.magenta : Color.white;
            string cam2Label = isCam2Selected ? "[ FACE - Selected ]" : "Set as FACE Camera";
            if (GUILayout.Button(cam2Label, isCam2Selected ? _selectedButtonStyle : _buttonStyle, GUILayout.Height(35)))
            {
                _selectedCamera2 = index;
            }
            GUI.color = Color.white;
            GUI.enabled = true;
            
            GUILayout.EndVertical();
            GUILayout.EndHorizontal();
        }
        
        private void ApplySetup()
        {
            StopAllPreviews();
            
            if (dualCameraProvider != null)
            {
                // Update the provider settings via reflection
                var providerType = dualCameraProvider.GetType();
                
                var cam1Field = providerType.GetField("camera1Index", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                var cam2Field = providerType.GetField("camera2Index", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                
                if (cam1Field != null) cam1Field.SetValue(dualCameraProvider, _selectedCamera1);
                if (cam2Field != null) cam2Field.SetValue(dualCameraProvider, _selectedCamera2);
                
                // Enable and initialize the provider
                dualCameraProvider.enabled = true;
                
                // Small delay before initializing to ensure cameras are released
                StartCoroutine(DelayedInitialize());
            }
            else
            {
                Debug.LogError("[CameraSetupWizard] No DualCameraMediaPipeProvider reference!");
                _setupComplete = true;
                _isWizardOpen = false;
            }
        }
        
        private IEnumerator DelayedInitialize()
        {
            yield return new WaitForSeconds(0.5f);
            
            dualCameraProvider.Initialize();
            Debug.Log($"[CameraSetupWizard] Applied setup: Camera1={_selectedCamera1}, Camera2={_selectedCamera2}");
            
            _setupComplete = true;
            _isWizardOpen = false;
        }
        
        private void OnDestroy()
        {
            StopAllPreviews();
        }
        
        /// <summary>
        /// Call this to reopen the wizard at any time.
        /// </summary>
        public void ReopenWizard()
        {
            if (dualCameraProvider != null)
            {
                dualCameraProvider.Shutdown();
                dualCameraProvider.enabled = false;
            }
            
            OpenWizard();
        }
        
        /// <summary>
        /// Check if setup is complete
        /// </summary>
        public bool IsSetupComplete => _setupComplete;
    }
}
