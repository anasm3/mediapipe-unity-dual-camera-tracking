using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

#if UNITY_ANDROID
using UnityEngine.Android;
#endif

// MediaPipe namespaces from homuler plugin
#if MEDIAPIPE_UNITY_PLUGIN
using Mediapipe;
using Mediapipe.Tasks.Core;
using Mediapipe.Tasks.Vision.Core;
using Mediapipe.Tasks.Vision.HandLandmarker;
using Mediapipe.Tasks.Vision.FaceLandmarker;
using Mediapipe.Unity.Experimental;
#endif

namespace MediaPipeIntegration
{
    /// <summary>
    /// Dual-camera MediaPipe tracking provider for Windows.
    /// 
    /// Camera 1: Angled downward - dedicated hand tracking
    /// Camera 2: Upper body - face tracking + supplementary hands
    /// 
    /// Both cameras process simultaneously and results are merged.
    /// </summary>
    public class DualCameraMediaPipeProvider : MonoBehaviour
    {
        [Header("Camera 1 - Hand Tracking (Downward)")]
        [SerializeField] private int camera1Index = 0;
        [SerializeField] private bool camera1Enabled = true;
        [SerializeField] private int camera1Width = 640;
        [SerializeField] private int camera1Height = 480;
        
        [Header("Camera 2 - Face + Hands (Upper Body)")]
        [SerializeField] private int camera2Index = 1;
        [SerializeField] private bool camera2Enabled = true;
        [SerializeField] private int camera2Width = 640;
        [SerializeField] private int camera2Height = 480;
        
        [Header("Tracking Options")]
        [SerializeField] private int maxHandsPerCamera = 2;
        [SerializeField] private int maxFaces = 1;
        
        [Header("Confidence Thresholds")]
        [Range(0.1f, 1f)]
        [SerializeField] private float minDetectionConfidence = 0.5f;
        [Range(0.1f, 1f)]
        [SerializeField] private float minTrackingConfidence = 0.5f;
        
        [Header("Performance")]
        [Tooltip("Use GPU acceleration on Android (2-3x faster, but requires OpenGL ES 3.1+)")]
        [SerializeField] private bool useGpuOnAndroid = true;
        [Tooltip("Fallback to CPU if GPU initialization fails")]
        [SerializeField] private bool fallbackToCpuOnError = true;
        
        [Header("Debug Preview")]
        [SerializeField] private bool showCameraPreview = false;
        [SerializeField] private RawImage camera1PreviewImage;
        [SerializeField] private RawImage camera2PreviewImage;
        [SerializeField] private bool logTrackingData = false;
        [Tooltip("Enable detailed diagnostics to help debug tracking issues")]
        [SerializeField] private bool enableDiagnostics = true;
        
        [Header("Visualization Settings")]
        [Tooltip("Flip hand visualization horizontally (mirror mode)")]
        [SerializeField] private bool flipHandsHorizontal = true;
        [Tooltip("Flip hand visualization vertically")]
        [SerializeField] private bool flipHandsVertical = false;
        [Tooltip("Flip face visualization horizontally (mirror mode)")]
        [SerializeField] private bool flipFaceHorizontal = true;
        [Tooltip("Reference to HandVisualizer (auto-found if not set)")]
        [SerializeField] private HandVisualizer handVisualizer;
        [Tooltip("Reference to PhysicsHandVisualizer (auto-found if not set)")]
        [SerializeField] private PhysicsHandVisualizer physicsHandVisualizer;
        [Tooltip("Reference to FaceGazeVisualizer (auto-found if not set)")]
        [SerializeField] private FaceGazeVisualizer faceVisualizer;
        
        // Events
        public event Action<DualCameraTrackingPacket> OnTrackingDataReceived;
        
        // Public properties
        public bool IsInitialized => _isInitialized;
        public bool IsCamera1Active => _camera1Texture != null && _camera1Texture.isPlaying;
        public bool IsCamera2Active => _camera2Texture != null && _camera2Texture.isPlaying;
        public int FramesProcessed => _framesProcessed;
        public float CurrentFPS => _currentFPS;
        
        // Android: which camera is currently active (since only one can be used at a time)
        public bool IsUsingCamera1 => _isUsingCamera1;
        private bool _isUsingCamera1 = true;
        
