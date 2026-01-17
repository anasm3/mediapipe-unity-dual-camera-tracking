using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace MediaPipeIntegration
{
    /// <summary>
    /// Simple camera diagnostic tool to debug WebCamTexture issues.
    /// Add this to a GameObject to test camera access.
    /// </summary>
    public class CameraDiagnostics : MonoBehaviour
    {
        [Header("Test Settings")]
        [SerializeField] private bool autoStartTest = false; // Set to false to avoid conflict with DualCameraProvider
        [SerializeField] private int testCameraIndex = 0;
        
        [Header("Resolution Options")]
        [SerializeField] private int requestWidth = 640;
        [SerializeField] private int requestHeight = 480;
        [SerializeField] private int requestFPS = 30;
        
        private WebCamTexture _testTexture;
        private List<string> _logMessages = new List<string>();
        private Vector2 _scrollPos;
        private bool _testRunning = false;
        private float _frameCount = 0;
        private float _fps = 0;
        private float _lastFpsTime;
        
        private void Start()
        {
            if (autoStartTest)
            {
                StartCoroutine(RunDiagnostics());
            }
        }
        
        private void Log(string msg)
        {
            string timestamped = $"[{Time.time:F2}] {msg}";
            _logMessages.Add(timestamped);
            Debug.Log($"[CameraDiag] {msg}");
            
            // Keep log manageable
            if (_logMessages.Count > 50)
            {
                _logMessages.RemoveAt(0);
            }
        }
        
        private IEnumerator RunDiagnostics()
        {
            _testRunning = true;
            Log("=== CAMERA DIAGNOSTICS STARTING ===");
            Log($"Platform: {Application.platform}");
            Log($"Unity Version: {Application.unityVersion}");
            
            // Step 1: List all cameras
            Log("");
            Log("--- STEP 1: Detecting Cameras ---");
            WebCamDevice[] devices = WebCamTexture.devices;
            Log($"WebCamTexture.devices count: {devices.Length}");
            
            if (devices.Length == 0)
            {
                Log("ERROR: No cameras detected by Unity!");
                Log("Possible causes:");
                Log("  - Camera drivers not installed");
                Log("  - Camera in use by another app");
                Log("  - Unity needs restart");
                _testRunning = false;
                yield break;
            }
            
            for (int i = 0; i < devices.Length; i++)
            {
                var d = devices[i];
                Log($"  Camera [{i}]: \"{d.name}\"");
                Log($"    Kind: {d.kind}");
                Log($"    IsFrontFacing: {d.isFrontFacing}");
                
                // List available resolutions if any
                if (d.availableResolutions != null && d.availableResolutions.Length > 0)
                {
                    Log($"    Resolutions: {d.availableResolutions.Length} available");
                    foreach (var res in d.availableResolutions)
                    {
                        Log($"      - {res.width}x{res.height} @ {res.refreshRate}Hz");
                    }
                }
                else
                {
                    Log($"    Resolutions: Not reported by device");
                }
            }
            
            yield return new WaitForSeconds(0.5f);
            
            // Step 2: Try to open test camera
            Log("");
            Log($"--- STEP 2: Testing Camera [{testCameraIndex}] ---");
            
            if (testCameraIndex >= devices.Length)
            {
                Log($"ERROR: Camera index {testCameraIndex} out of range!");
                _testRunning = false;
                yield break;
            }
            
            string camName = devices[testCameraIndex].name;
            Log($"Opening camera: \"{camName}\"");
            Log($"Requesting: {requestWidth}x{requestHeight} @ {requestFPS}fps");
            
            // Try different methods to create the texture
            Log("");
            Log("Method 1: Using device name with resolution...");
            try
            {
                _testTexture = new WebCamTexture(camName, requestWidth, requestHeight, requestFPS);
                Log($"  Created WebCamTexture");
                Log($"  Initial size: {_testTexture.width}x{_testTexture.height}");
                
                _testTexture.Play();
                Log($"  Called Play()");
                Log($"  isPlaying: {_testTexture.isPlaying}");
            }
            catch (System.Exception e)
            {
                Log($"  EXCEPTION: {e.Message}");
            }
            
            yield return new WaitForSeconds(0.5f);
            
            // Step 3: Wait and check initialization
            Log("");
            Log("--- STEP 3: Waiting for Frames ---");
            
            float timeout = 10f;
            float elapsed = 0f;
            bool gotFrame = false;
            
            while (elapsed < timeout && !gotFrame)
            {
                if (_testTexture != null)
                {
                    Log($"  t={elapsed:F1}s: isPlaying={_testTexture.isPlaying}, " +
                        $"didUpdate={_testTexture.didUpdateThisFrame}, " +
                        $"size={_testTexture.width}x{_testTexture.height}");
                    
                    if (_testTexture.didUpdateThisFrame)
                    {
                        gotFrame = true;
                        Log($"  SUCCESS: Got first frame!");
                    }
                    else if (_testTexture.width > 100)
                    {
                        // Some cameras report size before updating
                        gotFrame = true;
                        Log($"  SUCCESS: Texture has valid size!");
                    }
                }
                
                elapsed += 1f;
                yield return new WaitForSeconds(1f);
            }
            
            Log("");
            if (gotFrame)
            {
                Log("=== CAMERA TEST PASSED ===");
                Log($"Final size: {_testTexture.width}x{_testTexture.height}");
                Log("Camera is working! The issue may be in the UI display code.");
                _lastFpsTime = Time.time;
            }
            else
            {
                Log("=== CAMERA TEST FAILED ===");
                Log("Camera did not provide frames within timeout.");
                Log("");
                Log("Troubleshooting:");
                Log("1. Close ALL other apps that might use the camera");
                Log("2. Try unplugging and replugging the camera");
                Log("3. Check Windows Camera Privacy Settings");
                Log("4. Try running as Administrator");
                Log("5. Update camera drivers");
                
                if (_testTexture != null)
                {
                    _testTexture.Stop();
                    Destroy(_testTexture);
                    _testTexture = null;
                }
            }
            
            _testRunning = false;
        }
        
        private void Update()
        {
            // Count FPS when texture is working
            if (_testTexture != null && _testTexture.didUpdateThisFrame)
            {
                _frameCount++;
            }
            
            if (Time.time - _lastFpsTime >= 1f)
            {
                _fps = _frameCount;
                _frameCount = 0;
                _lastFpsTime = Time.time;
            }
        }
        
        private void OnGUI()
        {
            float width = 500;
            float height = Screen.height - 40;
            
            GUILayout.BeginArea(new Rect(10, 10, width, height));
            GUI.Box(new Rect(0, 0, width, height), "");
            
            GUILayout.BeginVertical();
            GUILayout.Space(5);
            
            GUILayout.Label("<b>Camera Diagnostics</b>", new GUIStyle(GUI.skin.label) { richText = true, fontSize = 18 });
            
            GUILayout.Space(5);
            
            // Camera preview
            if (_testTexture != null && _testTexture.isPlaying)
            {
                GUILayout.Label($"Preview ({_testTexture.width}x{_testTexture.height}) - FPS: {_fps}");
                GUILayout.Box(_testTexture, GUILayout.Width(320), GUILayout.Height(240));
            }
            else
            {
                GUILayout.Box("No Camera Preview", GUILayout.Width(320), GUILayout.Height(240));
            }
            
            GUILayout.Space(10);
            
            // Test controls
            GUILayout.BeginHorizontal();
            if (GUILayout.Button(_testRunning ? "Testing..." : "Run Test", GUILayout.Width(100)))
            {
                if (!_testRunning)
                {
                    StopCamera();
                    _logMessages.Clear();
                    StartCoroutine(RunDiagnostics());
                }
            }
            
            GUILayout.Label($"Camera Index: {testCameraIndex}");
            if (GUILayout.Button("-", GUILayout.Width(30)))
            {
                testCameraIndex = Mathf.Max(0, testCameraIndex - 1);
            }
            if (GUILayout.Button("+", GUILayout.Width(30)))
            {
                testCameraIndex++;
            }
            GUILayout.EndHorizontal();
            
            GUILayout.Space(10);
            
            // Log
            GUILayout.Label("Diagnostic Log:");
            _scrollPos = GUILayout.BeginScrollView(_scrollPos, GUILayout.Height(height - 400));
            foreach (var msg in _logMessages)
            {
                GUILayout.Label(msg, new GUIStyle(GUI.skin.label) { fontSize = 11, wordWrap = true });
            }
            GUILayout.EndScrollView();
            
            GUILayout.EndVertical();
            GUILayout.EndArea();
        }
        
        private void StopCamera()
        {
            if (_testTexture != null)
            {
                _testTexture.Stop();
                Destroy(_testTexture);
                _testTexture = null;
            }
        }
        
        private void OnDestroy()
        {
            StopCamera();
        }
    }
}
