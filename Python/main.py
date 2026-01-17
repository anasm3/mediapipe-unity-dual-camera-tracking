"""
Main entry point for MediaPipe Multi-Camera Tracking.
Initializes cameras, tracking modules, and streams data to Unity.
"""

import cv2
import time
import sys
from typing import Optional

import config
from hand_tracker import HandTracker
from face_gaze_tracker import FaceGazeTracker
from udp_sender import UDPSender, TrackingDataPacket


class CameraManager:
    """Manages multiple camera inputs."""
    
    def __init__(self):
        self.hand_camera: Optional[cv2.VideoCapture] = None
        self.face_camera: Optional[cv2.VideoCapture] = None
        
    def initialize(self) -> bool:
        """
        Initialize both cameras.
        
        Returns:
            True if at least one camera is available
        """
        # Try to open hand camera
        self.hand_camera = cv2.VideoCapture(config.HAND_CAMERA_INDEX)
        if self.hand_camera.isOpened():
            self.hand_camera.set(cv2.CAP_PROP_FRAME_WIDTH, config.CAMERA_WIDTH)
            self.hand_camera.set(cv2.CAP_PROP_FRAME_HEIGHT, config.CAMERA_HEIGHT)
            print(f"[Camera] Hand camera (index {config.HAND_CAMERA_INDEX}) initialized")
        else:
            print(f"[Camera] Warning: Could not open hand camera (index {config.HAND_CAMERA_INDEX})")
            self.hand_camera = None
        
        # Try to open face camera
        self.face_camera = cv2.VideoCapture(config.FACE_CAMERA_INDEX)
        if self.face_camera.isOpened():
            self.face_camera.set(cv2.CAP_PROP_FRAME_WIDTH, config.CAMERA_WIDTH)
            self.face_camera.set(cv2.CAP_PROP_FRAME_HEIGHT, config.CAMERA_HEIGHT)
            print(f"[Camera] Face camera (index {config.FACE_CAMERA_INDEX}) initialized")
        else:
            print(f"[Camera] Warning: Could not open face camera (index {config.FACE_CAMERA_INDEX})")
            self.face_camera = None
        
        # Check if we have at least one camera
        if self.hand_camera is None and self.face_camera is None:
            print("[Camera] Error: No cameras available!")
            return False
        
        return True
    
    def read_frames(self):
        """
        Read frames from both cameras.
        
        Returns:
            Tuple of (hand_frame, face_frame) - either may be None
        """
        hand_frame = None
        face_frame = None
        
        if self.hand_camera:
            ret, hand_frame = self.hand_camera.read()
            if not ret:
                hand_frame = None
                
        if self.face_camera:
            ret, face_frame = self.face_camera.read()
            if not ret:
                face_frame = None
                
        return hand_frame, face_frame
    
    def release(self):
        """Release all camera resources."""
        if self.hand_camera:
            self.hand_camera.release()
        if self.face_camera:
            self.face_camera.release()


def main():
    """Main application loop."""
    print("=" * 50)
    print("MediaPipe Multi-Camera Tracking for Unity")
    print("=" * 50)
    print(f"UDP Target: {config.UDP_HOST}:{config.UDP_PORT}")
    print(f"Hand Camera: Index {config.HAND_CAMERA_INDEX}")
    print(f"Face Camera: Index {config.FACE_CAMERA_INDEX}")
    print("=" * 50)
    
    # Initialize components
    camera_manager = CameraManager()
    if not camera_manager.initialize():
        print("Failed to initialize cameras. Exiting.")
        sys.exit(1)
    
    hand_tracker = HandTracker()
    face_gaze_tracker = FaceGazeTracker()
    udp_sender = UDPSender()
    
    print(f"\n[Network] Streaming to {config.UDP_HOST}:{config.UDP_PORT}")
    print("[Info] Press 'Q' to quit\n")
    
    frame_count = 0
    start_time = time.time()
    
    try:
        while True:
            # Read frames from cameras
            hand_frame, face_frame = camera_manager.read_frames()
            
            hands_data = None
            face_data = None
            hand_debug_frame = None
            face_debug_frame = None
            
            # Process hand tracking
            if hand_frame is not None:
                hands_data, hand_debug_frame = hand_tracker.process(hand_frame)
            
            # Process face and gaze tracking
            if face_frame is not None:
                face_data, face_debug_frame = face_gaze_tracker.process(face_frame)
            
            # Create and send data packet
            timestamp = time.time() - start_time
            packet = TrackingDataPacket.create(hands_data, face_data, timestamp)
            udp_sender.send(packet)
            
            # Show debug windows
            if config.SHOW_DEBUG_WINDOW:
                if hand_debug_frame is not None:
                    scaled = cv2.resize(hand_debug_frame, None, 
                                       fx=config.DEBUG_WINDOW_SCALE, 
                                       fy=config.DEBUG_WINDOW_SCALE)
                    cv2.imshow("Hand Tracking", scaled)
                
                if face_debug_frame is not None:
                    scaled = cv2.resize(face_debug_frame, None, 
                                       fx=config.DEBUG_WINDOW_SCALE, 
                                       fy=config.DEBUG_WINDOW_SCALE)
                    cv2.imshow("Face & Gaze Tracking", scaled)
            
            # Calculate and display FPS
            frame_count += 1
            if frame_count % 30 == 0:
                elapsed = time.time() - start_time
                fps = frame_count / elapsed
                print(f"\r[FPS] {fps:.1f}  |  Hands: {len(hands_data) if hands_data else 0}  |  Face: {'Yes' if face_data else 'No'}", end="")
            
            # Check for quit
            key = cv2.waitKey(1) & 0xFF
            if key == ord('q') or key == ord('Q'):
                print("\n\n[Info] Quit requested. Shutting down...")
                break
                
    except KeyboardInterrupt:
        print("\n\n[Info] Interrupted. Shutting down...")
    finally:
        # Cleanup
        camera_manager.release()
        hand_tracker.close()
        face_gaze_tracker.close()
        udp_sender.close()
        cv2.destroyAllWindows()
        print("[Info] Cleanup complete.")


if __name__ == "__main__":
    main()