        /// <summary>
        /// Set camera indices before initialization.
        /// Call this from CameraSetupPanel before calling Initialize().
        /// </summary>
        public void SetCameraIndices(int camera1Idx, int camera2Idx)
        {
            camera1Index = camera1Idx;
            camera2Index = camera2Idx;
            Debug.Log($"[DualCameraProvider] Camera indices set: Camera1={camera1Idx}, Camera2={camera2Idx}");
        }
        
        /// <summary>
        /// Switches between Camera 1 (Hands) and Camera 2 (Face) on Android.
        /// Only one camera can be active at a time on Android.
        /// </summary>
        public void SwitchActiveCamera()
        {
            #if UNITY_ANDROID && !UNITY_EDITOR
            _isUsingCamera1 = !_isUsingCamera1;
            Debug.Log($"[DualCameraProvider] Switched to Camera {(_isUsingCamera1 ? "1 (Hands)" : "2 (Face)")}");
            
            // Stop current camera and start the other one
            StartCoroutine(SwitchCameraCoroutine());
            #else
            Debug.Log("[DualCameraProvider] SwitchActiveCamera only works on Android");
            #endif
        }
        
        #if UNITY_ANDROID
        private IEnumerator SwitchCameraCoroutine()
        {
            // Stop both cameras first
            if (_camera1Texture != null && _camera1Texture.isPlaying)
                _camera1Texture.Stop();
            if (_camera2Texture != null && _camera2Texture.isPlaying)
                _camera2Texture.Stop();
            
            yield return null;  // Wait a frame
            
            // Start the selected camera
            WebCamDevice[] devices = WebCamTexture.devices;
            if (_isUsingCamera1)
            {
                if (camera1Index < devices.Length)
                {
                    if (_camera1Texture == null)
                        _camera1Texture = new WebCamTexture(devices[camera1Index].name, camera1Width, camera1Height);
                    _camera1Texture.Play();
                    Debug.Log($"[DualCameraProvider] Started Hand camera: {devices[camera1Index].name}");
                }
            }
            else
            {
                if (camera2Index < devices.Length)
                {
                    if (_camera2Texture == null)
                        _camera2Texture = new WebCamTexture(devices[camera2Index].name, camera2Width, camera2Height);
                    _camera2Texture.Play();
                    Debug.Log($"[DualCameraProvider] Started Face camera: {devices[camera2Index].name}");
                }
            }
            
            yield return new WaitForSeconds(0.5f);  // Wait for camera to initialize
            _texturesReady = true;
        }
        #endif
        
        // Internal state
        private bool _isInitialized = false;
        private bool _texturesReady = false;
        private int _framesProcessed = 0;
        private float _startTime;
        private float _currentFPS;
        private float _fpsUpdateTime;
        private int _fpsFrameCount;
        
        // Camera 1 (Hands)
        private WebCamTexture _camera1Texture;
        private string _camera1Name = "";
        
        // Camera 2 (Face + Hands)
        private WebCamTexture _camera2Texture;
        private string _camera2Name = "";
        
#if MEDIAPIPE_UNITY_PLUGIN
        // TextureFramePools for proper MediaPipe image handling (matches official samples)
        private TextureFramePool _camera1FramePool;
        private TextureFramePool _camera2FramePool;
#endif
        
#if MEDIAPIPE_UNITY_PLUGIN
        // MediaPipe Tasks - Camera 1 (hands only)
        private HandLandmarker _handLandmarker1;
        private HandLandmarkerResult _handResult1;
        
        // MediaPipe Tasks - Camera 2 (face only)
        private FaceLandmarker _faceLandmarker;
        private FaceLandmarkerResult _faceResult;
#endif
        
        #region Initialization
        
