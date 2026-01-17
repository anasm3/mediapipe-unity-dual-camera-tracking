"""
Hand Tracker module using MediaPipe Hands.
Processes camera input and extracts 21 hand landmarks.
"""

import mediapipe as mp
import cv2
import numpy as np
from typing import Optional, List, Dict, Any
import config


class HandTracker:
    """Handles hand detection and landmark extraction using MediaPipe Hands."""
    
    # Hand landmark connections for visualization
    HAND_CONNECTIONS = [
        (0, 1), (1, 2), (2, 3), (3, 4),      # Thumb
        (0, 5), (5, 6), (6, 7), (7, 8),      # Index
        (0, 9), (9, 10), (10, 11), (11, 12), # Middle
        (0, 13), (13, 14), (14, 15), (15, 16), # Ring
        (0, 17), (17, 18), (18, 19), (19, 20), # Pinky
        (5, 9), (9, 13), (13, 17)            # Palm
    ]
    
    def __init__(self):
        """Initialize the MediaPipe Hands solution."""
        self.mp_hands = mp.solutions.hands
        self.mp_drawing = mp.solutions.drawing_utils
        self.mp_drawing_styles = mp.solutions.drawing_styles
        
        self.hands = self.mp_hands.Hands(
            static_image_mode=False,
            max_num_hands=config.HAND_MAX_NUM_HANDS,
            min_detection_confidence=config.HAND_MIN_DETECTION_CONFIDENCE,
            min_tracking_confidence=config.HAND_MIN_TRACKING_CONFIDENCE
        )
        
    def process(self, frame: np.ndarray) -> tuple[Optional[List[Dict[str, Any]]], np.ndarray]:
        """
        Process a frame and extract hand landmarks.
        
        Args:
            frame: BGR image from OpenCV
            
        Returns:
            Tuple of (landmarks_data, annotated_frame)
            landmarks_data: List of hand data dicts, or None if no hands detected
        """
        # Convert BGR to RGB for MediaPipe
        rgb_frame = cv2.cvtColor(frame, cv2.COLOR_BGR2RGB)
        results = self.hands.process(rgb_frame)
        
        annotated_frame = frame.copy()
        hands_data = []
        
        if results.multi_hand_landmarks:
            for idx, hand_landmarks in enumerate(results.multi_hand_landmarks):
                # Get handedness (left/right)
                handedness = "Unknown"
                if results.multi_handedness:
                    handedness = results.multi_handedness[idx].classification[0].label
                
                # Extract landmark data
                landmarks = []
                for i, landmark in enumerate(hand_landmarks.landmark):
                    landmarks.append({
                        "id": i,
                        "x": landmark.x,  # Normalized [0, 1]
                        "y": landmark.y,
                        "z": landmark.z   # Relative depth
                    })
                
                hands_data.append({
                    "handedness": handedness,
                    "landmarks": landmarks
                })
                
                # Draw landmarks on frame for debug visualization
                if config.SHOW_DEBUG_WINDOW:
                    self._draw_hand(annotated_frame, hand_landmarks)
        
        return hands_data if hands_data else None, annotated_frame
    
    def _draw_hand(self, frame: np.ndarray, hand_landmarks) -> None:
        """Draw hand skeleton on frame."""
        h, w, _ = frame.shape
        
        # Draw connections (lines)
        for connection in self.HAND_CONNECTIONS:
            start_idx, end_idx = connection
            start = hand_landmarks.landmark[start_idx]
            end = hand_landmarks.landmark[end_idx]
            
            start_point = (int(start.x * w), int(start.y * h))
            end_point = (int(end.x * w), int(end.y * h))
            
            cv2.line(frame, start_point, end_point, (255, 255, 255), 2)
        
        # Draw landmarks (circles)
        for landmark in hand_landmarks.landmark:
            cx, cy = int(landmark.x * w), int(landmark.y * h)
            cv2.circle(frame, (cx, cy), 5, (0, 255, 0), -1)
        
        # Draw bounding box
        x_coords = [lm.x for lm in hand_landmarks.landmark]
        y_coords = [lm.y for lm in hand_landmarks.landmark]
        
        min_x, max_x = int(min(x_coords) * w), int(max(x_coords) * w)
        min_y, max_y = int(min(y_coords) * h), int(max(y_coords) * h)
        
        padding = 20
        cv2.rectangle(frame, 
                      (min_x - padding, min_y - padding), 
                      (max_x + padding, max_y + padding), 
                      (255, 0, 255), 2)  # Pink bounding box
    
    def close(self) -> None:
        """Release resources."""
        self.hands.close()
