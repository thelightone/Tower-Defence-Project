using UnityEngine;

[CreateAssetMenu(fileName = "TowerData", menuName = "Scriptable Objects/TowerData")]
public class TowerData : ScriptableObject
{
    public enum ProjectileType
    {
        None,       // Башня не стреляет
        Regular,
        Aimed,
        Explosive
    }

    new public string name;
    public float range;
    public float shootInterval;
    public float projectileSpeed;
    public float projectileDuration;
    public float projectileSize;
    public float damage;

    public int cost;
    public Sprite sprite;

    public GameObject prefab;
    public ProjectileType projectileType = ProjectileType.Regular;
    
    [Header("Building Settings")]
    public GameObject buildingPrefab;      // Префаб строящейся башни (опционально)
    public float buildTime = 2f;           // Время строительства в секундах
    
    [Header("Explosive Settings")]
    public float explosionRadius = 5f;
    public GameObject explosionEffectPrefab;
    
    [Header("Shooting Settings")]
    public float shootHeight = 1f;      // Высота точки выстрела относительно позиции башни
    
    [Header("Tower Level Settings")]
    public int level = 1;                // Level 1, 2, 3...
    public TowerData nextLevelData;      // Ссылка на TowerData следующего уровня

    [Space]
    public AudioClip shootClip;
}