        private void Start()
        {
            // Find and apply visualization settings
            ApplyVisualizationSettings();
            
            // Check if CameraSetupWizard (IMGUI version) wants to show first
            var wizard = GetComponent<CameraSetupWizard>();
            if (wizard == null)
                wizard = FindObjectOfType<CameraSetupWizard>();
            
            if (wizard != null && wizard.enabled && wizard.ShowOnStart)
            {
                Debug.Log("[DualCameraProvider] Waiting for CameraSetupWizard to complete...");
                return;
            }
            
            // Check if CameraSetupPanel (UI version) wants to show first
            var panel = GetComponent<CameraSetupPanel>();
            if (panel == null)
                panel = FindObjectOfType<CameraSetupPanel>();
            
            if (panel != null && panel.enabled && panel.ShowOnStart)
            {
                Debug.Log("[DualCameraProvider] Waiting for CameraSetupPanel to complete...");
                return;
            }
            
            Initialize();
        }
        
        /// <summary>
        /// Find and apply visualization flip settings to the visualizers.
        /// </summary>
        private void ApplyVisualizationSettings()
        {
            // Find visualizers if not assigned
            if (handVisualizer == null)
                handVisualizer = FindObjectOfType<HandVisualizer>();
            if (physicsHandVisualizer == null)
                physicsHandVisualizer = FindObjectOfType<PhysicsHandVisualizer>();
            if (faceVisualizer == null)
                faceVisualizer = FindObjectOfType<FaceGazeVisualizer>();
            
            // Apply settings to HandVisualizer
            if (handVisualizer != null)
            {
                handVisualizer.FlipHorizontal = flipHandsHorizontal;
                handVisualizer.FlipVertical = flipHandsVertical;
            }
            
            // Apply settings to PhysicsHandVisualizer
            if (physicsHandVisualizer != null)
            {
                physicsHandVisualizer.FlipHorizontal = flipHandsHorizontal;
                physicsHandVisualizer.FlipVertical = flipHandsVertical;
            }
            
            // Log if no hand visualizers found
            if (handVisualizer == null && physicsHandVisualizer == null)
            {
                if (enableDiagnostics && Time.frameCount % 300 == 0)
                {
                    Debug.LogWarning("[DualCameraProvider] No hand visualizer found!");
                }
            }
            
            // Apply settings to FaceGazeVisualizer
            if (faceVisualizer != null)
            {
                faceVisualizer.FlipHorizontal = flipFaceHorizontal;
            }
            else if (enableDiagnostics && Time.frameCount % 300 == 0)
            {
                Debug.LogWarning("[DualCameraProvider] FaceGazeVisualizer not found!");
            }
        }
        
        public void Initialize()
        {
            if (_isInitialized)
            {
                Debug.LogWarning("[DualCameraProvider] Already initialized");
                return;
            }
            
#if !MEDIAPIPE_UNITY_PLUGIN
            Debug.LogError("[DualCameraProvider] MediaPipe Unity Plugin not found!\n" +
                "Add 'MEDIAPIPE_UNITY_PLUGIN' to Scripting Define Symbols");
            return;
#else
            // On Android, request camera permission first
#if UNITY_ANDROID && !UNITY_EDITOR
            if (!Permission.HasUserAuthorizedPermission(Permission.Camera))
            {
                Debug.Log("[DualCameraProvider] Requesting camera permission...");
                Permission.RequestUserPermission(Permission.Camera);
                StartCoroutine(WaitForCameraPermission());
                return;
            }
#endif
            InitializeWithPermission();
#endif
        }
        
#if MEDIAPIPE_UNITY_PLUGIN
#if UNITY_ANDROID && !UNITY_EDITOR
        private IEnumerator WaitForCameraPermission()
        {
            // Wait for user to respond to permission dialog
            float timeout = 30f;
            float elapsed = 0f;
            
            while (!Permission.HasUserAuthorizedPermission(Permission.Camera) && elapsed < timeout)
            {
                yield return new WaitForSeconds(0.5f);
                elapsed += 0.5f;
            }
            
            if (Permission.HasUserAuthorizedPermission(Permission.Camera))
            {
                Debug.Log("[DualCameraProvider] Camera permission granted!");
                InitializeWithPermission();
            }
            else
            {
                Debug.LogError("[DualCameraProvider] Camera permission DENIED! Cannot proceed.");
            }
        }
#endif

