# Complete Integration Guide - Native MediaPipe for Unity

This is a detailed, step-by-step guide to integrate native MediaPipe hand and face tracking into your Unity project.

---

## Prerequisites

Before starting, make sure you have:
- ✅ Unity 2022.3 or newer installed
- ✅ Android Build Support installed (if targeting Android)
- ✅ A working webcam (for Windows testing)
- ✅ An Android device with Android 8.0+ (for Android testing)

---

## Step 1: Download the MediaPipe Unity Plugin

### 1.1 Go to the GitHub Releases Page

Open your browser and navigate to:
```
https://github.com/homuler/MediaPipeUnityPlugin/releases
```

### 1.2 Download the Correct Package

Look for the **latest release** and download:

| Package | Use Case |
|---------|----------|
| `MediaPipeUnityPlugin-all.zip` | **Recommended** - Includes everything (models, samples, libraries) |
| `MediaPipeUnityPlugin-all-stripped.zip` | Smaller size (debug symbols removed) |

> **Important**: Do NOT download just the `.unitypackage` - it doesn't include the required native libraries for mobile.

### 1.3 Extract the ZIP

1. Create a folder on your Desktop called `MediaPipePlugin`
2. Extract the downloaded ZIP there
3. You should see a folder structure like:
   ```
   MediaPipePlugin/
   ├── Assets/
   │   ├── MediaPipeUnity/
   │   ├── Plugins/
   │   └── StreamingAssets/
   ├── Packages/
   └── ProjectSettings/
   ```

---

## Step 2: Import Plugin into Your Unity Project

### 2.1 Open Your Project

Open your project in Unity:
```
d:\Repositories\mediapipe_openCV
```

### 2.2 Import the Assets Folder

**Method A: Drag and Drop**
1. Open Windows Explorer to the extracted `MediaPipePlugin/Assets/` folder
2. Select these folders:
   - `MediaPipeUnity/`
   - `Plugins/` (if exists)
3. Drag them into Unity's `Assets/` folder in the Project window

**Method B: Copy Manually**
1. Close Unity
2. Copy the folders from the extracted plugin's `Assets/` folder
3. Paste into your project's `Assets/` folder
4. Reopen Unity

### 2.3 Wait for Import

Unity will import and compile the plugin. This may take 2-5 minutes.

> **If you see compile errors**: That's expected initially! The next step will fix them.

---

## Step 3: Add Scripting Define Symbol

This tells the compiler that the MediaPipe plugin is installed.

### 3.1 Open Project Settings

In Unity:
```
Edit → Project Settings
```

### 3.2 Navigate to Player Settings

1. Click **Player** in the left sidebar
2. You'll see platform tabs (PC, Android, etc.)

### 3.3 Add the Define Symbol

For **EACH platform** you want to support:

1. Expand **Other Settings**
2. Find **Scripting Define Symbols**
3. Click the **+** button
4. Type: `MEDIAPIPE_UNITY_PLUGIN`
5. Press **Enter** or click **Apply**

**Visual Guide:**
```
Project Settings
└── Player
    └── Other Settings
        └── Script Compilation
            └── Scripting Define Symbols
                └── [+] Add: MEDIAPIPE_UNITY_PLUGIN
```

> **Important**: Add this for BOTH the **PC, Mac & Linux Standalone** AND **Android** tabs!

### 3.4 Wait for Recompile

Unity will recompile scripts. The console should now be error-free.

---

## Step 4: Download ML Models

The tracking models are NOT included in the plugin by default. You must download them.

### 4.1 Create StreamingAssets Folder

If it doesn't exist, create:
```
Assets/StreamingAssets/
```

### 4.2 Download Hand Landmarker Model

**Option A: Direct Download**

Open this URL in your browser and save to `Assets/StreamingAssets/`:
```
https://storage.googleapis.com/mediapipe-models/hand_landmarker/hand_landmarker/float16/1/hand_landmarker.task
```

Save as: `hand_landmarker.task`

**Option B: PowerShell Command**

Open PowerShell in your project root and run:

```powershell
# Navigate to project
cd "d:\Repositories\mediapipe_openCV"

# Create folder if needed
New-Item -ItemType Directory -Force -Path "Assets/StreamingAssets"

# Download hand model
Invoke-WebRequest -Uri "https://storage.googleapis.com/mediapipe-models/hand_landmarker/hand_landmarker/float16/1/hand_landmarker.task" -OutFile "Assets/StreamingAssets/hand_landmarker.task"

# Verify download
Get-Item "Assets/StreamingAssets/hand_landmarker.task"
```

### 4.3 Download Face Landmarker Model

**Option A: Direct Download**

```
https://storage.googleapis.com/mediapipe-models/face_landmarker/face_landmarker/float16/1/face_landmarker.task
```

Save as: `face_landmarker.task`

**Option B: PowerShell Command**

```powershell
Invoke-WebRequest -Uri "https://storage.googleapis.com/mediapipe-models/face_landmarker/face_landmarker/float16/1/face_landmarker.task" -OutFile "Assets/StreamingAssets/face_landmarker.task"
```

### 4.4 Verify Models

Your StreamingAssets folder should now contain:
```
Assets/StreamingAssets/
├── hand_landmarker.task    (~11 MB)
└── face_landmarker.task    (~4 MB)
```

> **Note**: If using `MediaPipeUnityPlugin-all.zip`, some models might already be included in `Assets/StreamingAssets/`. Check first!

---

## Step 5: Scene Setup

### 5.1 Create or Open a Scene

Open an existing scene or create a new one:
```
File → New Scene
```

### 5.2 Create the MediaPipe GameObject

1. Right-click in the **Hierarchy** window
2. Select **Create Empty**
3. Rename it to `MediaPipeTracking`

### 5.3 Add the Manager Component

1. Select the `MediaPipeTracking` GameObject
2. In the **Inspector**, click **Add Component**
3. Search for `NativeMediaPipeManager`
4. Click to add it

