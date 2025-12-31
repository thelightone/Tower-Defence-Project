using Io.AppMetrica;
using UnityEngine;

public static class AppMetricaActivator
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Activate()
    {
        AppMetrica.Activate(new AppMetricaConfig("3df156d0-0edd-4b31-83f5-f52de958574b")
        {
            FirstActivationAsUpdate = !IsFirstLaunch(),
        });
    }

    private static bool IsFirstLaunch()
    {
        if (PlayerPrefs.GetInt("FirstLaunch",0) == 0)
        {
            PlayerPrefs.SetInt("FirstLaunch", 1);
            return true;
        }
        else
        {
            return false;
        }
    }
}