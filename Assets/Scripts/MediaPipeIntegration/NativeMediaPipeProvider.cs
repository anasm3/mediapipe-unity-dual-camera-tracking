using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

// MediaPipe namespaces from homuler plugin
#if MEDIAPIPE_UNITY_PLUGIN
using Mediapipe;
using Mediapipe.Tasks.Core;
using Mediapipe.Tasks.Vision.Core;
using Mediapipe.Tasks.Vision.HandLandmarker;
using Mediapipe.Tasks.Vision.FaceLandmarker;
#endif

namespace MediaPipeIntegration
{
    /// <summary>
    /// Native MediaPipe tracking provider - works on all platforms.
    /// Uses homuler/MediaPipeUnityPlugin for direct MediaPipe access.
    /// No external Python scripts required.
    /// 
    /// Setup:
    /// 1. Import homuler/MediaPipeUnityPlugin from GitHub releases
    /// 2. Add MEDIAPIPE_UNITY_PLUGIN to Scripting Define Symbols
    /// 3. Place hand_landmarker.task and face_landmarker.task in StreamingAssets
    /// </summary>
    public class NativeMediaPipeProvider : MonoBehaviour
    {
        [Header("Tracking Options")]
        [SerializeField] private bool enableHandTracking = true;
        [SerializeField] private bool enableFaceTracking = true;
        [SerializeField] private int maxHands = 2;
        [SerializeField] private int maxFaces = 1;
        
        [Header("Confidence Thresholds")]
        [Range(0.1f, 1f)]
        [SerializeField] private float minDetectionConfidence = 0.5f;
        [Range(0.1f, 1f)]
        [SerializeField] private float minTrackingConfidence = 0.5f;
        
        [Header("Camera Settings")]
        [SerializeField] private int preferredWidth = 640;
        [SerializeField] private int preferredHeight = 480;
        [SerializeField] private int preferredFPS = 30;
        [SerializeField] private bool useFrontCamera = true;
        
        [Header("Performance")]
        [Tooltip("Use GPU inference on supported platforms (Android/iOS). Windows/Mac use CPU only.")]
        [SerializeField] private bool preferGPU = true;
        
        [Header("Debug")]
        [SerializeField] private bool showCameraPreview = false;
        [SerializeField] private RawImage cameraPreviewImage;
        [SerializeField] private bool logTrackingData = false;
        
        // Events
        public event Action<TrackingPacket> OnTrackingDataReceived;
        
        // Public properties
        public bool IsInitialized => _isInitialized;
        public bool IsTracking => _isInitialized && _webCamTexture != null && _webCamTexture.isPlaying;
        public int FramesProcessed => _framesProcessed;
        public float CurrentFPS => _currentFPS;
        public string CurrentCameraName => _currentCameraName;
        public Vector2Int CameraResolution => _cameraResolution;
        
        // Internal state
        private bool _isInitialized = false;
        private bool _texturesReady = false;
        private int _framesProcessed = 0;
        private float _startTime;
        private float _currentFPS;
        private float _fpsUpdateTime;
        private int _fpsFrameCount;
        private string _currentCameraName = "";
        private Vector2Int _cameraResolution;
        
        // Camera
        private WebCamTexture _webCamTexture;
        private Texture2D _inputTexture;
        
#if MEDIAPIPE_UNITY_PLUGIN
        // MediaPipe Tasks
        private HandLandmarker _handLandmarker;
        private FaceLandmarker _faceLandmarker;
        private HandLandmarkerResult _handResult;
        private FaceLandmarkerResult _faceResult;
#endif
        
        #region Initialization
        
        private void Start()
        {
            Initialize();
        }
        
