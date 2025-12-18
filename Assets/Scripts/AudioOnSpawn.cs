using UnityEngine;

public class AudioOnSpawn : MonoBehaviour
{
    [SerializeField] private AudioClip _clip;
    void Start()
    {
        AudioManager.Instance.PlayOnSpawn(_clip);
    }
}
