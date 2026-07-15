using System.Collections.Generic;
using UnityEngine;

public class GlobalInventory : MonoBehaviour
{
    public static GlobalInventory Instance;
    public List<ComponentData> harvestedParts = new List<ComponentData>();

    void Awake()
    {
        if (Instance == null)
        {
            Instance = this;
            DontDestroyOnLoad(gameObject); // This persists across scenes!
        }
        else Destroy(gameObject);
    }
}