using SparkAge.Framework;
using UnityEngine;
using UnityEngine.UI;

namespace SparkAge.View.UI
{
    public class SettingPanel : BasePanel
    {
        [SerializeField] Button btnClose;
        [SerializeField] Slider sldMusic, sldSound;
        [SerializeField] Toggle togMusic, togSound;

        protected override void Init()
        {
            btnClose.onClick.AddListener(() => UI.HidePanel<SettingPanel>());

            //打开面板时同步当前设置
            sldMusic.SetValueWithoutNotify(GameSettings.MusicVolume);
            sldSound.SetValueWithoutNotify(GameSettings.SoundVolume);
            togMusic.SetIsOnWithoutNotify(GameSettings.MusicOn);
            togSound.SetIsOnWithoutNotify(GameSettings.SoundOn);

            togMusic.onValueChanged.AddListener(v => AudioMgr.Instance.SetMusicEnabled(v));
            togSound.onValueChanged.AddListener(v => AudioMgr.Instance.SetSoundEnabled(v));

            sldMusic.onValueChanged.AddListener(v => AudioMgr.Instance.SetMusicVolume(v));
            sldSound.onValueChanged.AddListener(v => AudioMgr.Instance.SetSoundVolume(v));
        }
    }
}
