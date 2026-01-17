using System.Collections.Generic;
using UnityEngine;

namespace MediaPipeIntegration
{
    /// <summary>
    /// Hand visualizer with physics colliders for interacting with objects.
    /// Fingertips and palm have colliders that can push rigidbodies.
    /// </summary>
    public class PhysicsHandVisualizer : MonoBehaviour
    {
        [Header("Visualization Settings")]
        [SerializeField] private Color handColor = new Color(0f, 1f, 1f);    // Bright Cyan
        [SerializeField] private float landmarkScale = 0.1f;     // BIG hand joints
        [SerializeField] private float lineWidth = 0.03f;        // THICK lines
        
        [Header("Physics Settings")]
        [SerializeField] private float colliderRadius = 0.08f;   // Big hit area
        [SerializeField] private float pushForce = 5f;
        
        [Header("Coordinate Mapping - Adjust for your setup")]
        [SerializeField] private float depthScale = 0.5f;
        [SerializeField] private float horizontalScale = 8f;     // Wide left-right
        [SerializeField] private float verticalScale = 5f;       // Good up-down
        [SerializeField] private Vector3 offset = new Vector3(0, 0, 0);
        [Tooltip("Flip horizontally (mirror) - enable if hands appear reversed left/right")]
        [SerializeField] private bool flipHorizontal = true;
        [Tooltip("Flip vertically - enable if hands appear upside down")]
        [SerializeField] private bool flipVertical = false;
        
        // Public properties for external control
        public bool FlipHorizontal { get => flipHorizontal; set => flipHorizontal = value; }
        public bool FlipVertical { get => flipVertical; set => flipVertical = value; }
        
        [Header("Stability Settings")]
        [Tooltip("How long to keep showing hands when detection is lost (seconds)")]
        [SerializeField] private float persistenceTime = 0.3f;
        [Tooltip("Smoothing factor for position updates (0 = no smoothing, higher = smoother)")]
        [Range(0f, 0.95f)]
        [SerializeField] private float positionSmoothing = 0.5f;
        
        // Fingertip indices (these get colliders for physics)
        private static readonly int[] FingertipIndices = { 4, 8, 12, 16, 20 }; // Thumb, Index, Middle, Ring, Pinky tips
        private static readonly int PalmIndex = 0; // Wrist
        
        // Hand connections
        private static readonly int[][] HandConnections = new int[][]
        {
            new[] {0, 1}, new[] {1, 2}, new[] {2, 3}, new[] {3, 4},
            new[] {0, 5}, new[] {5, 6}, new[] {6, 7}, new[] {7, 8},
            new[] {0, 9}, new[] {9, 10}, new[] {10, 11}, new[] {11, 12},
            new[] {0, 13}, new[] {13, 14}, new[] {14, 15}, new[] {15, 16},
            new[] {0, 17}, new[] {17, 18}, new[] {18, 19}, new[] {19, 20},
            new[] {5, 9}, new[] {9, 13}, new[] {13, 17}
        };
        
        private Dictionary<string, HandObjects> _hands = new Dictionary<string, HandObjects>();
        private Dictionary<string, HandData> _lastHandData = new Dictionary<string, HandData>();
        private Dictionary<string, float> _lastSeenTime = new Dictionary<string, float>();
        private Material _handMaterial;
        
        private class HandObjects
        {
            public GameObject Container;
            public GameObject[] Landmarks;
            public LineRenderer[] Lines;
            public Rigidbody[] FingertipBodies;
            public Vector3[] LastPositions; // For smoothing
        }
        
        private void Start()
        {
            _handMaterial = CreateMaterial(handColor);
        }
        
        public void UpdateHands(List<HandData> hands)
        {
            // Track which hands are currently detected
            HashSet<string> currentlyDetected = new HashSet<string>();
            
            if (hands != null)
            {
                foreach (var handData in hands)
                {
                    string key = handData.handedness;
                    currentlyDetected.Add(key);
                    
                    // Store last seen data
                    _lastHandData[key] = handData;
                    _lastSeenTime[key] = Time.time;
                    
                    if (!_hands.ContainsKey(key))
                    {
                        CreateHand(key);
                    }
                    
                    _hands[key].Container.SetActive(true);
                    UpdateHandPositions(key, handData.landmarks);
                }
            }
            
            // Handle persistence for hands that are no longer detected
            foreach (var kvp in _hands)
            {
                string key = kvp.Key;
                if (!currentlyDetected.Contains(key))
                {
                    // Check if within persistence window
                    if (_lastSeenTime.ContainsKey(key) && 
                        Time.time - _lastSeenTime[key] < persistenceTime &&
                        _lastHandData.ContainsKey(key))
                    {
                        // Keep showing last known position
                        kvp.Value.Container.SetActive(true);
                        UpdateHandPositions(key, _lastHandData[key].landmarks);
                    }
                    else
                    {
                        // Hide after persistence expires
                        kvp.Value.Container.SetActive(false);
                    }
                }
            }
        }
        
