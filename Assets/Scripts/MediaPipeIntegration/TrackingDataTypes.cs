using System;
using System.Collections.Generic;
using UnityEngine;

namespace MediaPipeIntegration
{
    /// <summary>
    /// Data structures matching the JSON packet from Python.
    /// </summary>
    
    [Serializable]
    public class TrackingPacket
    {
        public float timestamp;
        public List<HandData> hands;
        public FaceData face;
    }
    
    [Serializable]
    public class HandData
    {
        public string handedness;
        public List<Landmark> landmarks;
    }
    
    [Serializable]
    public class Landmark
    {
        public int id;
        public float x;
        public float y;
        public float z;
    }
    
    [Serializable]
    public class FaceData
    {
        public List<Landmark> landmarks;
        public GazeData gaze;
        public Landmark left_iris;
        public Landmark right_iris;
    }
    
    [Serializable]
    public class GazeData
    {
        public Vector3Data origin;
        public Vector3Data direction;
    }
    
    [Serializable]
    public class Vector3Data
    {
        public float x;
        public float y;
        public float z;
        
        public Vector3 ToVector3()
        {
            return new Vector3(x, y, z);
        }
    }
}
