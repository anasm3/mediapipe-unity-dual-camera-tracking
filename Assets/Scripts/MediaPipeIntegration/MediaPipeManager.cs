using UnityEngine;

namespace MediaPipeIntegration
{
    /// <summary>
    /// Main manager component that coordinates UDP receiver and visualizers.
    /// Attach this to a GameObject in your scene to enable MediaPipe tracking visualization.
    /// </summary>
    [RequireComponent(typeof(UDPReceiver))]
    public class MediaPipeManager : MonoBehaviour
    {
        [Header("Visualizers")]
        [SerializeField] private bool usePhysicsHands = true; // Enable physics interaction
        [SerializeField] private HandVisualizer handVisualizer;
        [SerializeField] private PhysicsHandVisualizer physicsHandVisualizer;
        [SerializeField] private FaceGazeVisualizer faceGazeVisualizer;
        
        [Header("Debug UI")]
        [SerializeField] private bool showDebugUI = true;
        
        private UDPReceiver _udpReceiver;
        private TrackingPacket _currentPacket;
        private float _lastUpdateTime;
        
        private void Awake()
        {
            _udpReceiver = GetComponent<UDPReceiver>();
            
            // Auto-create visualizers if not assigned
            if (usePhysicsHands)
            {
                if (physicsHandVisualizer == null)
                {
                    GameObject handViz = new GameObject("PhysicsHandVisualizer");
                    handViz.transform.SetParent(transform);
                    physicsHandVisualizer = handViz.AddComponent<PhysicsHandVisualizer>();
                }
            }
            else
            {
                if (handVisualizer == null)
                {
                    GameObject handViz = new GameObject("HandVisualizer");
                    handViz.transform.SetParent(transform);
                    handVisualizer = handViz.AddComponent<HandVisualizer>();
                }
            }
            
            if (faceGazeVisualizer == null)
            {
                GameObject faceViz = new GameObject("FaceGazeVisualizer");
                faceViz.transform.SetParent(transform);
                faceGazeVisualizer = faceViz.AddComponent<FaceGazeVisualizer>();
            }
        }
        
        private void OnEnable()
        {
            _udpReceiver.OnTrackingDataReceived += OnTrackingDataReceived;
        }
        
        private void OnDisable()
        {
            _udpReceiver.OnTrackingDataReceived -= OnTrackingDataReceived;
        }
        
        private void OnTrackingDataReceived(TrackingPacket packet)
        {
            _currentPacket = packet;
            _lastUpdateTime = Time.time;
            
            // Update visualizers
            if (usePhysicsHands && physicsHandVisualizer != null)
            {
                physicsHandVisualizer.UpdateHands(packet.hands);
            }
            else if (handVisualizer != null)
            {
                handVisualizer.UpdateHands(packet.hands);
            }
            
            if (faceGazeVisualizer != null)
            {
                faceGazeVisualizer.UpdateFace(packet.face);
            }
        }
        
        private void OnGUI()
        {
            if (!showDebugUI) return;
            if (_udpReceiver == null) return;
            
            try
            {
                GUILayout.BeginArea(new Rect(10, 10, 300, 150));
                GUILayout.BeginVertical("box");
                
                // Connection status
                bool connected = _udpReceiver.IsConnected;
                GUI.color = connected ? Color.green : Color.red;
                GUILayout.Label($"Status: {(connected ? "Connected" : "Disconnected")}");
                GUI.color = Color.white;
                
                // Statistics
                GUILayout.Label($"Packets Received: {_udpReceiver.PacketsReceived}");
                
                if (_currentPacket != null)
                {
                    GUILayout.Label($"Timestamp: {_currentPacket.timestamp:F2}s");
                    GUILayout.Label($"Hands Detected: {_currentPacket.hands?.Count ?? 0}");
                    GUILayout.Label($"Face Detected: {(_currentPacket.face != null ? "Yes" : "No")}");
                    
                    if (_currentPacket.face?.gaze?.direction != null)
                    {
                        var dir = _currentPacket.face.gaze.direction;
                        GUILayout.Label($"Gaze: ({dir.x:F2}, {dir.y:F2}, {dir.z:F2})");
                    }
                }
                
                GUILayout.EndVertical();
                GUILayout.EndArea();
            }
            catch
            {
                // Ignore GUI errors during layout
            }
        }
    }
}