        /// <summary>
        /// Initialize the MediaPipe provider.
        /// Call this manually if you disabled the component.
        /// </summary>
        public void Initialize()
        {
            if (_isInitialized)
            {
                Debug.LogWarning("[NativeMediaPipeProvider] Already initialized");
                return;
            }
            
#if !MEDIAPIPE_UNITY_PLUGIN
            Debug.LogError("[NativeMediaPipeProvider] MediaPipe Unity Plugin not found!\n" +
                "Please:\n" +
                "1. Import homuler/MediaPipeUnityPlugin from GitHub\n" +
                "2. Add 'MEDIAPIPE_UNITY_PLUGIN' to Player Settings → Scripting Define Symbols");
            return;
#else
            try
            {
                _startTime = Time.time;
                _fpsUpdateTime = Time.time;
                
                Debug.Log($"[NativeMediaPipeProvider] Initializing on {Application.platform}...");
                
                // Initialize camera first
                if (!InitializeCamera())
                {
                    Debug.LogError("[NativeMediaPipeProvider] Failed to initialize camera");
                    return;
                }
                
                // Initialize MediaPipe tasks after camera is ready
                StartCoroutine(InitializeMediaPipeTasks());
            }
            catch (Exception e)
            {
                Debug.LogError($"[NativeMediaPipeProvider] Initialization failed: {e.Message}\n{e.StackTrace}");
            }
#endif
        }
        
        private bool InitializeCamera()
        {
            WebCamDevice[] devices = WebCamTexture.devices;
            
            if (devices.Length == 0)
            {
                Debug.LogError("[NativeMediaPipeProvider] No camera found!");
                return false;
            }
            
            // Log available cameras
            Debug.Log($"[NativeMediaPipeProvider] Found {devices.Length} camera(s):");
            for (int i = 0; i < devices.Length; i++)
            {
                Debug.Log($"  [{i}] {devices[i].name} (Front: {devices[i].isFrontFacing})");
            }
            
            // Select camera based on preference
            string selectedCamera = devices[0].name;
            foreach (var device in devices)
            {
                if (device.isFrontFacing == useFrontCamera)
                {
                    selectedCamera = device.name;
                    break;
                }
            }
            
            _currentCameraName = selectedCamera;
            Debug.Log($"[NativeMediaPipeProvider] Using camera: {selectedCamera}");
            
            // Create WebCamTexture
            _webCamTexture = new WebCamTexture(selectedCamera, preferredWidth, preferredHeight, preferredFPS);
            _webCamTexture.Play();
            
            // Start coroutine to wait for camera
            StartCoroutine(WaitForCameraReady());
            
            return true;
        }
        
        private IEnumerator WaitForCameraReady()
        {
            // Wait for camera to actually start and report proper dimensions
            float timeout = 5f;
            float elapsed = 0f;
            
            while (_webCamTexture.width < 100 && elapsed < timeout)
            {
                elapsed += Time.deltaTime;
                yield return null;
            }
            
            if (_webCamTexture.width < 100)
            {
                Debug.LogError("[NativeMediaPipeProvider] Camera failed to start within timeout");
                yield break;
            }
            
            int width = _webCamTexture.width;
            int height = _webCamTexture.height;
            _cameraResolution = new Vector2Int(width, height);
            
            Debug.Log($"[NativeMediaPipeProvider] Camera ready: {width}x{height}");
            
            // Create texture for processing - RGBA32 format
            _inputTexture = new Texture2D(width, height, TextureFormat.RGBA32, false);
            
            _texturesReady = true;
            
            // Set up preview if enabled
            if (showCameraPreview && cameraPreviewImage != null)
            {
                cameraPreviewImage.texture = _webCamTexture;
                cameraPreviewImage.gameObject.SetActive(true);
            }
        }
        
#if MEDIAPIPE_UNITY_PLUGIN
        private IEnumerator InitializeMediaPipeTasks()
        {
            // Wait for textures to be ready
            while (!_texturesReady)
            {
                yield return null;
            }
            
            // Initialize Hand Landmarker
            if (enableHandTracking)
            {
                try
                {
                    InitializeHandLandmarker();
                }
                catch (Exception e)
                {
                    Debug.LogError($"[NativeMediaPipeProvider] Hand landmarker init failed: {e.Message}\n{e.StackTrace}");
                    enableHandTracking = false;
                }
            }
            
            // Initialize Face Landmarker
            if (enableFaceTracking)
            {
                try
                {
                    InitializeFaceLandmarker();
                }
                catch (Exception e)
                {
                    Debug.LogError($"[NativeMediaPipeProvider] Face landmarker init failed: {e.Message}\n{e.StackTrace}");
                    enableFaceTracking = false;
                }
            }
            
            _isInitialized = true;
            Debug.Log($"[NativeMediaPipeProvider] Initialization complete! " +
                $"Hand: {enableHandTracking}, Face: {enableFaceTracking}");
        }
        
