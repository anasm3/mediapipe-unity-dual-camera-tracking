using UnityEngine;

namespace MediaPipeIntegration
{
    /// <summary>
    /// Sets up the camera for a good view of hand-cube interactions.
    /// Attach to the Main Camera.
    /// </summary>
    public class CameraSetup : MonoBehaviour
    {
        [Header("Camera Position")]
        [SerializeField] private Vector3 cameraPosition = new Vector3(1.5f, 0.5f, -0.5f);
        [SerializeField] private Vector3 lookAtPoint = new Vector3(0, -0.3f, 1f);
        
        [Header("Background")]
        [SerializeField] private Color backgroundColor = new Color(0.7f, 0.8f, 0.9f); // Light blue sky
        
        private void Start()
        {
            SetupCamera();
        }
        
        private void SetupCamera()
        {
            // Position camera for side-angled view
            transform.position = cameraPosition;
            transform.LookAt(lookAtPoint);
            
            // Set background color
            Camera cam = GetComponent<Camera>();
            if (cam != null)
            {
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = backgroundColor;
            }
        }
        
        /// <summary>
        /// Call this to reset camera to default position.
        /// </summary>
        public void ResetCamera()
        {
            SetupCamera();
        }
        
        #if UNITY_EDITOR
        private void OnValidate()
        {
            // Update in editor when values change
            if (Application.isPlaying)
            {
                SetupCamera();
            }
        }
        #endif
    }
}
