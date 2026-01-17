using System.Collections.Generic;
using UnityEngine;

namespace MediaPipeIntegration
{
    /// <summary>
    /// Visualizes face mesh and gaze direction ray.
    /// </summary>
    public class FaceGazeVisualizer : MonoBehaviour
    {
        [Header("Face Mesh Settings")]
        [SerializeField] private bool showFaceMesh = true;
        [SerializeField] private Material faceMeshMaterial;
        [SerializeField] private Color faceColor = new Color(1f, 1f, 0f);  // Bright Yellow
        [SerializeField] private float faceLandmarkScale = 0.08f;  // BIG landmarks
        
        [Header("Gaze Settings")]
        [SerializeField] private bool showGazeRay = true;
        [SerializeField] private Color gazeColor = new Color(1f, 0f, 1f); // Magenta
        [SerializeField] private float gazeRayLength = 4f;       // Long ray
        [SerializeField] private float gazeLineWidth = 0.04f;    // Very thick line
        
        [Header("Coordinate Mapping")]
        [SerializeField] private float depthScale = 1f;
        [SerializeField] private float horizontalScale = 3f;
        [SerializeField] private float verticalScale = 3f;
        [SerializeField] private Vector3 offset = new Vector3(0, 0, 1f);
        [Tooltip("Flip horizontally (mirror) - enable if face appears reversed")]
        [SerializeField] private bool flipHorizontal = true;
        
        // Public property for external control
        public bool FlipHorizontal { get => flipHorizontal; set => flipHorizontal = value; }
        
        [Header("Stability Settings")]
        [Tooltip("How long to keep showing face when detection is lost (seconds)")]
        [SerializeField] private float persistenceTime = 0.3f;
        [Tooltip("Smoothing factor for position updates (0 = no smoothing, 1 = very smooth)")]
        [Range(0f, 0.95f)]
        [SerializeField] private float positionSmoothing = 0.5f;
        
        // Key face landmark indices for simplified mesh visualization
        // Full face mesh has 468+ landmarks, we use a subset for performance
        private static readonly int[] KeyFaceLandmarks = new int[]
        {
            // Face contour
            10, 338, 297, 332, 284, 251, 389, 356, 454, 323, 361, 288, 
            397, 365, 379, 378, 400, 377, 152, 148, 176, 149, 150, 136,
            172, 58, 132, 93, 234, 127, 162, 21, 54, 103, 67, 109,
            // Eyes
            33, 133, 160, 144, 145, 153, 154, 155, 157, 158, 159, 163,
            362, 263, 387, 373, 374, 380, 381, 382, 384, 385, 386, 390,
            // Nose
            1, 2, 98, 327, 168,
            // Mouth
            61, 185, 40, 39, 37, 0, 267, 269, 270, 409, 291
        };
        
        private GameObject _faceContainer;
        private Dictionary<int, GameObject> _faceLandmarks = new Dictionary<int, GameObject>();
        private LineRenderer _gazeLineRenderer;
        
        // Persistence state
        private float _lastFaceDetectionTime;
        private FaceData _lastFaceData;
        private Dictionary<int, Vector3> _smoothedPositions = new Dictionary<int, Vector3>();
        
        private void Start()
        {
            // Create face container
            _faceContainer = new GameObject("FaceMesh");
            _faceContainer.transform.SetParent(transform);
            
            // Create default material if needed
            if (faceMeshMaterial == null)
            {
                faceMeshMaterial = CreateDefaultMaterial(faceColor);
            }
            
            // Create gaze line
            CreateGazeRay();
        }
        
        private void CreateGazeRay()
        {
            GameObject gazeObj = new GameObject("GazeRay");
            gazeObj.transform.SetParent(transform);
            
            _gazeLineRenderer = gazeObj.AddComponent<LineRenderer>();
            
            // Use Sprites/Default - always included in builds
            Shader shader = Shader.Find("Sprites/Default");
            if (shader == null) shader = Shader.Find("UI/Default");
            
            _gazeLineRenderer.material = new Material(shader);
            _gazeLineRenderer.material.color = gazeColor;
            _gazeLineRenderer.startWidth = gazeLineWidth;
            _gazeLineRenderer.endWidth = gazeLineWidth * 0.5f;
            _gazeLineRenderer.positionCount = 2;
            _gazeLineRenderer.useWorldSpace = true;
        }
        
