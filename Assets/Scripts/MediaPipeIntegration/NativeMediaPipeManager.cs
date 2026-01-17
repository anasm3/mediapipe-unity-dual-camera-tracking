using UnityEngine;

namespace MediaPipeIntegration
{
    /// <summary>
    /// Main manager component that coordinates native MediaPipe tracking and visualizers.
    /// Works on all platforms (Windows, Android, iOS, etc.) - no external scripts needed.
    /// 
    /// Usage:
    /// 1. Add this component to a GameObject
    /// 2. NativeMediaPipeProvider will be added automatically
    /// 3. Visualizers will be created automatically if not assigned
    /// </summary>
    [RequireComponent(typeof(NativeMediaPipeProvider))]
    public class NativeMediaPipeManager : MonoBehaviour
    {
        [Header("Visualizers")]
        [Tooltip("Use physics-based hand visualization for interaction")]
        [SerializeField] private bool usePhysicsHands = true;
        
        [SerializeField] private HandVisualizer handVisualizer;
        [SerializeField] private PhysicsHandVisualizer physicsHandVisualizer;
        [SerializeField] private FaceGazeVisualizer faceGazeVisualizer;
        
        [Header("Auto-Create Visualizers")]
        [Tooltip("Automatically create visualizers if not assigned")]
        [SerializeField] private bool autoCreateVisualizers = true;
        
        [Header("Debug UI")]
        [SerializeField] private bool showDebugUI = true;
        
        private NativeMediaPipeProvider _provider;
        private TrackingPacket _currentPacket;
        private float _lastUpdateTime;
        
        /// <summary>
        /// Access to the native provider for advanced configuration.
        /// </summary>
        public NativeMediaPipeProvider Provider => _provider;
        
        /// <summary>
        /// Current tracking data packet.
        /// </summary>
        public TrackingPacket CurrentPacket => _currentPacket;
        
        private void Awake()
        {
            _provider = GetComponent<NativeMediaPipeProvider>();
            
            if (autoCreateVisualizers)
            {
                CreateVisualizersIfNeeded();
            }
        }
        
        private void CreateVisualizersIfNeeded()
        {
            // Create hand visualizer
            if (usePhysicsHands)
            {
                if (physicsHandVisualizer == null)
                {
                    GameObject handViz = new GameObject("PhysicsHandVisualizer");
                    handViz.transform.SetParent(transform);
                    physicsHandVisualizer = handViz.AddComponent<PhysicsHandVisualizer>();
                    Debug.Log("[NativeMediaPipeManager] Created PhysicsHandVisualizer");
                }
            }
            else
            {
                if (handVisualizer == null)
                {
                    GameObject handViz = new GameObject("HandVisualizer");
                    handViz.transform.SetParent(transform);
                    handVisualizer = handViz.AddComponent<HandVisualizer>();
                    Debug.Log("[NativeMediaPipeManager] Created HandVisualizer");
                }
            }
            
            // Create face visualizer
            if (faceGazeVisualizer == null)
            {
                GameObject faceViz = new GameObject("FaceGazeVisualizer");
                faceViz.transform.SetParent(transform);
                faceGazeVisualizer = faceViz.AddComponent<FaceGazeVisualizer>();
                Debug.Log("[NativeMediaPipeManager] Created FaceGazeVisualizer");
            }
        }
        
        private void OnEnable()
        {
            if (_provider != null)
            {
                _provider.OnTrackingDataReceived += OnTrackingDataReceived;
            }
        }
        
        private void OnDisable()
        {
            if (_provider != null)
            {
                _provider.OnTrackingDataReceived -= OnTrackingDataReceived;
            }
        }
        
        private void OnTrackingDataReceived(TrackingPacket packet)
        {
            _currentPacket = packet;
            _lastUpdateTime = Time.time;
            
            // Update hand visualizers
            if (usePhysicsHands && physicsHandVisualizer != null)
            {
                physicsHandVisualizer.UpdateHands(packet.hands);
            }
            else if (handVisualizer != null)
            {
                handVisualizer.UpdateHands(packet.hands);
            }
            
            // Update face visualizer
            if (faceGazeVisualizer != null)
            {
                faceGazeVisualizer.UpdateFace(packet.face);
            }
        }
        
        private void OnGUI()
        {
            if (!showDebugUI || _provider == null) return;
            
            try
            {
                GUILayout.BeginArea(new Rect(10, 10, 320, 220));
                
                // Background box
                GUI.Box(new Rect(0, 0, 320, 220), "");
                
                GUILayout.BeginVertical();
                GUILayout.Space(5);
                
                // Header
                GUILayout.Label("<b>Native MediaPipe Tracking</b>", new GUIStyle(GUI.skin.label) { richText = true });
                
                // Platform
                GUILayout.Label($"Platform: {Application.platform}");
                
                // Camera info
                if (!string.IsNullOrEmpty(_provider.CurrentCameraName))
                {
                    GUILayout.Label($"Camera: {_provider.CurrentCameraName}");
                    GUILayout.Label($"Resolution: {_provider.CameraResolution.x}x{_provider.CameraResolution.y}");
                }
                
                // Status indicator
                bool isTracking = _provider.IsTracking;
                GUI.color = isTracking ? Color.green : Color.red;
                GUILayout.Label($"Status: {(isTracking ? "● Tracking" : "○ Not Tracking")}");
                GUI.color = Color.white;
                
                // Performance stats
                GUILayout.Label($"FPS: {_provider.CurrentFPS:F1}");
                GUILayout.Label($"Frames: {_provider.FramesProcessed}");
                
                // Tracking data
                if (_currentPacket != null)
                {
                    GUILayout.Space(5);
                    GUILayout.Label($"Hands Detected: {_currentPacket.hands?.Count ?? 0}");
                    
                    if (_currentPacket.hands != null)
                    {
                        foreach (var hand in _currentPacket.hands)
                        {
                            GUILayout.Label($"  • {hand.handedness} ({hand.landmarks?.Count ?? 0} pts)");
                        }
                    }
                    
                    GUILayout.Label($"Face Detected: {(_currentPacket.face != null ? "Yes" : "No")}");
                    
                    if (_currentPacket.face?.gaze?.direction != null)
                    {
                        var dir = _currentPacket.face.gaze.direction;
                        GUILayout.Label($"Gaze Dir: ({dir.x:F2}, {dir.y:F2}, {dir.z:F2})");
                    }
                }
                
                GUILayout.EndVertical();
                GUILayout.EndArea();
            }
            catch
            {
                // Ignore GUI layout errors
            }
        }
        
        #region Public API
        
        /// <summary>
        /// Toggle the physics hands mode.
        /// </summary>
        public void SetPhysicsHands(bool enabled)
        {
            if (usePhysicsHands == enabled) return;
            
            usePhysicsHands = enabled;
            
            // Hide/show appropriate visualizers
            if (physicsHandVisualizer != null)
                physicsHandVisualizer.gameObject.SetActive(enabled);
            if (handVisualizer != null)
                handVisualizer.gameObject.SetActive(!enabled);
        }
        
        /// <summary>
        /// Toggle the debug UI.
        /// </summary>
        public void SetDebugUI(bool enabled)
        {
            showDebugUI = enabled;
        }
        
        #endregion
    }
}