        private void InitializeWithPermission()
        {
            try
            {
                _startTime = Time.time;
                _fpsUpdateTime = Time.time;
                
                Debug.Log("[DualCameraProvider] Initializing dual-camera setup...");
                
                // List available cameras
                ListAvailableCameras();
                
                // Initialize cameras
                InitializeCameras();
                
                // Wait for cameras then init MediaPipe
                StartCoroutine(InitializeAfterCamerasReady());
            }
            catch (Exception e)
            {
                Debug.LogError($"[DualCameraProvider] Init failed: {e.Message}\n{e.StackTrace}");
            }
        }
#endif
        
        private void ListAvailableCameras()
        {
            WebCamDevice[] devices = WebCamTexture.devices;
            Debug.Log($"[DualCameraProvider] Found {devices.Length} camera(s):");
            
            for (int i = 0; i < devices.Length; i++)
            {
                Debug.Log($"  [{i}] {devices[i].name}");
            }
            
            if (devices.Length < 2)
            {
                Debug.LogWarning("[DualCameraProvider] Less than 2 cameras found! Some features may not work.");
            }
        }
        
        private void InitializeCameras()
        {
            WebCamDevice[] devices = WebCamTexture.devices;
            
            // Initialize Camera 1 (Hand tracking)
            if (camera1Enabled && camera1Index < devices.Length)
            {
                _camera1Name = devices[camera1Index].name;
                _camera1Texture = new WebCamTexture(_camera1Name, camera1Width, camera1Height, 30);
                _camera1Texture.Play();
                Debug.Log($"[DualCameraProvider] Camera 1 (Hands): {_camera1Name}");
            }
            else if (camera1Enabled)
            {
                Debug.LogWarning($"[DualCameraProvider] Camera 1 index {camera1Index} not available");
            }
            
            // Initialize Camera 2 (Face + Hands)
            if (camera2Enabled && camera2Index < devices.Length)
            {
                _camera2Name = devices[camera2Index].name;
                _camera2Texture = new WebCamTexture(_camera2Name, camera2Width, camera2Height, 30);
                _camera2Texture.Play();
                Debug.Log($"[DualCameraProvider] Camera 2 (Face): {_camera2Name}");
            }
            else if (camera2Enabled)
            {
                Debug.LogWarning($"[DualCameraProvider] Camera 2 index {camera2Index} not available");
            }
        }
        
