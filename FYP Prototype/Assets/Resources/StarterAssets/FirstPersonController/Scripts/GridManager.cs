using UnityEngine;

public class GridManager : MonoBehaviour
{
    // Singleton pattern so our PlayerInteraction script can easily find this manager
    public static GridManager Instance;

    [Header("Grid Settings")]
    public int gridWidth = 5;
    public int gridHeight = 6;
    public float cellSize = 1f; 

    private bool[,] gridOccupied;

    private void Awake()
    {
        // Set up the Singleton
        Instance = this;
    }

    void Start()
    {
        gridOccupied = new bool[gridWidth, gridHeight];
    }

    // --- NEW FUNCTIONS FOR STEP 4 ---

    // Converts a 3D world position (like where the raycast hits) into 2D Grid Coordinates (x, y)
    public Vector2Int GetGridPos(Vector3 worldPos)
    {
        // Get the position relative to the GridOrigin object
        Vector3 localPos = worldPos - transform.position;
        
        // Divide by cell size and floor the value to get the exact integer coordinate
        int x = Mathf.FloorToInt(localPos.x / cellSize);
        int z = Mathf.FloorToInt(localPos.z / cellSize); // We use Z because the grid lies flat on the floor
        
        return new Vector2Int(x, z);
    }

    // Calculates exactly where the Ghost/Box should float in 3D space to snap perfectly
    public Vector3 GetWorldPosCenter(int startX, int startZ, int widthX, int lengthZ)
    {
        // Unity Cubes have their pivot in the absolute center.
        // We add half of the total item width to the starting coordinate to perfectly center it.
        float xPos = transform.position.x + (startX * cellSize) + ((widthX * cellSize) / 2f);
        float zPos = transform.position.z + (startZ * cellSize) + ((lengthZ * cellSize) / 2f);
        
        return new Vector3(xPos, transform.position.y, zPos);
    }

    // Checks if the grid spaces are empty and within the borders
    public bool IsSpaceAvailable(int startX, int startZ, int widthX, int lengthZ)
    {
        // 1. Check Out of Bounds
        if (startX < 0 || startZ < 0 || startX + widthX > gridWidth || startZ + lengthZ > gridHeight)
        {
            return false; // Hangs off the edge
        }

        // 2. Check Overlaps
        for (int x = startX; x < startX + widthX; x++)
        {
            for (int z = startZ; z < startZ + lengthZ; z++)
            {
                if (gridOccupied[x, z] == true)
                {
                    return false; // Space is already taken
                }
            }
        }

        return true; // Valid placement!
    }

    // --------------------------------

    private void OnDrawGizmos()
    {
        Vector3 startPos = transform.position;
        Gizmos.color = Color.green;

        for (int z = 0; z <= gridHeight; z++)
        {
            Vector3 start = startPos + new Vector3(0, 0, z * cellSize);
            Vector3 end = startPos + new Vector3(gridWidth * cellSize, 0, z * cellSize);
            Gizmos.DrawLine(start, end);
        }

        for (int x = 0; x <= gridWidth; x++)
        {
            Vector3 start = startPos + new Vector3(x * cellSize, 0, 0);
            Vector3 end = startPos + new Vector3(x * cellSize, 0, gridHeight * cellSize);
            Gizmos.DrawLine(start, end);
        }
    }
}