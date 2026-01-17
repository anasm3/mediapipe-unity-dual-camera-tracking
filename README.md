# MediaPipe Unity Dual-Camera Tracking

A Unity project that integrates Google MediaPipe for real-time hand and face tracking using dual cameras.

## Features

- **Dual Camera Support**: Use two cameras simultaneously on Windows (one for hands, one for face)
- **Hand Tracking**: 21-landmark hand detection with physics-enabled visualization
- **Face Tracking**: 468-landmark face mesh with gaze direction estimation
- **Camera Selection Wizard**: Easy-to-use UI for selecting and previewing cameras
- **Cross-Platform**: Supports Windows and Android
- **Persistence & Smoothing**: Reduces flickering and jitter in detection results

## Platform Support

| Platform | Dual Camera | Single Camera |
|----------|-------------|---------------|
| Windows  | ✅          | ✅            |
| Android  | ❌ (hardware limit) | ✅ (with camera switch) |

## Requirements

- Unity 2021.3+ (LTS recommended)
- [MediaPipe Unity Plugin](https://github.com/homuler/MediaPipeUnityPlugin) by homuler
- Webcam(s) for tracking

## Setup

1. Clone this repository
2. Open the project in Unity
3. Import the MediaPipe Unity Plugin package
4. Place the model files in `Assets/StreamingAssets/`:
   - `hand_landmarker.task`
   - `face_landmarker.task`
5. Open the main scene and run

## Main Components

### Scripts

| Script | Description |
|--------|-------------|
| `DualCameraMediaPipeProvider` | Core provider that manages cameras and MediaPipe inference |
| `DualCameraManager` | Combines tracking data and manages visualizers |
| `CameraSetupWizard` | IMGUI-based camera selection popup |
| `PhysicsHandVisualizer` | Renders hands with physics colliders |
| `FaceGazeVisualizer` | Renders face mesh and gaze ray |
| `HandVisualizer` | Simple hand visualization without physics |

### Key Features

- **Visualization Settings**: Flip options for mirroring camera feeds
- **Stability Settings**: Persistence time and position smoothing
- **GPU Acceleration**: Optional GPU delegate on Android for faster inference
- **Runtime Camera Switch**: Switch between cameras on Android

## Usage

### Camera Selection
On start, the Camera Setup Wizard shows available cameras with live previews:
1. Select a camera for **Hands** tracking
2. Select a camera for **Face** tracking
3. Click **Start Tracking**

### Runtime Controls
- **Camera Selection** button (bottom-left): Restart scene to reselect cameras
- **Switch Camera** button (Android only): Toggle between hand/face cameras

## Configuration

### DualCameraMediaPipeProvider Settings

| Setting | Description |
|---------|-------------|
| Camera 1/2 Index | Which camera to use for hands/face |
| Min Detection Confidence | Minimum confidence for initial detection |
| Min Tracking Confidence | Minimum confidence for tracking |
| Use GPU on Android | Enable GPU acceleration (Android only) |
| Flip Hands/Face Horizontal | Mirror the visualization |

### Visualizer Settings

| Setting | Description |
|---------|-------------|
| Landmark Scale | Size of landmark spheres |
| Line Width | Thickness of connection lines |
| Persistence Time | How long to show last detection when tracking is lost |
| Position Smoothing | Reduces jitter (0 = none, 0.95 = very smooth) |

## License

This project uses the MediaPipe Unity Plugin which is licensed under the Apache 2.0 license.

## Acknowledgments

- [MediaPipe](https://mediapipe.dev/) by Google
- [MediaPipe Unity Plugin](https://github.com/homuler/MediaPipeUnityPlugin) by homuler
