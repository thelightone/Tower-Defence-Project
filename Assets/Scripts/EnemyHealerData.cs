using UnityEngine;

/// <summary>
/// ScriptableObject для врага-хилера, наследующийся от EnemyData
/// </summary>
[CreateAssetMenu(fileName = "EnemyHealerData", menuName = "Scriptable Objects/EnemyHealerData")]
public class EnemyHealerData : EnemyData
{
    [Header("Healing Settings")]
    [Tooltip("Интервал между кастами лечения в секундах")]
    public float healInterval = 5f;
    
    [Tooltip("Радиус лечения врагов")]
    public float healRadius = 5f;
    
    [Tooltip("Количество здоровья, восстанавливаемого за один каст")]
    public float healAmount = 20f;
    
    [Header("Visual Effects")]
    [Tooltip("Визуальный эффект каста заклинания (на хилере)")]
    public GameObject castingEffect;
    
    [Tooltip("Визуальный эффект лечения (на лечащихся врагах)")]
    public GameObject healEffect;
    
    [Tooltip("Время жизни эффекта каста в секундах")]
    public float castingEffectLifetime = 2f;
    
    [Tooltip("Время жизни эффекта лечения в секундах")]
    public float healEffectLifetime = 1.5f;
}












