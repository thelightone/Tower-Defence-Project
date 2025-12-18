using UnityEngine;

[CreateAssetMenu(fileName = "EnemyData", menuName = "Scriptable Objects/EnemyData")]
public class EnemyData : ScriptableObject
{
    new public string name;
    public float lives;
    public int waveDamage;
    public int battleDamage;
    public float speed;
    public float resourceReward;
    [Tooltip("Броня в процентах (0-100), уменьшает урон от всех башен кроме Aimed")]
    [Range(0f, 100f)]
    public float armor = 0f;
    
    [Tooltip("Сопротивление магическому урону в процентах (0-100), уменьшает урон от башен типа Aimed")]
    [Range(0f, 100f)]
    public float magicResistance = 0f;
    
    [Header("Combat Settings")]
    [Tooltip("Интервал атаки по солдатам в секундах")]
    public float attackInterval = 1f;
    
    [Tooltip("Радиус обнаружения солдат для атаки")]
    public float soldierDetectionRange = 3f;

    public AudioClip deathSound;
}
