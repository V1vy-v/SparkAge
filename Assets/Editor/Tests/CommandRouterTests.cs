using NUnit.Framework;
using SparkAge.Protocol;
using SparkAge.Server;

/// <summary>
/// 指令路由：序号去重是幂等保障，但重连后必须能重新接受（否则玩家点了没反应）。
/// </summary>
public class CommandRouterTests
{
    private static CommandMsg EndPhaseMsg(int seq)
        => new CommandMsg { MatchId = 777, Turn = 1, Seq = seq, Type = CommandType.EndPhase };

    [Test]
    public void DuplicateSeq_IsRejected()
    {
        var router = new CommandRouter();
        router.StartMatch(777);

        Assert.IsTrue(router.TryAccept(2, EndPhaseMsg(5), out _, out string _));
        Assert.IsFalse(router.TryAccept(2, EndPhaseMsg(5), out _, out string reason));
        StringAssert.Contains("过期", reason);
    }

    [Test]
    public void ResetPlayer_AllowsSequenceToRestart()
    {
        var router = new CommandRouter();
        router.StartMatch(777);

        Assert.IsTrue(router.TryAccept(2, EndPhaseMsg(5), out _, out _));

        // 断线重连：客户端序号从 1 重新开始
        router.ResetPlayer(2);

        Assert.IsTrue(router.TryAccept(2, EndPhaseMsg(1), out _, out string reason), reason);
    }

    [Test]
    public void OtherPlayersAreUnaffectedByReset()
    {
        var router = new CommandRouter();
        router.StartMatch(777);

        Assert.IsTrue(router.TryAccept(1, EndPhaseMsg(3), out _, out _));
        Assert.IsTrue(router.TryAccept(2, EndPhaseMsg(4), out _, out _));

        router.ResetPlayer(2);

        // 玩家 1 的序号记录不受影响
        Assert.IsFalse(router.TryAccept(1, EndPhaseMsg(3), out _, out _));
    }
}
