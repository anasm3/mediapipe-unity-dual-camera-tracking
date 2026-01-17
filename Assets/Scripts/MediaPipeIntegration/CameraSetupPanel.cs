using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace MediaPipeIntegration
{
    /// <summary>
    /// UI-based Camera Setup Panel - Designed to be set up in the Editor.
    /// Attach to a Canvas prefab with the required UI elements.
    /// 
    /// Required UI elements (assign in Inspector):
    /// - Camera list content (parent for camera options)
    /// - Camera option prefab template
    /// - Apply button
    /// - Close button (optional)
    /// </summary>
    public class CameraSetupPanel : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private DualCameraMediaPipeProvider dualCameraProvider;
        
        [Header("UI Elements")]
        [Tooltip("Parent transform where camera options will be instantiated")]
        [SerializeField] private Transform cameraListContent;
        [Tooltip("Prefab for each camera option (should have RawImage + Toggle)")]
        [SerializeField] private GameObject cameraOptionPrefab;
        [Tooltip("Button to apply selection and start tracking")]
        [SerializeField] private Button applyButton;
        [Tooltip("Button to close without applying (optional)")]
        [SerializeField] private Button closeButton;
        [Tooltip("Text showing current status")]
        [SerializeField] private Text statusText;
        
        [Header("Settings")]
        [SerializeField] private bool showOnStart = true;
        public bool ShowOnStart => showOnStart;
        [SerializeField] private int previewWidth = 320;
        [SerializeField] private int previewHeight = 240;
        
        // Camera selection state
        private int _selectedCamera1 = 0;
        private int _selectedCamera2 = 1;
        private List<WebCamTexture> _previewTextures = new List<WebCamTexture>();
        private List<CameraOptionUI> _cameraOptions = new List<CameraOptionUI>();
        private WebCamDevice[] _devices;
        private bool _isInitialized = false;
        
        private void Start()
        {
            if (dualCameraProvider == null)
                dualCameraProvider = FindObjectOfType<DualCameraMediaPipeProvider>();
            
            // Setup button listeners
            if (applyButton != null)
                applyButton.onClick.AddListener(OnApplyClicked);
            if (closeButton != null)
                closeButton.onClick.AddListener(OnCloseClicked);
            
            if (showOnStart)
            {
                OpenPanel();
            }
            else
            {
                gameObject.SetActive(false);
            }
        }
        
        public void OpenPanel()
        {
            gameObject.SetActive(true);
            _devices = WebCamTexture.devices;
            
            if (_devices.Length == 0)
            {
                SetStatus("No cameras found!");
                return;
            }
            
            SetStatus($"Found {_devices.Length} camera(s). Select cameras for Hand and Face tracking.");
            StartCoroutine(InitializeCameras());
        }
        
        private IEnumerator InitializeCameras()
        {
            // Clear existing options
            foreach (var opt in _cameraOptions)
            {
                if (opt != null && opt.gameObject != null)
                    Destroy(opt.gameObject);
            }
            _cameraOptions.Clear();
            StopAllPreviews();
            
            // Create option for each camera
            for (int i = 0; i < _devices.Length; i++)
            {
                yield return StartCoroutine(CreateCameraOption(i));
            }
            
            _isInitialized = true;
            
            // Auto-select first two cameras
            if (_devices.Length >= 1) SetCamera1Selection(0);
            if (_devices.Length >= 2) SetCamera2Selection(1);
        }
        
        private IEnumerator CreateCameraOption(int index)
        {
            if (cameraOptionPrefab == null || cameraListContent == null)
            {
                Debug.LogError("[CameraSetupPanel] Missing prefab or content parent!");
                yield break;
            }
            
            // Instantiate prefab
            GameObject optionObj = Instantiate(cameraOptionPrefab, cameraListContent);
            CameraOptionUI optionUI = optionObj.GetComponent<CameraOptionUI>();
            
            if (optionUI == null)
            {
                optionUI = optionObj.AddComponent<CameraOptionUI>();
            }
            
            // Start camera
            WebCamTexture tex = new WebCamTexture(_devices[index].name, previewWidth, previewHeight);
            tex.Play();
            _previewTextures.Add(tex);
            
            // Wait for camera to initialize
            float timeout = 5f;
            float elapsed = 0f;
            while (!tex.didUpdateThisFrame && elapsed < timeout)
            {
                elapsed += Time.deltaTime;
                yield return null;
            }
            
            // Setup option UI
            optionUI.Initialize(index, _devices[index].name, tex, 
                () => SetCamera1Selection(index),
                () => SetCamera2Selection(index));
            
            _cameraOptions.Add(optionUI);
        }
        
        private void SetCamera1Selection(int index)
        {
            _selectedCamera1 = index;
            UpdateSelectionUI();
        }
        
        private void SetCamera2Selection(int index)
        {
            _selectedCamera2 = index;
            UpdateSelectionUI();
        }
        
        private void UpdateSelectionUI()
        {
            foreach (var opt in _cameraOptions)
            {
                if (opt != null)
                {
                    opt.SetSelection(
                        opt.CameraIndex == _selectedCamera1,
                        opt.CameraIndex == _selectedCamera2
                    );
                }
            }
            
            SetStatus($"Camera 1 (Hands): {_devices[_selectedCamera1].name}\n" +
                      $"Camera 2 (Face): {_devices[_selectedCamera2].name}");
        }
        
        private void OnApplyClicked()
        {
            StopAllPreviews();
            
            // Apply selection to provider
            if (dualCameraProvider != null)
            {
                dualCameraProvider.SetCameraIndices(_selectedCamera1, _selectedCamera2);
                dualCameraProvider.Initialize();
            }
            
            gameObject.SetActive(false);
        }
        
        private void OnCloseClicked()
        {
            StopAllPreviews();
            gameObject.SetActive(false);
        }
        
        private void StopAllPreviews()
        {
            foreach (var tex in _previewTextures)
            {
                if (tex != null && tex.isPlaying)
                {
                    tex.Stop();
                    Destroy(tex);
                }
            }
            _previewTextures.Clear();
        }
        
        private void SetStatus(string message)
        {
            if (statusText != null)
                statusText.text = message;
        }
        
        private void OnDestroy()
        {
            StopAllPreviews();
        }
    }
}

