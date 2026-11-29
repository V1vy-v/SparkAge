using SparkAge.Controller.Network;
using SparkAge.Framework;
using SparkAge.View.UI;
using UnityEngine;

public class Main : MonoBehaviour
{
    void Start()
    {
        LocalPlayerProfile.Reset();
        LocalPlayerProfile.DeleteLegacySave();
        GameSettings.Load();

        UIManager.Instance.ShowPanel<LoginPanel>();
    }
}