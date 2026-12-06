using SparkAge.Client;
using SparkAge.Core;
using SparkAge.Core.Cities;
using SparkAge.Core.Hex;
using SparkAge.Core.Save;
using SparkAge.Core.Units;
using SparkAge.Protocol;
using SparkAge.View.UI;
using UnityEngine;

namespace SparkAge.Controller
{
    /// <summary>
    /// 网络消息入口：把状态增量写回本地世界，把表现交给 GamePresenter，
    /// 这里只保留与流程相关的部分（阶段恢复、结算标记）。
    /// </summary>
    public partial class GameController
    {
        GamePresenter presenter;

        public void ApplyTip(TipMsg msg)
        {
            presenter.ShowTip(msg.Tip);

            RecoverPhase();
        }

        public void ApplyGameUpdate(GameUpdateMsg msg)
        {
            string syncWarning = WorldSync.Apply(state, msg.Delta);

            if (!string.IsNullOrEmpty(syncWarning))
                Debug.LogError("[Sync] 增量数据异常：" + syncWarning + "（通常是两端协议/配置不一致）");

            RecoverPhase();
            presenter.Present(msg.Hint);

            SetPendingEndState(msg);
            HandleGameOver(msg);
        }

        /// <summary>
        /// 本机表现：主机自己执行的指令不会走网络回环，直接在这里播给本地客户端。
        /// 远端客户端走 OnGameUpdateMsg → ApplyGameUpdate，最终同一套 Present。
        /// </summary>
        public void PresentLocal(GameUpdateMsg msg)
        {
            presenter.Present(msg.Hint);

            HandleGameOver(msg);
        }

        /// <summary>
        /// 结算收尾：弹面板 + 按新归属重建视图（城市换主后颜色/血条要跟着变）。
        /// 之前只有"攻城成功"那条路径会弹面板，走别的指令（如调试指令）结束时不会弹，血条就留在屏幕上。
        /// </summary>
        private bool gameOverHandled;

        private void HandleGameOver(GameUpdateMsg msg)
        {
            if (!msg.IsGameOver || state == null || gameOverHandled)
                return;

            gameOverHandled = true;

            flow.EnterGameOver();

            selectionView.ClearSelectionState();
            UI?.GetPanel<SelCityPanel>()?.HideMe();
            UI?.GetPanel<SelUnitPanel>()?.HideMe();

            // 归属变化不是增量事件能覆盖的：整体重建一遍
            unitView.ClearAll();
            cityView.ClearAll();
            unitView.SpawnAll();
            cityView.SpawnAll();
            UI?.WorldBars?.Rebuild();

            UI?.ShowPanel<GameOverPanel>()?.SetGameRes(msg.WinnerId == MyPlayerId);
        }

        /// <summary>
        /// 重连：服务端下发全量快照后，本地世界整体重建（不做合并）。
        /// 视图是事件驱动建出来的，这里先清空再按状态重新铺一遍。
        /// </summary>
        public void ApplySnapshot(GameSnapshot snapshot)
        {
            if (snapshot == null)
                return;

            if (state == null)
            {
                // 还没进对局：留着，等 GameScene 加载时再恢复
                Debug.Log("[Reconnect] 快照已缓存，等待进入对局");
                return;
            }

            string error = state.Restore(snapshot);
            if (error != null)
            {
                Debug.LogError("重连快照恢复失败：" + error);
                return;
            }

            // 快照里带玩家名字/角色/AI 标记，重建一次 gameInfo，否则 HUD 会显示旧的槽位信息
            BuildGameInfo();

            unitView.ClearAll();
            cityView.ClearAll();
            selectionView.ClearSelectionState();

            unitView.SpawnAll();
            cityView.SpawnAll();

            UI?.WorldBars?.Rebuild();

            RecoverPhase();
            UI?.ShowPanel<HUD>()?.UpdateHUD(curPlayerName, curCharacterName, state.TurnNumber);

            Debug.Log($"[Reconnect] 世界已同步：回合 {state.TurnNumber}，单位 {state.AllUnits.Count}，城市 {state.AllCities.Count}");

            // 重连不走"初始移民"事件，镜头要显式对准自己的地盘
            FocusCameraOnOwn();
        }

        /// <summary>把镜头对准自己的单位（没有就城市，再没有就地图中心）</summary>
        private void FocusCameraOnOwn()
        {
            if (CameraController == null || state == null)
                return;

            HexCoord hex;

            Unit own = state.AllUnits.Find(u => u.Owner == MyPlayerId && !u.IsDead);

            if (own != null)
                hex = own.Position;
            else
            {
                City ownCity = state.AllCities.Find(c => c.Owner == MyPlayerId);

                if (ownCity != null)
                    hex = ownCity.Position;
                else
                    hex = state.GetMapKeyPos().Item1;
            }

            CameraController.FocusOn(hex, hexSize);
        }
    }
}
