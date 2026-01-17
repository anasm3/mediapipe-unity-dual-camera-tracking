"""
Configuration settings for MediaPipe Multi-Camera Tracking.
"""

# Camera indices (adjust based on your system)
HAND_CAMERA_INDEX = 0      # Camera 1: Downward-facing for hands
FACE_CAMERA_INDEX = 1      # Camera 2: Forward-facing for face/body

# Camera resolution
CAMERA_WIDTH = 640
CAMERA_HEIGHT = 480

# Network settings
UDP_HOST = "127.0.0.1"
UDP_PORT = 5052

# MediaPipe Hand Tracking settings
HAND_MAX_NUM_HANDS = 2
HAND_MIN_DETECTION_CONFIDENCE = 0.7
HAND_MIN_TRACKING_CONFIDENCE = 0.5

# MediaPipe Face Mesh settings
FACE_MAX_NUM_FACES = 1
FACE_MIN_DETECTION_CONFIDENCE = 0.7
FACE_MIN_TRACKING_CONFIDENCE = 0.5
FACE_REFINE_LANDMARKS = True  # Enables iris tracking for gaze estimation

# Visualization settings (for debug window)
SHOW_DEBUG_WINDOW = True
DEBUG_WINDOW_SCALE = 0.5

# Gaze estimation parameters
# Indices for key facial landmarks used in gaze calculation
LEFT_EYE_INDICES = [33, 133, 160, 144, 145, 153, 154, 155, 157, 158, 159, 163]
RIGHT_EYE_INDICES = [362, 263, 387, 373, 374, 380, 381, 382, 384, 385, 386, 390]
LEFT_IRIS_INDICES = [468, 469, 470, 471, 472]
RIGHT_IRIS_INDICES = [473, 474, 475, 476, 477]
NOSE_TIP_INDEX = 1
