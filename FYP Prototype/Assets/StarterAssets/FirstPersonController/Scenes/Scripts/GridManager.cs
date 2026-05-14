using UnityEngine;

public class GridManager : MonoBehaviour
{
    [Header("Grid Settings")]
    public int gridWidth = 5;
    public int gridHeight = 6;
    public float cellSize = 1f; 
    private bool[,] gridOccupied;

    void Start()
    {
        gridOccupied = new bool[gridWidth, gridHeight];
    }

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