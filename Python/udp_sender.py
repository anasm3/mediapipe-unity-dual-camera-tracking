"""
UDP Socket Server for streaming tracking data to Unity.
"""

import socket
import json
from typing import Dict, Any, Optional
import config


class UDPSender:
    """Handles UDP communication with Unity."""
    
    def __init__(self, host: str = None, port: int = None):
        """
        Initialize UDP socket.
        
        Args:
            host: Target host address (default from config)
            port: Target port (default from config)
        """
        self.host = host or config.UDP_HOST
        self.port = port or config.UDP_PORT
        self.socket = socket.socket(socket.AF_INET, socket.SOCK_DGRAM)
        
    def send(self, data: Dict[str, Any]) -> bool:
        """
        Send tracking data as JSON via UDP.
        
        Args:
            data: Dictionary containing tracking data
            
        Returns:
            True if sent successfully, False otherwise
        """
        try:
            json_data = json.dumps(data, separators=(',', ':'))  # Compact JSON
            self.socket.sendto(json_data.encode('utf-8'), (self.host, self.port))
            return True
        except Exception as e:
            print(f"[UDP] Send error: {e}")
            return False
    
    def close(self) -> None:
        """Close the UDP socket."""
        self.socket.close()


class TrackingDataPacket:
    """Helper class to structure tracking data for transmission."""
    
    @staticmethod
    def create(
        hands_data: Optional[list] = None,
        face_data: Optional[Dict] = None,
        timestamp: float = 0.0
    ) -> Dict[str, Any]:
        """
        Create a structured data packet for Unity.
        
        Args:
            hands_data: List of hand tracking data from HandTracker
            face_data: Face and gaze data from FaceGazeTracker
            timestamp: Frame timestamp
            
        Returns:
            Structured dictionary ready for JSON serialization
        """
        packet = {
            "timestamp": timestamp,
            "hands": hands_data or [],
            "face": face_data
        }
        return packet
