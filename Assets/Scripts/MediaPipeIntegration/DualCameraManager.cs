using UnityEngine;
using System.Collections.Generic;

namespace MediaPipeIntegration
{
    /// <summary>
    /// Manager for dual-camera MediaPipe tracking.
    /// 
    /// Setup:
    /// - Camera 1: Angled downward for dedicated hand tracking
    /// - Camera 2: Upper body for face tracking only
    /// 
    /// Each camera has one dedicated detector for optimal performance.
    /// </summary>
    [RequireComponent(typeof(DualCameraMediaPipeProvider))]
    public class DualCameraManager : MonoBehaviour
    {
        [Header("Visualizers")]
        [SerializeField] private bool usePhysicsHands = true;
        [SerializeField] private HandVisualizer handVisualizer;
        [SerializeField] private PhysicsHandVisualizer physicsHandVisualizer;
        [SerializeField] private FaceGazeVisualizer faceGazeVisualizer;
        
        [Header("Hand Merging Strategy")]
        [Tooltip("How to handle hands detected by both cameras")]
        [SerializeField] private HandMergeStrategy mergeStrategy = HandMergeStrategy.PreferCamera1;
        
        [Header("Auto-Create Visualizers")]
        [SerializeField] private bool autoCreateVisualizers = true;
        
        [Header("Debug UI")]
        [SerializeField] private bool showDebugUI = true;
        
        public enum HandMergeStrategy
        {
            /// <summary>Use Camera 1 hands only (Camera 2 is face-only)</summary>
            Camera1Only,
            /// <summary>[Deprecated] Camera 2 no longer tracks hands</summary>
            PreferCamera1,
            /// <summary>[Deprecated] Camera 2 no longer tracks hands</summary>
            CombineAll,
            /// <summary>[Deprecated] Camera 2 no longer tracks hands</summary>
            Camera2Only
        }
        
        private DualCameraMediaPipeProvider _provider;
        private DualCameraTrackingPacket _currentPacket;
        
        public DualCameraMediaPipeProvider Provider => _provider;
        public DualCameraTrackingPacket CurrentPacket => _currentPacket;
        
        private void Awake()
        {
            _provider = GetComponent<DualCameraMediaPipeProvider>();
            
            if (autoCreateVisualizers)
            {
                CreateVisualizersIfNeeded();
            }
        }
        
        private void CreateVisualizersIfNeeded()
        {
            if (usePhysicsHands)
            {
                if (physicsHandVisualizer == null)
                {
                    GameObject viz = new GameObject("PhysicsHandVisualizer");
                    viz.transform.SetParent(transform);
                    physicsHandVisualizer = viz.AddComponent<PhysicsHandVisualizer>();
                }
            }
            else
            {
                if (handVisualizer == null)
                {
                    GameObject viz = new GameObject("HandVisualizer");
                    viz.transform.SetParent(transform);
                    handVisualizer = viz.AddComponent<HandVisualizer>();
                }
            }
            
            if (faceGazeVisualizer == null)
            {
                GameObject viz = new GameObject("FaceGazeVisualizer");
                viz.transform.SetParent(transform);
                faceGazeVisualizer = viz.AddComponent<FaceGazeVisualizer>();
            }
        }
        
        private void OnEnable()
        {
            if (_provider != null)
                _provider.OnTrackingDataReceived += OnTrackingDataReceived;
        }
        
        private void OnDisable()
        {
            if (_provider != null)
                _provider.OnTrackingDataReceived -= OnTrackingDataReceived;
        }
        
        private void OnTrackingDataReceived(DualCameraTrackingPacket packet)
        {
            _currentPacket = packet;
            
            // Get merged hands based on strategy
            List<HandData> mergedHands = GetMergedHands(packet);
            
            // Update hand visualizers
            if (usePhysicsHands && physicsHandVisualizer != null)
            {
                physicsHandVisualizer.UpdateHands(mergedHands);
            }
            else if (handVisualizer != null)
            {
                handVisualizer.UpdateHands(mergedHands);
            }
            
            // Update face visualizer
            if (faceGazeVisualizer != null)
            {
                faceGazeVisualizer.UpdateFace(packet.face);
            }
        }
        
        private List<HandData> GetMergedHands(DualCameraTrackingPacket packet)
        {
            // Camera 2 is now face-only, so always use Camera 1 for hands
            return packet.camera1Hands ?? new List<HandData>();
        }
        
        private void OnGUI()
        {
            if (!showDebugUI || _provider == null) return;
            
            try
            {
                GUILayout.BeginArea(new Rect(10, 10, 350, 280));
                GUI.Box(new Rect(0, 0, 350, 280), "");
                
                GUILayout.BeginVertical();
                GUILayout.Space(5);
                
                // Header
                GUILayout.Label("<b>Dual-Camera MediaPipe Tracking</b>", new GUIStyle(GUI.skin.label) { richText = true });
                
                // Camera 1 Status
                GUILayout.Space(5);
                GUI.color = _provider.IsCamera1Active ? Color.green : Color.red;
                GUILayout.Label($"Camera 1 (Hands): {(_provider.IsCamera1Active ? "● Active" : "○ Inactive")}");
                GUI.color = Color.white;
                
                if (_currentPacket != null)
                {
                    int cam1Hands = _currentPacket.camera1Hands?.Count ?? 0;
                    GUILayout.Label($"  Hands Detected: {cam1Hands}");
                    if (_currentPacket.camera1Hands != null)
                    {
                        foreach (var hand in _currentPacket.camera1Hands)
                        {
                            GUILayout.Label($"    • {hand.handedness}");
                        }
                    }
                }
                
                // Camera 2 Status
                GUILayout.Space(5);
                GUI.color = _provider.IsCamera2Active ? Color.green : Color.red;
                GUILayout.Label($"Camera 2 (Face): {(_provider.IsCamera2Active ? "● Active" : "○ Inactive")}");
                GUI.color = Color.white;
                
                if (_currentPacket != null)
                {
                    GUILayout.Label($"  Face Detected: {(_currentPacket.face != null ? "Yes" : "No")}");
                    
                    if (_currentPacket.face?.gaze?.direction != null)
                    {
                        var dir = _currentPacket.face.gaze.direction;
                        GUILayout.Label($"  Gaze Dir: ({dir.x:F2}, {dir.y:F2}, {dir.z:F2})");
                    }
                }
                
                // Stats
                GUILayout.Space(10);
                GUILayout.Label($"FPS: {_provider.CurrentFPS:F1}");
                GUILayout.Label($"Frames: {_provider.FramesProcessed}");
                GUILayout.Label($"Merge Strategy: {mergeStrategy}");
                
                GUILayout.EndVertical();
                GUILayout.EndArea();
            }
            catch { }
        }
    }
}