        private IEnumerator InitializeAfterCamerasReady()
        {
            // Wait for cameras to be ready
            float timeout = 5f;
            float elapsed = 0f;
            
            bool cam1Ready = !camera1Enabled || _camera1Texture == null;
            bool cam2Ready = !camera2Enabled || _camera2Texture == null;
            
            while ((!cam1Ready || !cam2Ready) && elapsed < timeout)
            {
                if (_camera1Texture != null && _camera1Texture.width > 100)
                    cam1Ready = true;
                if (_camera2Texture != null && _camera2Texture.width > 100)
                    cam2Ready = true;
                    
                elapsed += Time.deltaTime;
                yield return null;
            }
            
            // Create textures
            if (_camera1Texture != null && _camera1Texture.width > 100)
            {
#if MEDIAPIPE_UNITY_PLUGIN
                _camera1FramePool = new TextureFramePool(_camera1Texture.width, _camera1Texture.height, TextureFormat.RGBA32, 10);
#endif
                Debug.Log($"[DualCameraProvider] Camera 1 ready: {_camera1Texture.width}x{_camera1Texture.height}");
                
                if (showCameraPreview && camera1PreviewImage != null)
                {
                    camera1PreviewImage.texture = _camera1Texture;
                    camera1PreviewImage.gameObject.SetActive(true);
                }
            }
            
            if (_camera2Texture != null && _camera2Texture.width > 100)
            {
#if MEDIAPIPE_UNITY_PLUGIN
                _camera2FramePool = new TextureFramePool(_camera2Texture.width, _camera2Texture.height, TextureFormat.RGBA32, 10);
#endif
                Debug.Log($"[DualCameraProvider] Camera 2 ready: {_camera2Texture.width}x{_camera2Texture.height}");
                
                if (showCameraPreview && camera2PreviewImage != null)
                {
                    camera2PreviewImage.texture = _camera2Texture;
                    camera2PreviewImage.gameObject.SetActive(true);
                }
            }
            
            _texturesReady = true;
            
#if MEDIAPIPE_UNITY_PLUGIN
            // Initialize MediaPipe tasks
            yield return StartCoroutine(InitializeMediaPipeTasks());
#endif
        }
        
#if MEDIAPIPE_UNITY_PLUGIN
        private IEnumerator InitializeMediaPipeTasks()
        {
            string handModelName = "hand_landmarker.task";
            string faceModelName = "face_landmarker.task";
            
            // On Android, files need to be extracted from APK to persistent storage
#if UNITY_ANDROID && !UNITY_EDITOR
            string handModelPath = System.IO.Path.Combine(Application.persistentDataPath, handModelName);
            string faceModelPath = System.IO.Path.Combine(Application.persistentDataPath, faceModelName);
            
            // Extract models from APK if they don't exist in persistent storage
            if (!System.IO.File.Exists(handModelPath))
            {
                Debug.Log($"[DualCameraProvider] Extracting {handModelName} from APK...");
                yield return ExtractModelFromAPK(handModelName, handModelPath);
            }
            if (!System.IO.File.Exists(faceModelPath))
            {
                Debug.Log($"[DualCameraProvider] Extracting {faceModelName} from APK...");
                yield return ExtractModelFromAPK(faceModelName, faceModelPath);
            }
#else
            string handModelPath = System.IO.Path.Combine(Application.streamingAssetsPath, handModelName);
            string faceModelPath = System.IO.Path.Combine(Application.streamingAssetsPath, faceModelName);
#endif
            
            // Determine delegate based on platform
            var selectedDelegate = GetPreferredDelegate();
            Debug.Log($"[DualCameraProvider] Using delegate: {selectedDelegate}");
            
            // Verify model files exist
            if (enableDiagnostics)
            {
                Debug.Log($"[DualCameraProvider] Checking model files...");
                Debug.Log($"  Hand model: {handModelPath}");
                Debug.Log($"  Face model: {faceModelPath}");
                
                bool handModelExists = System.IO.File.Exists(handModelPath);
                bool faceModelExists = System.IO.File.Exists(faceModelPath);
                
                Debug.Log($"  Hand model exists: {handModelExists}");
                Debug.Log($"  Face model exists: {faceModelExists}");
                
                if (!handModelExists)
                {
                    Debug.LogError("[DualCameraProvider] CRITICAL: hand_landmarker.task NOT FOUND!\n" +
                        "Download from: https://storage.googleapis.com/mediapipe-models/hand_landmarker/hand_landmarker/float16/1/hand_landmarker.task\n" +
                        "Place in: Assets/StreamingAssets/");
                }
                
                if (!faceModelExists)
                {
                    Debug.LogError("[DualCameraProvider] CRITICAL: face_landmarker.task NOT FOUND!\n" +
                        "Download from: https://storage.googleapis.com/mediapipe-models/face_landmarker/face_landmarker/float16/1/face_landmarker.task\n" +
                        "Place in: Assets/StreamingAssets/");
                }
            }
            
            // Initialize Hand Landmarker for Camera 1
            if (camera1Enabled && _camera1Texture != null)
            {
                try
                {
                    var baseOptions = new BaseOptions(
                        delegateCase: selectedDelegate,
                        modelAssetPath: handModelPath
                    );
                    
                    var options = new HandLandmarkerOptions(
                        baseOptions: baseOptions,
                        runningMode: RunningMode.VIDEO,
                        numHands: maxHandsPerCamera,
                        minHandDetectionConfidence: minDetectionConfidence,
                        minHandPresenceConfidence: minDetectionConfidence,
                        minTrackingConfidence: minTrackingConfidence
                    );
                    
                    _handLandmarker1 = HandLandmarker.CreateFromOptions(options);
                    _handResult1 = new HandLandmarkerResult();
                    Debug.Log("[DualCameraProvider] Camera 1 hand landmarker initialized");
                }
                catch (Exception e)
                {
                    Debug.LogError($"[DualCameraProvider] Camera 1 hand init failed: {e.Message}");
                }
            }
            
            
            yield return null;
            
            // Initialize Face Landmarker for Camera 2
            if (camera2Enabled && _camera2Texture != null)
            {
                try
                {
                    var baseOptions = new BaseOptions(
                        delegateCase: selectedDelegate,
                        modelAssetPath: faceModelPath
                    );
                    
                    var options = new FaceLandmarkerOptions(
                        baseOptions: baseOptions,
                        runningMode: RunningMode.VIDEO,
                        numFaces: maxFaces,
                        minFaceDetectionConfidence: minDetectionConfidence,
                        minFacePresenceConfidence: minDetectionConfidence,
                        minTrackingConfidence: minTrackingConfidence,
                        outputFaceBlendshapes: false,
                        outputFaceTransformationMatrixes: false
                    );
                    
                    _faceLandmarker = FaceLandmarker.CreateFromOptions(options);
                    _faceResult = new FaceLandmarkerResult();
                    Debug.Log("[DualCameraProvider] Camera 2 face landmarker initialized");
                }
                catch (Exception e)
                {
                    Debug.LogError($"[DualCameraProvider] Camera 2 face init failed: {e.Message}");
                }
            }
            
            _isInitialized = true;
            Debug.Log("[DualCameraProvider] Initialization complete!");
        }
#endif
        
