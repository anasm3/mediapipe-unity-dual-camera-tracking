"""
Face and Gaze Tracker module using MediaPipe Face Mesh.
Processes camera input, extracts face landmarks, and estimates gaze direction.
"""

import mediapipe as mp
import cv2
import numpy as np
from typing import Optional, Dict, Any, Tuple
import config


class FaceGazeTracker:
    """Handles face detection, landmark extraction, and gaze estimation using MediaPipe Face Mesh."""
    
    def __init__(self):
        """Initialize the MediaPipe Face Mesh solution."""
        self.mp_face_mesh = mp.solutions.face_mesh
        self.mp_drawing = mp.solutions.drawing_utils
        self.mp_drawing_styles = mp.solutions.drawing_styles
        
        self.face_mesh = self.mp_face_mesh.FaceMesh(
            static_image_mode=False,
            max_num_faces=config.FACE_MAX_NUM_FACES,
            refine_landmarks=config.FACE_REFINE_LANDMARKS,  # Enables iris landmarks
            min_detection_confidence=config.FACE_MIN_DETECTION_CONFIDENCE,
            min_tracking_confidence=config.FACE_MIN_TRACKING_CONFIDENCE
        )
        
        # Approximate 3D model points for pose estimation
        self.model_points = np.array([
            (0.0, 0.0, 0.0),             # Nose tip
            (0.0, -330.0, -65.0),        # Chin
            (-225.0, 170.0, -135.0),     # Left eye left corner
            (225.0, 170.0, -135.0),      # Right eye right corner
            (-150.0, -150.0, -125.0),    # Left mouth corner
            (150.0, -150.0, -125.0)      # Right mouth corner
        ], dtype=np.float64)
        
        # Landmark indices corresponding to model points
        self.landmark_indices = [1, 152, 33, 263, 61, 291]
        
    def process(self, frame: np.ndarray) -> tuple[Optional[Dict[str, Any]], np.ndarray]:
        """
        Process a frame and extract face landmarks with gaze estimation.
        
        Args:
            frame: BGR image from OpenCV
            
        Returns:
            Tuple of (face_data, annotated_frame)
            face_data: Dict with face landmarks and gaze vector, or None if no face detected
        """
        h, w, _ = frame.shape
        rgb_frame = cv2.cvtColor(frame, cv2.COLOR_BGR2RGB)
        results = self.face_mesh.process(rgb_frame)
        
        annotated_frame = frame.copy()
        face_data = None
        
        if results.multi_face_landmarks:
            face_landmarks = results.multi_face_landmarks[0]  # Use first face
            
            # Extract all landmarks
            landmarks = []
            for i, landmark in enumerate(face_landmarks.landmark):
                landmarks.append({
                    "id": i,
                    "x": landmark.x,
                    "y": landmark.y,
                    "z": landmark.z
                })
            
            # Calculate gaze direction
            gaze_vector, gaze_origin = self._estimate_gaze(face_landmarks, w, h)
            
            # Get iris positions if available (refined landmarks enabled)
            left_iris = None
            right_iris = None
            if config.FACE_REFINE_LANDMARKS and len(face_landmarks.landmark) > 468:
                left_iris = self._get_iris_center(face_landmarks, config.LEFT_IRIS_INDICES)
                right_iris = self._get_iris_center(face_landmarks, config.RIGHT_IRIS_INDICES)
            
            face_data = {
                "landmarks": landmarks,
                "gaze": {
                    "origin": {
                        "x": gaze_origin[0] / w,  # Normalize
                        "y": gaze_origin[1] / h,
                        "z": 0.0
                    },
                    "direction": {
                        "x": float(gaze_vector[0]),
                        "y": float(gaze_vector[1]),
                        "z": float(gaze_vector[2])
                    }
                }
            }
            
            if left_iris:
                face_data["left_iris"] = left_iris
            if right_iris:
                face_data["right_iris"] = right_iris
            
            # Draw visualization
            if config.SHOW_DEBUG_WINDOW:
                self._draw_face(annotated_frame, face_landmarks, gaze_origin, gaze_vector)
        
        return face_data, annotated_frame
    
    def _estimate_gaze(self, face_landmarks, img_w: int, img_h: int) -> Tuple[np.ndarray, Tuple[int, int]]:
        """
        Estimate gaze direction using head pose and eye landmarks.
        
        Returns:
            Tuple of (normalized_gaze_vector, gaze_origin_pixel)
        """
        # Get 2D image points for pose estimation
        image_points = np.array([
            self._landmark_to_pixel(face_landmarks.landmark[idx], img_w, img_h)
            for idx in self.landmark_indices
        ], dtype=np.float64)
        
        # Camera matrix (approximate)
        focal_length = img_w
        center = (img_w / 2, img_h / 2)
        camera_matrix = np.array([
            [focal_length, 0, center[0]],
            [0, focal_length, center[1]],
            [0, 0, 1]
        ], dtype=np.float64)
        
        dist_coeffs = np.zeros((4, 1))
        
        # Solve PnP for head pose
        success, rotation_vector, translation_vector = cv2.solvePnP(
            self.model_points,
            image_points,
            camera_matrix,
            dist_coeffs,
            flags=cv2.SOLVEPNP_ITERATIVE
        )
        
        if not success:
            # Default forward gaze if pose estimation fails
            nose = face_landmarks.landmark[config.NOSE_TIP_INDEX]
            return np.array([0.0, 0.0, -1.0]), (int(nose.x * img_w), int(nose.y * img_h))
        
        # Convert rotation vector to rotation matrix
        rotation_matrix, _ = cv2.Rodrigues(rotation_vector)
        
        # Gaze direction is the forward vector of the head pose
        # In OpenCV, forward is -Z
        gaze_direction = rotation_matrix @ np.array([0, 0, -1])
        
        # Normalize
        gaze_direction = gaze_direction / np.linalg.norm(gaze_direction)
        
        # Gaze origin at nose tip
        nose = face_landmarks.landmark[config.NOSE_TIP_INDEX]
        gaze_origin = (int(nose.x * img_w), int(nose.y * img_h))
        
        return gaze_direction, gaze_origin
    
    def _landmark_to_pixel(self, landmark, img_w: int, img_h: int) -> Tuple[float, float]:
        """Convert normalized landmark to pixel coordinates."""
        return (landmark.x * img_w, landmark.y * img_h)
    
    def _get_iris_center(self, face_landmarks, iris_indices: list) -> Dict[str, float]:
        """Get the center of the iris from iris landmark indices."""
        x_sum = y_sum = z_sum = 0.0
        for idx in iris_indices:
            lm = face_landmarks.landmark[idx]
            x_sum += lm.x
            y_sum += lm.y
            z_sum += lm.z
        
        n = len(iris_indices)
        return {
            "x": x_sum / n,
            "y": y_sum / n,
            "z": z_sum / n
        }
    
    def _draw_face(self, frame: np.ndarray, face_landmarks, gaze_origin: Tuple[int, int], gaze_vector: np.ndarray) -> None:
        """Draw face mesh and gaze ray on frame."""
        h, w, _ = frame.shape
        
        # Draw face mesh tesselation (cyan)
        self.mp_drawing.draw_landmarks(
            image=frame,
            landmark_list=face_landmarks,
            connections=self.mp_face_mesh.FACEMESH_TESSELATION,
            landmark_drawing_spec=None,
            connection_drawing_spec=mp.solutions.drawing_utils.DrawingSpec(
                color=(255, 255, 0),  # Cyan in BGR
                thickness=1
            )
        )
        
        # Draw gaze ray (magenta)
        gaze_length = 200  # pixels
        end_point = (
            int(gaze_origin[0] + gaze_vector[0] * gaze_length),
            int(gaze_origin[1] - gaze_vector[1] * gaze_length)  # Flip Y for screen coords
        )
        cv2.line(frame, gaze_origin, end_point, (255, 0, 255), 3)  # Magenta
        
        # Draw gaze origin circle
        cv2.circle(frame, gaze_origin, 5, (255, 0, 255), -1)
    
    def close(self) -> None:
        """Release resources."""
        self.face_mesh.close()
