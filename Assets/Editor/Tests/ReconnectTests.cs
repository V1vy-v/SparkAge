using NUnit.Framework;
using SparkAge.Protocol;
using SparkAge.Server;

/// <summary>
/// 断线重连的槽位语义：令牌能找回原槽位，断线期间身份不丢。
/// </summary>
public class ReconnectTests
{
    [Test]
    public void Assign_StoresToken_AndReconnectRestoresSlot()
    {
        var registry = new SlotRegistry();

        Assert.IsTrue(registry.TryAssign(1, "A", "token-a", out SlotData slot));
        Assert.AreEqual(1, slot.PlayerId);

        // 掉线：连接解除，但槽位还在
        Assert.IsTrue(registry.MarkDisconnected(1));
        Assert.AreEqual(0, registry.PlayerIdOf(1));

        // 错误令牌不能顶替
        Assert.IsFalse(registry.TryReconnect("wrong-token", 2, out _));

        // 正确令牌回到原槽位
        Assert.IsTrue(registry.TryReconnect("token-a", 2, out SlotData back));
        Assert.AreEqual(slot.PlayerId, back.PlayerId);
        Assert.AreEqual("A", back.Name);
        Assert.AreEqual(slot.PlayerId, registry.PlayerIdOf(2));
    }

    [Test]
    public void DisconnectedSlot_IsReserved_NewPlayerGetsAnotherSlot()
    {
        var registry = new SlotRegistry();

        registry.TryAssign(1, "A", "token-a", out SlotData slotA);
        registry.MarkDisconnected(1);

        // 新人进来应该坐到别的槽位，而不是顶掉掉线玩家
        Assert.IsTrue(registry.TryAssign(2, "B", "token-b", out SlotData slotB));
        Assert.AreNotEqual(slotA.PlayerId, slotB.PlayerId);

        // 原玩家凭令牌回到自己的槽位
        Assert.IsTrue(registry.TryReconnect("token-a", 3, out SlotData back));
        Assert.AreEqual(slotA.PlayerId, back.PlayerId);
        Assert.AreEqual("A", back.Name);
    }

    [Test]
    public void Reconnect_FailsAfterSlotTableReset()
    {
        var registry = new SlotRegistry();

        registry.TryAssign(1, "A", "token-a", out _);
        registry.MarkDisconnected(1);

        // 整表重置（换局/回大厅）后旧令牌失效
        registry.Reset();

        Assert.IsFalse(registry.TryReconnect("token-a", 2, out _));
    }

    [Test]
    public void Release_ClearsToken()
    {
        var registry = new SlotRegistry();

        registry.TryAssign(1, "A", "token-a", out _);
        registry.Release(1);

        Assert.IsFalse(registry.TryReconnect("token-a", 2, out _));
    }

    [Test]
    public void Reset_ClearsAllTokens()
    {
        var registry = new SlotRegistry();

        registry.TryAssign(1, "A", "token-a", out _);
        registry.MarkDisconnected(1);
        registry.Reset();

        Assert.IsFalse(registry.TryReconnect("token-a", 2, out _));
    }

    [Test]
    public void DisconnectedHumanSlot_IsNotJoinableByNewPlayer()
    {
        var registry = new SlotRegistry();

        registry.TryAssign(1, "A", "token-a", out _);
        registry.MarkDisconnected(1);

        // 断开的人类槽位仍属于原玩家，不能被新人顶替
        int joinable = registry.FirstJoinableSlot();
        Assert.AreNotEqual(0, joinable, "掉线玩家的槽位不应被新人占用");
    }
}
