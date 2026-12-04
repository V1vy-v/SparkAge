using NUnit.Framework;
using SparkAge.Protocol;

/// <summary>
/// 协议版本：版本不一致必须在握手阶段被拒绝，不能等数据错乱。
/// </summary>
public class ProtocolTests
{
    [Test]
    public void Version_IsPositive()
    {
        Assert.Greater(ProtocolInfo.Version, 0);
    }

    [Test]
    public void SameVersion_IsCompatible()
    {
        Assert.IsTrue(ProtocolInfo.IsCompatible(ProtocolInfo.Version));
    }

    [Test]
    public void DifferentVersion_IsRejected()
    {
        Assert.IsFalse(ProtocolInfo.IsCompatible(ProtocolInfo.Version + 1));
        Assert.IsFalse(ProtocolInfo.IsCompatible(ProtocolInfo.Version - 1));
        Assert.IsFalse(ProtocolInfo.IsCompatible(0));
    }

    [Test]
    public void MismatchText_MentionsBothVersions()
    {
        int remote = ProtocolInfo.Version + 3;
        string text = ProtocolInfo.DescribeMismatch(remote);

        StringAssert.Contains(remote.ToString(), text);
        StringAssert.Contains(ProtocolInfo.Version.ToString(), text);
    }
}
