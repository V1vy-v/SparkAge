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
            Debug.Log($"[Pause] 保存请求 host={NetworkServer.active} state={(state != null)} service={(saveService != null)} panel={(pausePanel != null)}");

            if (!NetworkServer.active)
            {
                Report("只有房主可以保存存档");
                return;
            }

            if (state == null || saveService == null)
            {
                Report("存档服务未就绪");
                return;
            }

            try
            {
                GameSnapshot snapshot = state.Capture();
                snapshot.SavedAtUnix = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
                snapshot.HostName = UI?.Profile?.NickName ?? "";
                snapshot.SessionId = state.MapSeed.ToString();

                // 同一局同一回合反复点保存应当覆盖，而不是每点一次多一个档
                string slot = $"M{state.MapSeed}_T{snapshot.TurnNumber:000}";

                if (saveService.TrySave(slot, snapshot, out string error))
                    Report($"已保存：{slot}");
                else
                    Report("保存失败：" + error);
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                Report("保存异常：" + e.Message);
            }
        }

        /// <summary>保存结果同时写 Console 与面板，方便排查</summary>
        private void Report(string text)
        {
            Debug.Log("[Pause] " + text);
            pausePanel?.SetStatus(text);
        }

        private void OnPauseReturnRequested() => LeaveToLobby();

        /// <summary>统一的"回到大厅"路径：清表现 → 断网 → 切场景</summary>
        private void LeaveToLobby()
        {
            // 血条挂在常驻 Canvas 上，退出对局时必须显式清掉
            UI?.WorldBars?.RemoveAllHealthBar();

            UI?.HidePanel<PausePanel>();
            UI?.CloseAllPanel();

            if (NetworkMgr.Instance != null)
            {
                NetworkMgr.Instance.ResetForNewSession();
                Destroy(NetworkMgr.Instance.gameObject);
            }

            // 回大厅要换回大厅音乐，否则对局 BGM 会一直播
            UI?.Audio?.SetBGM(Resources.Load<AudioClip>("Audio/BeginSceneMusic"));

            UnityEngine.SceneManagement.SceneManager.LoadSceneAsync("BeginScene");
        }

        /// <summary>对局无法继续（重连耗尽 / 主机消失）：直接回大厅</summary>
        private void OnSessionLost()
        {
            Debug.LogWarning("[Session] 对局已结束，返回大厅");
            LeaveToLobby();
        }
    }
}
