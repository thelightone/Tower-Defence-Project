using UnityEngine;

[CreateAssetMenu(fileName = "SubWaveData", menuName = "Scriptable Objects/SubWaveData")]
public class SubWaveData : ScriptableObject
{
    [Tooltip("Если включено, эта мини-волна является пустышкой (пауза без спавна врагов)")]
    public bool isDummy = false;
    
    [Tooltip("Время задержки для пустышки в секундах (используется только если isDummy = true)")]
    public float delayTime = 1f;
    
    [Tooltip("Тип врага для этой мини-волны (игнорируется если isDummy = true)")]
    public EnemyType enemyType;
    
    [Tooltip("Интервал между спавном врагов в секундах (игнорируется если isDummy = true)")]
    public float spawnInterval;
    
    [Tooltip("Количество врагов в этой мини-волне (игнорируется если isDummy = true)")]
    public int enemiesPerWave;
}

