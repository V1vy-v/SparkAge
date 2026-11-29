using SparkAge.Protocol;

namespace SparkAge.Controller
{
    /// <summary>指令执行结果：要么是一条提示，要么是一份要广播的世界状态更新。</summary>
    public enum ExecuteResultType
    {
        Tip,
        GameUpdate
    }

    public struct ExecuteResult
    {
        public ExecuteResultType Type;
        public TipMsg Tip;
        public GameUpdateMsg GameUpdateMsg;

        public static ExecuteResult Failure(string tip)
            => new ExecuteResult { Type = ExecuteResultType.Tip, Tip = new TipMsg { Tip = tip } };
    }
}
