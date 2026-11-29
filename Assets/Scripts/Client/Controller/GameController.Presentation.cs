using SparkAge.Client;
using SparkAge.Protocol;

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
            WorldSync.Apply(state, msg.Delta);
            RecoverPhase();
            presenter.Present(msg.Hint);

            SetPendingEndState(msg);
        }

        /// <summary>
        /// 本机表现：主机自己执行的指令不会走网络回环，直接在这里播给本地客户端。
        /// 远端客户端走 OnGameUpdateMsg → ApplyGameUpdate，最终同一套 Present。
        /// </summary>
        public void PresentLocal(GameUpdateMsg msg)
        {
            presenter.Present(msg.Hint);
        }
    }
}