        #endregion
        
        #region Frame Processing
        
        private void Update()
        {
            // Sync visualization settings in real-time
            ApplyVisualizationSettings();
            
            if (!_isInitialized || !_texturesReady)
                return;
            
            ProcessFrames();
            UpdateFPS();
        }
        
        private void ProcessFrames()
        {
#if MEDIAPIPE_UNITY_PLUGIN
            // Skip every other frame to give MediaPipe time to process
            if (_framesProcessed % 2 != 0)
            {
                _framesProcessed++;
                return;
            }
            
            try
            {
                long timestampMs = (long)((Time.time - _startTime) * 1000);
                
                // Results containers
                List<HandData> camera1Hands = new List<HandData>();
                FaceData faceData = null;
                
                // Process Camera 1 (Hand tracking only)
                if (_camera1Texture != null && _camera1Texture.didUpdateThisFrame && _handLandmarker1 != null && _camera1FramePool != null)
                {
                    if (_camera1FramePool.TryGetTextureFrame(out var textureFrame))
                    {
                        try
                        {
                            // Copy texture data to frame
                            textureFrame.ReadTextureOnCPU(_camera1Texture, false, false);
                            
                            // Build image and detect
                            var image = textureFrame.BuildCPUImage();
                            textureFrame.Release(); // Release frame back to pool BEFORE detection
                            
                            if (_handLandmarker1.TryDetectForVideo(image, timestampMs, null, ref _handResult1))
                            {
                                camera1Hands = ConvertHandResult(_handResult1, "Camera1");
                            }
                        }
                        catch (Exception e)
                        {
                            Debug.LogError($"[DualCameraProvider] Camera 1 processing error: {e.Message}");
                        }
                    }
                }
                
                // Process Camera 2 (Face tracking ONLY)
                if (_camera2Texture != null && _camera2Texture.didUpdateThisFrame && _camera2FramePool != null && _faceLandmarker != null)
                {
                    if (_camera2FramePool.TryGetTextureFrame(out var textureFrame))
                    {
                        try
                        {
                            // Copy texture data to frame
                            textureFrame.ReadTextureOnCPU(_camera2Texture, false, false);
                            
                            // Build image and detect
                            var image = textureFrame.BuildCPUImage();
                            textureFrame.Release(); // Release frame back to pool BEFORE detection
                            
                            // Face tracking on Camera 2
                            if (_faceLandmarker.TryDetectForVideo(image, timestampMs, null, ref _faceResult))
                            {
                                faceData = ConvertFaceResult(_faceResult);
                            }
                        }
                        catch (Exception e)
                        {
                            Debug.LogError($"[DualCameraProvider] Camera 2 processing error: {e.Message}");
                        }
                    }
                }
                
                // Create combined packet
                var packet = new DualCameraTrackingPacket
                {
                    timestamp = Time.time - _startTime,
                    camera1Hands = camera1Hands,
                    camera2Hands = new List<HandData>(), // Camera 2 is face-only now
                    face = faceData
                };
                
                _framesProcessed++;
                
                if (logTrackingData && _framesProcessed % 60 == 0)
                {
                    Debug.Log($"[DualCameraProvider] Frame {_framesProcessed}: " +
                        $"Cam1 Hands={camera1Hands.Count}, Face={faceData != null}");
                }
                
                OnTrackingDataReceived?.Invoke(packet);
            }
            catch (Exception e)
            {
                Debug.LogError($"[DualCameraProvider] Frame error: {e.Message}");
            }
#endif
        }
        
