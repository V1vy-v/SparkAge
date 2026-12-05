namespace SparkAge.Protocol
{
    /// <summary>
    /// 线上协议版本。消息结构发生不兼容变更时递增。
    /// Mirror 按字段顺序序列化 struct，两端版本不一致会静默解析错位，
    /// 所以在握手阶段就要拒绝，不能等到数据错乱才查。
    /// </summary>
    public static class ProtocolInfo
    {
        /// <summary>当前协议版本</summary>
        public const int Version = 2;

        /// <summary>远端版本是否与本地兼容</summary>
        public static bool IsCompatible(int remoteVersion) => remoteVersion == Version;

        /// <summary>给用户看的版本不一致说明</summary>
        public static string DescribeMismatch(int remoteVersion)
            => $"协议版本不一致：你的是 {remoteVersion}，房主的是 {Version}，请使用同一版本的游戏";
    }
}