        private void CreateHand(string key)
        {
            var handObj = new HandObjects();
            
            // Container
            handObj.Container = new GameObject($"PhysicsHand_{key}");
            handObj.Container.transform.SetParent(transform);
            
            // Landmarks
            handObj.Landmarks = new GameObject[21];
            handObj.FingertipBodies = new Rigidbody[5];
            
            int fingertipIdx = 0;
            for (int i = 0; i < 21; i++)
            {
                GameObject sphere = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                sphere.name = $"Landmark_{i}";
                sphere.transform.SetParent(handObj.Container.transform);
                sphere.transform.localScale = Vector3.one * landmarkScale;
                sphere.GetComponent<Renderer>().material = _handMaterial;
                
                // Check if this is a fingertip or palm - add physics
                bool isFingertip = System.Array.IndexOf(FingertipIndices, i) >= 0;
                bool isPalm = i == PalmIndex;
                
                if (isFingertip || isPalm)
                {
                    // Replace mesh collider with sphere collider
                    Destroy(sphere.GetComponent<Collider>());
                    SphereCollider col = sphere.AddComponent<SphereCollider>();
                    col.radius = 0.5f; // Relative to scale
                    col.isTrigger = false;
                    
                    // Add rigidbody for physics interaction
                    Rigidbody rb = sphere.AddComponent<Rigidbody>();
                    rb.isKinematic = true; // We control position, but can push others
                    rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
                    
                    // Add pusher script
                    var pusher = sphere.AddComponent<FingerPusher>();
                    pusher.PushForce = pushForce;
                    
                    if (isFingertip)
                    {
                        handObj.FingertipBodies[fingertipIdx++] = rb;
                    }
                    
                    // Make fingertips slightly larger and different color
                    sphere.transform.localScale = Vector3.one * landmarkScale * 1.5f;
                }
                else
                {
                    Destroy(sphere.GetComponent<Collider>());
                }
                
                handObj.Landmarks[i] = sphere;
            }
            
            // Lines
            handObj.Lines = new LineRenderer[HandConnections.Length];
            for (int i = 0; i < HandConnections.Length; i++)
            {
                GameObject lineObj = new GameObject($"Line_{i}");
                lineObj.transform.SetParent(handObj.Container.transform);
                
                LineRenderer lr = lineObj.AddComponent<LineRenderer>();
                lr.material = _handMaterial;
                lr.startWidth = lineWidth;
                lr.endWidth = lineWidth;
                lr.positionCount = 2;
                lr.useWorldSpace = true;
                
                handObj.Lines[i] = lr;
            }
            
            // Initialize smoothing positions
            handObj.LastPositions = new Vector3[21];
            
            _hands[key] = handObj;
        }
        
        private void UpdateHandPositions(string key, List<Landmark> landmarks)
        {
            if (landmarks == null || landmarks.Count < 21) return;
            
            var hand = _hands[key];
            
            // Update positions with smoothing
            for (int i = 0; i < 21 && i < landmarks.Count; i++)
            {
                Vector3 targetPos = ConvertCoords(landmarks[i]);
                
                // Apply position smoothing
                Vector3 pos;
                if (positionSmoothing > 0 && hand.LastPositions[i] != Vector3.zero)
                {
                    pos = Vector3.Lerp(targetPos, hand.LastPositions[i], positionSmoothing);
                }
                else
                {
                    pos = targetPos;
                }
                
                hand.LastPositions[i] = pos;
                
                // Use MovePosition for kinematic rigidbodies
                Rigidbody rb = hand.Landmarks[i].GetComponent<Rigidbody>();
                if (rb != null)
                {
                    rb.MovePosition(pos);
                }
                else
                {
                    hand.Landmarks[i].transform.position = pos;
                }
            }
            
            // Update lines
            for (int i = 0; i < HandConnections.Length; i++)
            {
                int start = HandConnections[i][0];
                int end = HandConnections[i][1];
                hand.Lines[i].SetPosition(0, hand.Landmarks[start].transform.position);
                hand.Lines[i].SetPosition(1, hand.Landmarks[end].transform.position);
            }
        }
        
        private Vector3 ConvertCoords(Landmark lm)
        {
            // Apply flips if enabled (for mirror-mode webcam)
            float normalizedX = flipHorizontal ? (1f - lm.x) : lm.x;
            float normalizedY = flipVertical ? lm.y : (1f - lm.y);
            
            float x = (normalizedX - 0.5f) * horizontalScale;
            float y = (normalizedY - 0.5f) * verticalScale;
            float z = -lm.z * depthScale;
            return new Vector3(x, y, z) + offset;
        }
        
        private Material CreateMaterial(Color color)
        {
            // Use Sprites/Default - ALWAYS included in all Unity builds
            Shader shader = Shader.Find("Sprites/Default");
            if (shader == null) shader = Shader.Find("UI/Default");
            if (shader == null) shader = Shader.Find("Universal Render Pipeline/Unlit");
            
            Material mat = new Material(shader);
            mat.color = color;
            
            // Set color for different shader types
            if (mat.HasProperty("_BaseColor"))
                mat.SetColor("_BaseColor", color);
            if (mat.HasProperty("_Color"))
                mat.SetColor("_Color", color);
            
            return mat;
        }
    }
    
    /// <summary>
    /// Attached to fingertip colliders to push rigidbodies on contact.
    /// </summary>
    public class FingerPusher : MonoBehaviour
    {
        public float PushForce = 5f;
        
        private Vector3 _lastPosition;
        private Vector3 _velocity;
        
        private void Update()
        {
            _velocity = (transform.position - _lastPosition) / Time.deltaTime;
            _lastPosition = transform.position;
        }
        
        private void OnCollisionStay(Collision collision)
        {
            Rigidbody otherRb = collision.rigidbody;
            if (otherRb != null && !otherRb.isKinematic)
            {
                // Push in the direction of finger movement
                Vector3 pushDir = _velocity.normalized;
                if (pushDir.magnitude > 0.1f)
                {
                    otherRb.AddForce(pushDir * PushForce, ForceMode.Force);
                }
                else
                {
                    // If not moving much, push away from finger
                    pushDir = (collision.contacts[0].point - transform.position).normalized;
                    otherRb.AddForce(pushDir * PushForce * 0.5f, ForceMode.Force);
                }
            }
        }
    }
}
