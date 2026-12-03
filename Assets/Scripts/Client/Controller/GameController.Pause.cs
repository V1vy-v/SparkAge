using Mirror;
using SparkAge.Client;
using SparkAge.Controller.Network;
using SparkAge.Core.Save;
using SparkAge.Protocol;
using SparkAge.View.UI;
using System;
using UnityEngine;

namespace SparkAge.Controller
{
    /// <summary>
    /// 暂停与存档：主机发起暂停 → 广播 → 所有人冻结输入与 AI；
    /// 存档只在主机侧写盘，客户端点保存会被拒绝并提示。
    /// </summary>
    public partial class GameController
    {
        public void ApplyPause(PauseMsg msg)
        {
            flow.SetPaused(msg.IsPaused);

            if (msg.IsPaused)
                OpenPausePanel();
            else
                UI?.HidePanel<PausePanel>();
        }

        private void OpenPausePanel()
        {
            if (UI == null)
                return;

            PausePanel panel = UI.ShowPanel<PausePanel>();
            if (panel == null)
                return;

            pausePanel = panel;

            if (!pausePanelBound)
            {
                pausePanelBound = true;
                panel.ResumeRequested += OnPauseResumeRequested;
                panel.SaveRequested += OnPauseSaveRequested;
                panel.ReturnRequested += OnPauseReturnRequested;
            }

            bool isHost = NetworkServer.active;
            panel.SetHostMode(isHost);
            panel.SetStatus(isHost ? "" : "等待房主继续");
        }

        private void OnPauseResumeRequested()
        {
            // 只有主机的请求会被接受，客户端点继续不会起作用
            NetworkMgr.Instance.RequestPause(false);
        }

        private void OnPauseSaveRequested()
        {
            if (!NetworkServer.active)
            {
                pausePanel?.SetStatus("只有房主可以保存存档");
                return;
            }

            if (state == null || saveService == null)
            {
                pausePanel?.SetStatus("存档服务未就绪");
                return;
            }

            GameSnapshot snapshot = state.Capture();
            snapshot.SavedAtUnix = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
            snapshot.HostName = UI?.Profile?.NickName ?? "";
            snapshot.SessionId = state.MapSeed.ToString();

            string slot = $"S{snapshot.TurnNumber:000}_{DateTime.Now:MMdd-HHmmss}";

            if (saveService.TrySave(slot, snapshot, out string error))
                pausePanel?.SetStatus($"已保存：{slot}");
            else
                pausePanel?.SetStatus("保存失败：" + error);
        }

        private void OnPauseReturnRequested()
        {
            UI?.HidePanel<PausePanel>();
            UI?.CloseAllPanel();

            if (NetworkMgr.Instance != null)
            {
                NetworkMgr.Instance.ResetForNewSession();
                Destroy(NetworkMgr.Instance.gameObject);
            }

            UnityEngine.SceneManagement.SceneManager.LoadSceneAsync("BeginScene");
        }
    }
}
