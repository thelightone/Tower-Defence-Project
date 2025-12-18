using UnityEngine;

public class Path : MonoBehaviour
{
    public GameObject[] wayPoints;

    public Vector3 GetPosition (int index)
    {
        return wayPoints[index].transform.position;
    }
}
