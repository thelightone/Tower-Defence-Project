using UnityEngine;

/// <summary>
/// Компонент для отслеживания врагов в коллайдере метеоритного дождя
/// </summary>
public class MeteorRainTrigger : MonoBehaviour
{
    private MeteorRainSkill skill;
    
    /// <summary>
    /// Инициализирует компонент
    /// </summary>
    public void Initialize(MeteorRainSkill meteorRainSkill)
    {
        skill = meteorRainSkill;
    }
    
    private void OnTriggerEnter(Collider other)
    {
        if (skill == null)
        {
            return;
        }
        
        // Проверяем, что это враг
        if (other.CompareTag("Enemy"))
        {
            Enemy enemy = other.GetComponent<Enemy>();
            if (enemy != null)
            {
                skill.AddEnemy(enemy);
            }
        }
    }
    
    private void OnTriggerExit(Collider other)
    {
        if (skill == null)
        {
            return;
        }
        
        // Проверяем, что это враг
        if (other.CompareTag("Enemy"))
        {
            Enemy enemy = other.GetComponent<Enemy>();
            if (enemy != null)
            {
                skill.RemoveEnemy(enemy);
            }
        }
    }
}
