> This automatically adds `NativeMediaPipeProvider` as well (it's a required component).

### 5.4 Configure Settings (Optional)

In the Inspector, you can configure:

**NativeMediaPipeProvider:**
| Setting | Default | Description |
|---------|---------|-------------|
| Enable Hand Tracking | ✅ | Toggle hand detection |
| Enable Face Tracking | ✅ | Toggle face detection |
| Max Hands | 2 | Maximum hands to detect |
| Max Faces | 1 | Maximum faces to detect |
| Preferred Width | 640 | Camera resolution width |
| Preferred Height | 480 | Camera resolution height |
| Use Front Camera | ✅ | Use front-facing camera |
| Prefer GPU | ✅ | Use GPU on Android/iOS |

**NativeMediaPipeManager:**
| Setting | Default | Description |
|---------|---------|-------------|
| Use Physics Hands | ✅ | Enable physics-based hand interaction |
| Show Debug UI | ✅ | Show tracking info overlay |

---

## Step 6: Test in Unity Editor (Windows)

### 6.1 Press Play

Click the **Play** button in Unity.

### 6.2 Check Console for Messages

You should see:
```
[NativeMediaPipeProvider] Initializing on WindowsEditor...
[NativeMediaPipeProvider] Found 1 camera(s):
  [0] HD Webcam (Front: False)
[NativeMediaPipeProvider] Using camera: HD Webcam
[NativeMediaPipeProvider] Camera ready: 640x480
[NativeMediaPipeProvider] Hand landmarker initialized
[NativeMediaPipeProvider] Face landmarker initialized
[NativeMediaPipeProvider] Initialization complete! Hand: True, Face: True
```

### 6.3 Check the Debug UI

In the top-left corner of the Game view, you should see:
```
┌──────────────────────────────┐
│ Native MediaPipe Tracking    │
│ Platform: WindowsEditor      │
│ Camera: HD Webcam            │
│ Resolution: 640x480          │
│ Status: ● Tracking           │
│ FPS: 25.0                    │
│ Frames: 150                  │
│ Hands Detected: 1            │
│   • Right (21 pts)           │
│ Face Detected: Yes           │
└──────────────────────────────┘
```

### 6.4 Verify Hand Tracking

Hold your hand in front of the webcam. You should see:
- Hand visualizer spheres following your hand
- Console showing "Hands Detected: 1" or "2"

### 6.5 Troubleshooting

**"No camera found"**
- Check your webcam is connected
- Close other apps using the camera

**"Model file not found"**
- Verify `hand_landmarker.task` exists in `StreamingAssets/`
- Check file size (should be ~11 MB, not 0 bytes)

**Low FPS (< 10)**
- Windows uses CPU-only mode
- Normal range is 15-25 FPS on desktop

---

## Step 7: Build for Android

### 7.1 Switch Platform

1. `File → Build Settings`
2. Select **Android**
3. Click **Switch Platform**

### 7.2 Configure Player Settings

`Edit → Project Settings → Player → Android Tab`

**Required Settings:**

| Setting | Value |
|---------|-------|
| Minimum API Level | Android 8.0 (API 26) |
| Target API Level | Automatic (highest) |
| Scripting Backend | IL2CPP |
| API Compatibility | .NET Standard 2.1 |
| Target Architectures | ARM64 ✅, ARMv7 ❌ |

> **Important**: Uncheck ARMv7! MediaPipe only supports ARM64.

### 7.3 Verify Scripting Define

Make sure `MEDIAPIPE_UNITY_PLUGIN` is also in the Android player settings.

### 7.4 Add Required Library (libc++_shared.so)

The MediaPipe plugin needs the C++ shared library.

**Check if already present:**
Look for:
```
Assets/Plugins/Android/arm64-v8a/libc++_shared.so
```

**If missing, add it:**

The file is in your Android NDK. Typical path:
```
C:\Program Files\Unity\Hub\Editor\<version>\Editor\Data\PlaybackEngines\AndroidPlayer\NDK\toolchains\llvm\prebuilt\windows-x86_64\sysroot\usr\lib\aarch64-linux-android\libc++_shared.so
```

Copy this file to:
```
Assets/Plugins/Android/arm64-v8a/libc++_shared.so
```

### 7.5 Build APK

1. `File → Build Settings`
2. Click **Build**
3. Choose a location and filename
4. Wait for build to complete

### 7.6 Install and Test

**Using ADB:**
```powershell
adb install -r path\to\your\app.apk
```

**View logs:**
```powershell
adb logcat -s Unity MediaPipe
```

---

## Step 8: Verify Everything Works

### Checklist

| Item | Windows | Android |
|------|:-------:|:-------:|
| Plugin imported | ☐ | ☐ |
| Define symbol added | ☐ | ☐ |
| Models in StreamingAssets | ☐ | ☐ |
| Manager component added | ☐ | ☐ |
| Camera permission granted | N/A | ☐ |
| Hand tracking works | ☐ | ☐ |
| Face tracking works | ☐ | ☐ |
| FPS > 20 | ☐ | ☐ |

---

## Common Issues & Solutions

### Issue: "DllNotFoundException"
**Cause**: Native libraries not included in build.
**Solution**: 
- Make sure `libc++_shared.so` is in `Assets/Plugins/Android/arm64-v8a/`
- Rebuild the APK

### Issue: "MediaPipeException: Aborted"
**Cause**: GPU mode not supported or model loading failed.
**Solution**:
- Disable GPU mode in NativeMediaPipeProvider settings
- Check model files exist and aren't corrupted

### Issue: Camera shows black on Android
**Cause**: Camera permission denied.
**Solution**:
- Go to Android Settings → Apps → Your App → Permissions
- Enable Camera permission

### Issue: Very low FPS on Windows
**Cause**: Windows uses CPU-only inference.
**Solution**:
- This is normal (15-25 FPS expected)
- GPU mode only works on Android/iOS

### Issue: Tracking flickers or is unstable
**Cause**: Poor lighting or camera quality.
**Solution**:
- Improve lighting conditions
- Increase tracking confidence thresholds in Inspector

---

## Summary

You now have native MediaPipe tracking running entirely within Unity. No Python scripts, no external processes - just build and deploy!

**For your client:**
> Tell Munim: "Integration is complete. Just download the plugin from GitHub, add the models, and it works on both Windows and Android from the same codebase."

---

## Quick Reference

| Resource | Link |
|----------|------|
| homuler Plugin | https://github.com/homuler/MediaPipeUnityPlugin |
| Hand Model | https://storage.googleapis.com/mediapipe-models/hand_landmarker/hand_landmarker/float16/1/hand_landmarker.task |
| Face Model | https://storage.googleapis.com/mediapipe-models/face_landmarker/face_landmarker/float16/1/face_landmarker.task |
| MediaPipe Docs | https://developers.google.com/mediapipe |