        public void UpdateFace(FaceData faceData)
        {
            // When face is detected, update timestamp and store data
            if (faceData != null)
            {
                _lastFaceDetectionTime = Time.time;
                _lastFaceData = faceData;
            }
            
            // Check if we should still show the face (either detected or within persistence window)
            bool shouldShowFace = faceData != null || 
                                  (Time.time - _lastFaceDetectionTime < persistenceTime && _lastFaceData != null);
            
            if (!shouldShowFace)
            {
                if (_faceContainer != null)
                    _faceContainer.SetActive(false);
                if (_gazeLineRenderer != null)
                    _gazeLineRenderer.enabled = false;
                return;
            }
            
            // Use current data if available, otherwise use last known data
            FaceData dataToUse = faceData ?? _lastFaceData;
            
            if (_faceContainer != null)
                _faceContainer.SetActive(showFaceMesh);
            
            // Update face landmarks
            if (showFaceMesh && dataToUse.landmarks != null)
            {
                UpdateFaceLandmarks(dataToUse.landmarks);
            }
            
            // Update gaze ray
            if (showGazeRay && dataToUse.gaze != null)
            {
                UpdateGazeRay(dataToUse.gaze);
            }
        }
        
        private void UpdateFaceLandmarks(List<Landmark> landmarks)
        {
            foreach (int idx in KeyFaceLandmarks)
            {
                if (idx >= landmarks.Count) continue;
                
                Landmark lm = landmarks[idx];
                
                // Create landmark sphere if needed
                if (!_faceLandmarks.ContainsKey(idx))
                {
                    GameObject sphere = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                    sphere.name = $"FaceLandmark_{idx}";
                    sphere.transform.SetParent(_faceContainer.transform);
                    sphere.transform.localScale = Vector3.one * faceLandmarkScale;
                    sphere.GetComponent<Renderer>().material = faceMeshMaterial;
                    Destroy(sphere.GetComponent<Collider>());
                    _faceLandmarks[idx] = sphere;
                }
                
                // Calculate target position
                Vector3 targetPos = ConvertToUnityCoords(lm);
                
                // Apply smoothing if enabled
                Vector3 finalPos;
                if (positionSmoothing > 0 && _smoothedPositions.ContainsKey(idx))
                {
                    finalPos = Vector3.Lerp(targetPos, _smoothedPositions[idx], positionSmoothing);
                }
                else
                {
                    finalPos = targetPos;
                }
                
                // Store smoothed position and apply
                _smoothedPositions[idx] = finalPos;
                _faceLandmarks[idx].transform.position = finalPos;
            }
        }
        
        private void UpdateGazeRay(GazeData gaze)
        {
            // Null safety checks
            if (gaze == null || gaze.origin == null || gaze.direction == null)
            {
                if (_gazeLineRenderer != null)
                    _gazeLineRenderer.enabled = false;
                return;
            }
            
            if (_gazeLineRenderer == null) return;
            
            _gazeLineRenderer.enabled = true;
            
            // Convert origin to Unity coords
            Vector3 origin = ConvertToUnityCoords(new Landmark 
            { 
                x = gaze.origin.x, 
                y = gaze.origin.y, 
                z = gaze.origin.z 
            });
            
            // Direction needs adjustment for coordinate system
            // MediaPipe: Z negative is towards camera
            // Unity: Z positive is forward
            Vector3 direction = new Vector3(
                gaze.direction.x,
                -gaze.direction.y,  // Flip Y
                -gaze.direction.z   // Flip Z
            ).normalized;
            
            Vector3 endPoint = origin + direction * gazeRayLength;
            
            _gazeLineRenderer.SetPosition(0, origin);
            _gazeLineRenderer.SetPosition(1, endPoint);
        }
        
        private Vector3 ConvertToUnityCoords(Landmark lm)
        {
            // Apply horizontal flip if enabled (for mirror-mode webcam)
            float normalizedX = flipHorizontal ? (1f - lm.x) : lm.x;
            
            float x = (normalizedX - 0.5f) * horizontalScale;
            float y = -(lm.y - 0.5f) * verticalScale;
            float z = -lm.z * depthScale;
            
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