        private void UpdateFPS()
        {
            _fpsFrameCount++;
            float elapsed = Time.time - _fpsUpdateTime;
            
            if (elapsed >= 1.0f)
            {
                _currentFPS = _fpsFrameCount / elapsed;
                _fpsFrameCount = 0;
                _fpsUpdateTime = Time.time;
            }
        }
        
        #endregion
        
        #region Result Conversion
        
#if MEDIAPIPE_UNITY_PLUGIN
        private List<HandData> ConvertHandResult(HandLandmarkerResult result, string source)
        {
            var hands = new List<HandData>();
            
            if (result.handLandmarks == null)
                return hands;
            
            for (int i = 0; i < result.handLandmarks.Count; i++)
            {
                var handLandmarks = result.handLandmarks[i];
                var landmarks = new List<Landmark>();
                
                if (handLandmarks.landmarks != null)
                {
                    for (int j = 0; j < handLandmarks.landmarks.Count; j++)
                    {
                        var lm = handLandmarks.landmarks[j];
                        landmarks.Add(new Landmark
                        {
                            id = j,
                            x = lm.x,
                            y = lm.y,
                            z = lm.z
                        });
                    }
                }
                
                string handedness = "Unknown";
                if (result.handedness != null && i < result.handedness.Count)
                {
                    var categories = result.handedness[i].categories;
                    if (categories != null && categories.Count > 0)
                    {
                        handedness = categories[0].categoryName;
                    }
                }
                
                hands.Add(new HandData
                {
                    handedness = handedness,
                    landmarks = landmarks
                });
            }
            
            return hands;
        }
        
        private FaceData ConvertFaceResult(FaceLandmarkerResult result)
        {
            if (result.faceLandmarks == null || result.faceLandmarks.Count == 0)
                return null;
            
            var faceLandmarks = result.faceLandmarks[0];
            var landmarks = new List<Landmark>();
            
            if (faceLandmarks.landmarks != null)
            {
                for (int i = 0; i < faceLandmarks.landmarks.Count; i++)
                {
                    var lm = faceLandmarks.landmarks[i];
                    landmarks.Add(new Landmark
                    {
                        id = i,
                        x = lm.x,
                        y = lm.y,
                        z = lm.z
                    });
                }
            }
            
            // Iris landmarks for gaze
            Landmark leftIris = landmarks.Count > 468 ? landmarks[468] : null;
            Landmark rightIris = landmarks.Count > 473 ? landmarks[473] : null;
            
            // Calculate gaze
            GazeData gazeData = CalculateGazeDirection(landmarks, leftIris, rightIris);
            
            return new FaceData
            {
                landmarks = landmarks,
                left_iris = leftIris,
                right_iris = rightIris,
                gaze = gazeData
            };
        }
        
        private GazeData CalculateGazeDirection(List<Landmark> landmarks, Landmark leftIris, Landmark rightIris)
        {
            if (leftIris == null || rightIris == null || landmarks.Count < 2)
                return null;
            
            var noseTip = landmarks[1];
            
            float irisX = (leftIris.x + rightIris.x) / 2f;
            float irisY = (leftIris.y + rightIris.y) / 2f;
            
            float dx = irisX - noseTip.x;
            float dy = -(irisY - noseTip.y);
            float dz = -1f;
            
            float magnitude = Mathf.Sqrt(dx * dx + dy * dy + dz * dz);
            if (magnitude > 0)
            {
                dx /= magnitude;
                dy /= magnitude;
                dz /= magnitude;
            }
            
            return new GazeData
            {
                origin = new Vector3Data { x = noseTip.x, y = noseTip.y, z = noseTip.z },
                direction = new Vector3Data { x = dx, y = dy, z = dz }
            };
        }
#endif
        
        #endregion
        
