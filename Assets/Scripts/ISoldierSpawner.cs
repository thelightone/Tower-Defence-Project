using UnityEngine;

/// <summary>
/// Интерфейс для объектов, которые могут спавнить солдат
/// </summary>
public interface ISoldierSpawner
{
    /// <summary>
    /// Спавнит солдата на указанной позиции
    /// </summary>
    /// <param name="pathPosition">Позиция на пути, куда должен переместиться солдат</param>
    /// <returns>Созданный солдат или null, если спавн не удался</returns>
    Soldier SpawnSoldier(Vector3 pathPosition);
}
















