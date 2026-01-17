using System;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using UnityEngine;

namespace MediaPipeIntegration
{
    /// <summary>
    /// UDP Receiver that listens for tracking data from the Python MediaPipe application.
    /// Runs on a separate thread to avoid blocking the main Unity thread.
    /// </summary>
    public class UDPReceiver : MonoBehaviour
    {
        [Header("Network Settings")]
        [SerializeField] private int listenPort = 5052;
        
        [Header("Debug")]
        [SerializeField] private bool logReceivedData = false;
        
        // Events for notifying other components
        public event Action<TrackingPacket> OnTrackingDataReceived;
        
        // Thread-safe data access
        private TrackingPacket _latestPacket;
        private readonly object _lock = new object();
        private bool _hasNewData = false;
        
        // Network components
        private UdpClient _udpClient;
        private Thread _receiveThread;
        private bool _isRunning = false;
        
        // Statistics
        private int _packetsReceived = 0;
        private bool _hasReceivedRecently = false;
        private float _connectionCheckTimer = 0f;
        
        public TrackingPacket LatestPacket
        {
            get
            {
                lock (_lock)
                {
                    return _latestPacket;
                }
            }
        }
        
        public bool IsConnected => _isRunning && _hasReceivedRecently;
        public int PacketsReceived => _packetsReceived;
        
        private void Start()
        {
            StartReceiving();
        }
        
        private void OnDestroy()
        {
            StopReceiving();
        }
        
        private void OnApplicationQuit()
        {
            StopReceiving();
        }
        
        private void Update()
        {
            // Check for new data and invoke events on main thread
            if (_hasNewData)
            {
                TrackingPacket packet;
                lock (_lock)
                {
                    packet = _latestPacket;
                    _hasNewData = false;
                }
                
                OnTrackingDataReceived?.Invoke(packet);
            }
        }
        
        public void StartReceiving()
        {
            if (_isRunning) return;
            
            // Clean up any existing socket first
            StopReceiving();
            
            try
            {
                _udpClient = new UdpClient();
                _udpClient.Client.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.ReuseAddress, true);
                _udpClient.Client.Bind(new IPEndPoint(IPAddress.Any, listenPort));
                
                _isRunning = true;
                
                _receiveThread = new Thread(ReceiveLoop)
                {
                    IsBackground = true
                };
                _receiveThread.Start();
                
                Debug.Log($"[UDPReceiver] Listening on port {listenPort}");
            }
            catch (Exception e)
            {
                Debug.LogError($"[UDPReceiver] Failed to start: {e.Message}");
                _isRunning = false;
            }
        }
        
        public void StopReceiving()
        {
            _isRunning = false;
            
            try
            {
                _udpClient?.Close();
                _udpClient?.Dispose();
            }
            catch { }
            _udpClient = null;
            
            if (_receiveThread != null && _receiveThread.IsAlive)
            {
                _receiveThread.Join(500);
                if (_receiveThread.IsAlive)
                {
                    _receiveThread.Abort();
                }
            }
            _receiveThread = null;
        }
        
        private void ReceiveLoop()
        {
            IPEndPoint remoteEndPoint = new IPEndPoint(IPAddress.Any, 0);
            
            while (_isRunning)
            {
                try
                {
                    // This blocks until data is received
                    byte[] data = _udpClient.Receive(ref remoteEndPoint);
                    string json = Encoding.UTF8.GetString(data);
                    
                    if (logReceivedData)
                    {
                        Debug.Log($"[UDPReceiver] Received: {json.Substring(0, Math.Min(200, json.Length))}...");
                    }
                    
                    // Parse JSON
                    TrackingPacket packet = JsonUtility.FromJson<TrackingPacket>(json);
                    
                    if (packet != null)
                    {
                        lock (_lock)
                        {
                            _latestPacket = packet;
                            _hasNewData = true;
                        }
                        
                        _packetsReceived++;
                        _hasReceivedRecently = true;
                    }
                }
                catch (SocketException)
                {
                    // Expected when stopping
                    if (_isRunning)
                    {
                        Debug.LogWarning("[UDPReceiver] Socket exception during receive");
                    }
                }
                catch (Exception e)
                {
                    if (_isRunning)
                    {
                        Debug.LogError($"[UDPReceiver] Error: {e.Message}");
                    }
                }
            }
        }
    }
}
