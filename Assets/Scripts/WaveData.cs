using System.Collections.Generic;
using UnityEngine;

[CreateAssetMenu(fileName = "WaveData", menuName = "Scriptable Objects/WaveData")]
public class WaveData : ScriptableObject
{
    [Tooltip("Список мини-волн, которые будут созданы в этой волне")]
    public List<SubWaveData> subWaves = new List<SubWaveData>();
    
    [Tooltip("Дополнительная волна для второго пути (используется только если в сцене есть 2 пути)")]
    public List<SubWaveData> additionalSubWaves = new List<SubWaveData>();
    
    /// <summary>
    /// Возвращает общее количество врагов во всех мини-волнах (пустышки не учитываются)
    /// </summary>
    public int GetTotalEnemiesCount()
    {
        int total = 0;
        foreach (var subWave in subWaves)
        {
            if (subWave != null && !subWave.isDummy)
            {
                total += subWave.enemiesPerWave;
            }
        }
        return total;
    }
    
    /// <summary>
    /// Возвращает общее количество врагов в дополнительной волне (пустышки не учитываются)
    /// </summary>
    public int GetAdditionalEnemiesCount()
    {
        int total = 0;
        foreach (var subWave in additionalSubWaves)
        {
            if (subWave != null && !subWave.isDummy)
            {
                total += subWave.enemiesPerWave;
            }
        }
        return total;
    }
}
