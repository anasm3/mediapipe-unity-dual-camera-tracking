using System.Collections.Generic;
using UnityEngine;

namespace MediaPipeIntegration
{
    /// <summary>
    /// Visualizes hand landmarks as connected spheres (wireframe skeleton).
    /// </summary>
    public class HandVisualizer : MonoBehaviour
    {
        [Header("Visualization Settings")]
        [SerializeField] private Material leftHandMaterial;
        [SerializeField] private Material rightHandMaterial;
        [SerializeField] private float landmarkScale = 0.02f;
        [SerializeField] private float lineWidth = 0.005f;
        
        [Header("Coordinate Mapping")]
        [SerializeField] private float depthScale = 2f;
        [SerializeField] private float horizontalScale = 2f;
        [SerializeField] private float verticalScale = 2f;
        [SerializeField] private Vector3 offset = new Vector3(0, 0, 2f);
        [Tooltip("Flip horizontally (mirror) - enable if hands appear reversed")]
        [SerializeField] private bool flipHorizontal = true;
        [Tooltip("Flip vertically - enable if hands appear upside down")]
        [SerializeField] private bool flipVertical = false;
        
        // Public properties for external control
        public bool FlipHorizontal { get => flipHorizontal; set => flipHorizontal = value; }
        public bool FlipVertical { get => flipVertical; set => flipVertical = value; }
        
        // Hand landmark connections (same as MediaPipe)
        private static readonly int[][] HandConnections = new int[][]
        {
            // Thumb
            new[] {0, 1}, new[] {1, 2}, new[] {2, 3}, new[] {3, 4},
            // Index
            new[] {0, 5}, new[] {5, 6}, new[] {6, 7}, new[] {7, 8},
            // Middle
            new[] {0, 9}, new[] {9, 10}, new[] {10, 11}, new[] {11, 12},
            // Ring
            new[] {0, 13}, new[] {13, 14}, new[] {14, 15}, new[] {15, 16},
            // Pinky
            new[] {0, 17}, new[] {17, 18}, new[] {18, 19}, new[] {19, 20},
            // Palm
            new[] {5, 9}, new[] {9, 13}, new[] {13, 17}
        };
        
        // Object pools
        private Dictionary<string, GameObject> _handContainers = new Dictionary<string, GameObject>();
        private Dictionary<string, GameObject[]> _landmarkObjects = new Dictionary<string, GameObject[]>();
        private Dictionary<string, LineRenderer[]> _connectionLines = new Dictionary<string, LineRenderer[]>();
        
        private void Start()
        {
            // Create default materials if not assigned
            if (leftHandMaterial == null)
            {
                leftHandMaterial = CreateDefaultMaterial(new Color(0.2f, 0.5f, 1f)); // Blue
            }
            if (rightHandMaterial == null)
            {
                rightHandMaterial = CreateDefaultMaterial(new Color(0.2f, 0.5f, 1f)); // Blue
            }
        }
        
        public void UpdateHands(List<HandData> hands)
        {
            // Hide all hands first
            foreach (var container in _handContainers.Values)
            {
                container.SetActive(false);
            }
            
            if (hands == null) return;
            
            foreach (var hand in hands)
            {
                string handKey = hand.handedness;
                
                // Create hand objects if needed
                if (!_handContainers.ContainsKey(handKey))
                {
                    CreateHandObjects(handKey);
                }
                
                // Show and update this hand
                _handContainers[handKey].SetActive(true);
                UpdateHandLandmarks(handKey, hand.landmarks);
            }
        }
        
        private void CreateHandObjects(string handKey)
        {
            // Create container
            GameObject container = new GameObject($"Hand_{handKey}");
            container.transform.SetParent(transform);
            _handContainers[handKey] = container;
            
            // Determine material
            Material mat = handKey == "Left" ? leftHandMaterial : rightHandMaterial;
            
            // Create landmark spheres
            GameObject[] landmarks = new GameObject[21];
            for (int i = 0; i < 21; i++)
            {
                GameObject sphere = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                sphere.name = $"Landmark_{i}";
                sphere.transform.SetParent(container.transform);
                sphere.transform.localScale = Vector3.one * landmarkScale;
                sphere.GetComponent<Renderer>().material = mat;
                
                // Remove collider to avoid physics issues
                Destroy(sphere.GetComponent<Collider>());
                
                landmarks[i] = sphere;
            }
            _landmarkObjects[handKey] = landmarks;
            
            // Create connection lines
            LineRenderer[] lines = new LineRenderer[HandConnections.Length];
            for (int i = 0; i < HandConnections.Length; i++)
            {
                GameObject lineObj = new GameObject($"Connection_{i}");
                lineObj.transform.SetParent(container.transform);
                
                LineRenderer lr = lineObj.AddComponent<LineRenderer>();
                lr.material = mat;
                lr.startWidth = lineWidth;
                lr.endWidth = lineWidth;
                lr.positionCount = 2;
                lr.useWorldSpace = true;
                
                lines[i] = lr;
            }
            _connectionLines[handKey] = lines;
        }
        
        private void UpdateHandLandmarks(string handKey, List<Landmark> landmarks)
        {
            if (landmarks == null || landmarks.Count < 21) return;
            
            GameObject[] spheres = _landmarkObjects[handKey];
            LineRenderer[] lines = _connectionLines[handKey];
            
            // Update sphere positions
            for (int i = 0; i < landmarks.Count && i < 21; i++)
            {
                Vector3 pos = ConvertToUnityCoords(landmarks[i]);
                spheres[i].transform.position = pos;
            }
            
            // Update connection lines
            for (int i = 0; i < HandConnections.Length; i++)
            {
                int startIdx = HandConnections[i][0];
                int endIdx = HandConnections[i][1];
                
                lines[i].SetPosition(0, spheres[startIdx].transform.position);
                lines[i].SetPosition(1, spheres[endIdx].transform.position);
            }
        }
        
        private Vector3 ConvertToUnityCoords(Landmark lm)
        {
            // MediaPipe coordinates: x (0-1 left to right), y (0-1 top to bottom), z (depth, negative towards camera)
            // Unity coordinates: x (left-right), y (up-down), z (forward)
            
            // Apply flips if enabled (for mirror-mode webcam)
            float normalizedX = flipHorizontal ? (1f - lm.x) : lm.x;
            
            // Y: MediaPipe has 0 at top, Unity has 0 at bottom
            // Default behavior: flip Y (so top of frame = top of screen)
            // flipVertical toggles this behavior
            float normalizedY = flipVertical ? lm.y : (1f - lm.y);
            
            float x = (normalizedX - 0.5f) * horizontalScale;   // Center and scale
            float y = (normalizedY - 0.5f) * verticalScale;     // Center (flip handled above)
            float z = -lm.z * depthScale;                        // Depth
            
            return new Vector3(x, y, z) + offset;
        }
        
        private Material CreateDefaultMaterial(Color color)
        {
            // Use Sprites/Default - ALWAYS included in all Unity builds
            Shader shader = Shader.Find("Sprites/Default");
            if (shader == null) shader = Shader.Find("UI/Default");
            
            Material mat = new Material(shader);
            mat.color = color;
            return mat;
        }
    }
}