        private void InitializeHandLandmarker()
        {
            string modelPath = System.IO.Path.Combine(Application.streamingAssetsPath, "hand_landmarker.task");
            
            // On Android, we need to load from streaming assets differently
            // For now, just use the path directly - the plugin handles this
            var baseOptions = new BaseOptions(
                delegateCase: GetInferenceDelegate(),
                modelAssetPath: modelPath
            );
            
            var options = new HandLandmarkerOptions(
                baseOptions: baseOptions,
                runningMode: RunningMode.VIDEO,
                numHands: maxHands,
                minHandDetectionConfidence: minDetectionConfidence,
                minHandPresenceConfidence: minDetectionConfidence,
                minTrackingConfidence: minTrackingConfidence
            );
            
            _handLandmarker = HandLandmarker.CreateFromOptions(options);
            _handResult = new HandLandmarkerResult();
            Debug.Log("[NativeMediaPipeProvider] Hand landmarker initialized");
        }
        
        private void InitializeFaceLandmarker()
        {
            string modelPath = System.IO.Path.Combine(Application.streamingAssetsPath, "face_landmarker.task");
            
            var baseOptions = new BaseOptions(
                delegateCase: GetInferenceDelegate(),
                modelAssetPath: modelPath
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
            Debug.Log("[NativeMediaPipeProvider] Face landmarker initialized");
        }
        
        private BaseOptions.Delegate GetInferenceDelegate()
        {
            // GPU is only available on Android/iOS
            if (preferGPU)
            {
#if UNITY_ANDROID && !UNITY_EDITOR
                Debug.Log("[NativeMediaPipeProvider] Using GPU inference");
                return BaseOptions.Delegate.GPU;
#elif UNITY_IOS && !UNITY_EDITOR
                Debug.Log("[NativeMediaPipeProvider] Using GPU inference");
                return BaseOptions.Delegate.GPU;
#endif
            }
            
            Debug.Log("[NativeMediaPipeProvider] Using CPU inference");
            return BaseOptions.Delegate.CPU;
        }
#else
        private IEnumerator InitializeMediaPipeTasks()
        {
            yield break;
        }
#endif
        
        #endregion
        
        #region Frame Processing
        
        private void Update()
        {
            if (!_isInitialized || !_texturesReady)
                return;
            
            if (_webCamTexture == null || !_webCamTexture.didUpdateThisFrame)
                return;
            
            ProcessFrame();
            UpdateFPS();
        }
        
        private void ProcessFrame()
        {
#if MEDIAPIPE_UNITY_PLUGIN
            try
            {
                // Copy webcam to texture
                var pixels = _webCamTexture.GetPixels32();
                _inputTexture.SetPixels32(pixels);
                _inputTexture.Apply();
                
                // Create MediaPipe image from texture
                using var image = new Mediapipe.Image(_inputTexture);
                long timestampMs = (long)((Time.time - _startTime) * 1000);
                
                // Process tracking
                List<HandData> handsData = new List<HandData>();
                FaceData faceData = null;
                
                // Hand tracking
                if (enableHandTracking && _handLandmarker != null)
                {
                    try
                    {
                        if (_handLandmarker.TryDetectForVideo(image, timestampMs, null, ref _handResult))
                        {
                            handsData = ConvertHandResult(_handResult);
                        }
                    }
                    catch (Exception e)
                    {
                        if (logTrackingData)
                            Debug.LogWarning($"[NativeMediaPipeProvider] Hand detection error: {e.Message}");
                    }
                }
                
                // Face tracking
                if (enableFaceTracking && _faceLandmarker != null)
                {
                    try
                    {
                        if (_faceLandmarker.TryDetectForVideo(image, timestampMs, null, ref _faceResult))
                        {
                            faceData = ConvertFaceResult(_faceResult);
                        }
                    }
                    catch (Exception e)
                    {
                        if (logTrackingData)
                            Debug.LogWarning($"[NativeMediaPipeProvider] Face detection error: {e.Message}");
                    }
                }
                
                // Create and dispatch packet
                var packet = new TrackingPacket
                {
                    timestamp = Time.time - _startTime,
                    hands = handsData,
                    face = faceData
                };
                
                _framesProcessed++;
                
                if (logTrackingData && _framesProcessed % 30 == 0)
                {
                    Debug.Log($"[NativeMediaPipeProvider] Frame {_framesProcessed}: " +
                        $"Hands={handsData.Count}, Face={faceData != null}");
                }
                
                OnTrackingDataReceived?.Invoke(packet);
            }
            catch (Exception e)
            {
                Debug.LogError($"[NativeMediaPipeProvider] Frame processing error: {e.Message}");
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
        private List<HandData> ConvertHandResult(HandLandmarkerResult result)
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
                
                // Get handedness (Left/Right)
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
            
            // Extract iris landmarks for gaze estimation
            // Left iris center: index 468, Right iris center: index 473
            Landmark leftIris = landmarks.Count > 468 ? landmarks[468] : null;
            Landmark rightIris = landmarks.Count > 473 ? landmarks[473] : null;
            
            // Calculate gaze direction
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
            
            // Nose tip is landmark index 1 in MediaPipe face mesh
            var noseTip = landmarks[1];
            
            // Calculate average iris position
            float irisX = (leftIris.x + rightIris.x) / 2f;
            float irisY = (leftIris.y + rightIris.y) / 2f;
            float irisZ = (leftIris.z + rightIris.z) / 2f;
            
            // Simple gaze direction: from nose to average iris position
            float dx = irisX - noseTip.x;
            float dy = -(irisY - noseTip.y); // Flip Y for Unity coordinate system
            float dz = -1f; // Looking forward into the screen
            
            // Normalize the direction vector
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
        
        #region Public Methods
        
        /// <summary>
        /// Switch to a different camera by index.
        /// </summary>
        public void SwitchCamera(int cameraIndex)
        {
            WebCamDevice[] devices = WebCamTexture.devices;
            if (cameraIndex < 0 || cameraIndex >= devices.Length)
            {
                Debug.LogError($"[NativeMediaPipeProvider] Invalid camera index: {cameraIndex}");
                return;
            }
            
            Shutdown();
            useFrontCamera = devices[cameraIndex].isFrontFacing;
            _currentCameraName = devices[cameraIndex].name;
            Initialize();
        }
        
        /// <summary>
        /// Toggle between front and back camera.
        /// </summary>
        public void ToggleCamera()
        {
            useFrontCamera = !useFrontCamera;
            Shutdown();
            Initialize();
        }
        
        #endregion
        
        #region Cleanup
        
        /// <summary>
        /// Shutdown the provider and release all resources.
        /// </summary>
        public void Shutdown()
        {
            _isInitialized = false;
            _texturesReady = false;
            
#if MEDIAPIPE_UNITY_PLUGIN
            try
            {
                _handLandmarker?.Close();
                _handLandmarker = null;
            }
            catch { }
            
            try
            {
                _faceLandmarker?.Close();
                _faceLandmarker = null;
            }
            catch { }
#endif
            
            if (_webCamTexture != null)
            {
                _webCamTexture.Stop();
                Destroy(_webCamTexture);
                _webCamTexture = null;
            }
            
            if (_inputTexture != null)
            {
                Destroy(_inputTexture);
                _inputTexture = null;
            }
            
            Debug.Log("[NativeMediaPipeProvider] Shutdown complete");
        }
        
        private void OnDestroy()
        {
            Shutdown();
        }
        
        private void OnApplicationQuit()
        {
            Shutdown();
        }
        
        private void OnApplicationPause(bool pauseStatus)
        {
            // Handle Android app pause/resume
            if (pauseStatus)
            {
                _webCamTexture?.Stop();
            }
            else
            {
                _webCamTexture?.Play();
            }
        }
        
        #endregion
    }
}
