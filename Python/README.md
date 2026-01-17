# MediaPipe Multi-Camera Tracking for Unity

Real-time hand, face, and gaze tracking using MediaPipe with dual camera support.
Streams data to Unity via UDP sockets.

## Requirements for Best Compatibilty

- opencv-python>=4.8.0
- mediapipe==0.10.9
- numpy>=1.24.0

## Installation

```bash
pip install -r requirements.txt
```

## Usage

```bash
python main.py
```

By default:
- Camera 0: Hand tracking
- Camera 1: Face + Gaze tracking
- UDP Port: 5052 (configurable)

## Configuration

Edit `config.py` to change camera indices, ports, or tracking parameters.