        #region Platform-Specific Helpers
        
#if MEDIAPIPE_UNITY_PLUGIN
        /// <summary>
        /// Returns the preferred delegate based on platform and settings.
        /// GPU delegate is only available on Android with OpenGL ES 3.1+
        /// </summary>
        private BaseOptions.Delegate GetPreferredDelegate()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            if (useGpuOnAndroid)
            {
                // Check if GPU is available on this device
                if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.OpenGLES3)
                {
                    Debug.Log("[DualCameraProvider] Android GPU delegate enabled (OpenGL ES 3)");
                    return BaseOptions.Delegate.GPU;
                }
                else
                {
                    Debug.LogWarning($"[DualCameraProvider] GPU not available (device uses {SystemInfo.graphicsDeviceType}), falling back to CPU");
                    return BaseOptions.Delegate.CPU;
                }
            }
#endif
            // Default to CPU for Windows, Editor, and when GPU is disabled
            return BaseOptions.Delegate.CPU;
        }
        
#if UNITY_ANDROID && !UNITY_EDITOR
        /// <summary>
        /// Extracts a model file from inside the APK to persistent storage.
        /// Android StreamingAssets are inside the APK and can't be read directly by native code.
        /// </summary>
        private IEnumerator ExtractModelFromAPK(string modelName, string destPath)
        {
            string sourcePath = System.IO.Path.Combine(Application.streamingAssetsPath, modelName);
            Debug.Log($"[DualCameraProvider] Extracting from: {sourcePath}");
            Debug.Log($"[DualCameraProvider] Extracting to: {destPath}");
            
            using (var webRequest = UnityEngine.Networking.UnityWebRequest.Get(sourcePath))
            {
                yield return webRequest.SendWebRequest();
                
                if (webRequest.result == UnityEngine.Networking.UnityWebRequest.Result.Success)
                {
                    byte[] data = webRequest.downloadHandler.data;
                    System.IO.File.WriteAllBytes(destPath, data);
                    Debug.Log($"[DualCameraProvider] Successfully extracted {modelName} ({data.Length} bytes)");
                }
                else
                {
                    Debug.LogError($"[DualCameraProvider] Failed to extract {modelName}: {webRequest.error}");
                }
            }
        }
#endif
#endif
        
        #endregion
        
        #region Cleanup
        
        public void Shutdown()
        {
            _isInitialized = false;
            _texturesReady = false;
            
#if MEDIAPIPE_UNITY_PLUGIN
            _handLandmarker1?.Close();
            _handLandmarker1 = null;
            
            _faceLandmarker?.Close();
            _faceLandmarker = null;
#endif
            
            if (_camera1Texture != null)
            {
                _camera1Texture.Stop();
                Destroy(_camera1Texture);
                _camera1Texture = null;
            }
            
            if (_camera2Texture != null)
            {
                _camera2Texture.Stop();
                Destroy(_camera2Texture);
                _camera2Texture = null;
            }
            
            
#if MEDIAPIPE_UNITY_PLUGIN
            if (_camera1FramePool != null)
            {
                _camera1FramePool.Dispose();
                _camera1FramePool = null;
            }
            
            if (_camera2FramePool != null)
            {
                _camera2FramePool.Dispose();
                _camera2FramePool = null;
            }
#endif
            
            Debug.Log("[DualCameraProvider] Shutdown complete");
        }
        
        private void OnDestroy() => Shutdown();
        private void OnApplicationQuit() => Shutdown();
        
        #endregion
    }
    
    /// <summary>
    /// Data packet for dual-camera tracking results.
    /// </summary>
    [Serializable]
    public class DualCameraTrackingPacket
    {
        public float timestamp;
        
        /// <summary>Hands detected by Camera 1 (downward angle, dedicated hand tracking)</summary>
        public List<HandData> camera1Hands;
        
        /// <summary>[Deprecated] Camera 2 is now face-only. Always empty, kept for API compatibility.</summary>
        public List<HandData> camera2Hands;
        
        /// <summary>Face data from Camera 2 (includes gaze)</summary>
        public FaceData face;
        
        /// <summary>Get all hands (now only from Camera 1 since Camera 2 is face-only)</summary>
        public List<HandData> GetAllHands()
        {
            var all = new List<HandData>();
            if (camera1Hands != null) all.AddRange(camera1Hands);
            return all;
        }
    }
}
