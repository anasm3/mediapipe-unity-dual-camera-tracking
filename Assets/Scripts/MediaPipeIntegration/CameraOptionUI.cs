using UnityEngine;
using UnityEngine.UI;

namespace MediaPipeIntegration
{
    /// <summary>
    /// UI component for a single camera option in the list.
    /// Used by CameraSetupPanel for each detected camera.
    /// </summary>
    public class CameraOptionUI : MonoBehaviour
    {
        [Header("UI Elements")]
        [SerializeField] private RawImage previewImage;
        [SerializeField] private Text cameraNameText;
        [SerializeField] private Button selectAsCamera1Button;
        [SerializeField] private Button selectAsCamera2Button;
        [SerializeField] private Image camera1Indicator;
        [SerializeField] private Image camera2Indicator;
        
        public int CameraIndex { get; private set; }
        
        private System.Action _onSelectCamera1;
        private System.Action _onSelectCamera2;
        
        public void Initialize(int index, string cameraName, WebCamTexture texture,
                               System.Action onSelectCamera1, System.Action onSelectCamera2)
        {
            CameraIndex = index;
            _onSelectCamera1 = onSelectCamera1;
            _onSelectCamera2 = onSelectCamera2;
            
            // Find components if not assigned
            if (previewImage == null) previewImage = GetComponentInChildren<RawImage>();
            if (cameraNameText == null) cameraNameText = GetComponentInChildren<Text>();
            
            // Set preview
            if (previewImage != null && texture != null)
            {
                previewImage.texture = texture;
            }
            
            // Set name
            if (cameraNameText != null)
            {
                cameraNameText.text = $"[{index}] {cameraName}";
            }
            
            // Setup buttons
            if (selectAsCamera1Button != null)
                selectAsCamera1Button.onClick.AddListener(() => _onSelectCamera1?.Invoke());
            if (selectAsCamera2Button != null)
                selectAsCamera2Button.onClick.AddListener(() => _onSelectCamera2?.Invoke());
        }
        
        public void SetSelection(bool isCamera1, bool isCamera2)
        {
            // Show/hide indicators
            if (camera1Indicator != null)
                camera1Indicator.gameObject.SetActive(isCamera1);
            if (camera2Indicator != null)
                camera2Indicator.gameObject.SetActive(isCamera2);
            
            // Update button colors
            if (selectAsCamera1Button != null)
            {
                var colors = selectAsCamera1Button.colors;
                colors.normalColor = isCamera1 ? Color.green : Color.white;
                selectAsCamera1Button.colors = colors;
            }
            if (selectAsCamera2Button != null)
            {
                var colors = selectAsCamera2Button.colors;
                colors.normalColor = isCamera2 ? Color.cyan : Color.white;
                selectAsCamera2Button.colors = colors;
            }
        }
    }
}
