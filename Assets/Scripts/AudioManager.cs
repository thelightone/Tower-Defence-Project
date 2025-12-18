using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;
using Random = UnityEngine.Random;

public class AudioManager : MonoBehaviour
{
    [SerializeField] private AudioSource _musicSource;
    [SerializeField] private AudioClip _battleTheme;
    [SerializeField] private AudioClip _winTheme;
    [SerializeField] private AudioClip _loseTheme;

    [Space]
    [SerializeField] private AudioSource _soundSource;
    [SerializeField] private AudioClip _buttonClick;
    [SerializeField] private AudioClip _alert;
    [SerializeField] private AudioClip _constr;
    [SerializeField] private AudioClip _waveStart;
    [SerializeField] private AudioClip[] _swordSlashes;
    [SerializeField] private AudioClip _explosion;
    [SerializeField] private AudioClip _summonSoldierSpawn;
    [SerializeField] private AudioClip _revive;


    public static AudioManager Instance { get; private set; }
    
    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
        }
        else
        {
            Instance = this;
        }

        DontDestroyOnLoad(gameObject);

        PlayBattleTheme();
    }

    public void PlayBattleTheme()
    {
        _musicSource.clip = _battleTheme;
        _musicSource.Play();
    }

    public void PlayWinTheme()
    {
        _musicSource.clip = _winTheme;
        _musicSource.Play();
    }

    public void PlayLoseTheme()
    {
        _musicSource.clip = _loseTheme;
        _musicSource.Play();
    }
    
    public void PlayButtonClick()
    {
        _soundSource.PlayOneShot(_buttonClick);
    }

    public void PlayShoot(AudioClip clip)
    {
        _soundSource.PlayOneShot(clip);
    }

    public void PlayOnSpawn(AudioClip clip)
    {
        _soundSource.PlayOneShot(clip);
    }

    public void PlayDeath(AudioClip clip)
    {
        if (clip != null && _soundSource != null)
        {
            _soundSource.PlayOneShot(clip);
        }
    }

    public void PlayAlert()
    {
        _soundSource.PlayOneShot(_alert);
    }

    public void PlayConstr()
    {
        _soundSource.PlayOneShot(_constr);
    }

    public void PlayWaveStart()
    {
        _soundSource.PlayOneShot(_waveStart);
    }

    public void PlaySwordSlash()
    {
        _soundSource.PlayOneShot(_swordSlashes[Random.Range(0,_swordSlashes.Length)]);
    }

    public void PlayExplosion()
    {
        if (_explosion != null && _soundSource != null)
        {
            _soundSource.PlayOneShot(_explosion);
        }
    }

    public void PlaySummonSoldier()
    {
        _soundSource.PlayOneShot(_summonSoldierSpawn);
    }

    public void PlayRevive()
    {
        _soundSource.PlayOneShot(_revive);
    }
}
