using UnityEngine;

namespace MediaPipeIntegration
{
    /// <summary>
    /// Creates a simple test scene with physics cubes.
    /// Attach to any GameObject and it will spawn cubes on Start.
    /// </summary>
    public class TestSceneSetup : MonoBehaviour
    {
        [Header("Cube Settings")]
        [SerializeField] private int cubeCount = 8;
        [SerializeField] private float cubeSize = 0.15f;
        [SerializeField] private Color cubeColor = Color.red;
        
        [Header("Spawn Area")]
        [SerializeField] private Vector3 spawnCenter = new Vector3(0, 0, 1f);  // In front of camera
        [SerializeField] private float spacing = 0.25f;  // Space between cubes
        [SerializeField] private int cubesPerRow = 4;
        
        [Header("Floor")]
        [SerializeField] private bool createFloor = true;
        [SerializeField] private float floorY = -0.5f;
        
        private void Start()
        {
            if (createFloor)
            {
                CreateFloor();
            }
            
            CreateCubes();
        }
        
        private void CreateCubes()
        {
            // Use URP Lit shader
            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) shader = Shader.Find("Standard");
            
            Material cubeMat = new Material(shader);
            cubeMat.SetColor("_BaseColor", cubeColor);
            
            // Calculate grid starting position (centered)
            float actualSpacing = cubeSize + spacing;  // Ensure no overlap
            float gridWidth = (cubesPerRow - 1) * actualSpacing;
            float startX = spawnCenter.x - gridWidth / 2f;
            float startZ = spawnCenter.z;
            
            // Place cubes on the floor in a grid
            float cubeY = floorY + cubeSize / 2f + 0.01f;  // Slightly above floor
            
            for (int i = 0; i < cubeCount; i++)
            {
                int row = i / cubesPerRow;
                int col = i % cubesPerRow;
                
                GameObject cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
                cube.name = $"PhysicsCube_{i}";
                cube.transform.SetParent(transform);
                cube.transform.localScale = Vector3.one * cubeSize;
                
                // Grid position on the floor
                Vector3 pos = new Vector3(
                    startX + col * actualSpacing,
                    cubeY,
                    startZ + row * actualSpacing
                );
                cube.transform.position = pos;
                
                // Upright rotation
                cube.transform.rotation = Quaternion.identity;
                
                // Material
                cube.GetComponent<Renderer>().material = cubeMat;
                
                // Physics - heavy so they don't fly, realistic behavior
                Rigidbody rb = cube.AddComponent<Rigidbody>();
                rb.mass = 2f;  // Heavier = less flying
                rb.useGravity = true;
                rb.linearDamping = 3f;   // More drag = settles faster
                rb.angularDamping = 3f;
                rb.interpolation = RigidbodyInterpolation.Interpolate;
            }
        }
        
        private void CreateFloor()
        {
            GameObject floor = GameObject.CreatePrimitive(PrimitiveType.Plane);
            floor.name = "Floor";
            floor.transform.SetParent(transform);
            floor.transform.position = new Vector3(0, floorY, 2f);
            floor.transform.localScale = new Vector3(1, 1, 1);
            
            // Gray material
            Material floorMat = new Material(Shader.Find("Standard"));
            floorMat.color = new Color(0.3f, 0.3f, 0.3f);
            floor.GetComponent<Renderer>().material = floorMat;
            
            // Floor doesn't need rigidbody (static collider)
        }
        
        /// <summary>
        /// Call this to respawn cubes at runtime.
        /// </summary>
        public void RespawnCubes()
        {
            // Destroy existing cubes
            foreach (Transform child in transform)
            {
                if (child.name.StartsWith("PhysicsCube_"))
                {
                    Destroy(child.gameObject);
                }
            }
            
            CreateCubes();
        }
    }
}
