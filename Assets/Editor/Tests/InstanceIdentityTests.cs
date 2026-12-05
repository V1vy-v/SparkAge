using NUnit.Framework;
using SparkAge.Client;
using System.IO;

/// <summary>
/// 实例隔离：同一路径得到同一后缀，不同路径得到不同后缀，
/// 命令行覆盖优先，后缀可安全用作目录名。
/// </summary>
public class InstanceIdentityTests
{
    [Test]
    public void SamePath_ProducesSameSuffix()
    {
        string a = InstanceIdentity.MakeSuffix(@"D:\Projects\SparkAge", null);
        string b = InstanceIdentity.MakeSuffix(@"D:\Projects\SparkAge", null);

        Assert.AreEqual(a, b);
    }

    [Test]
    public void DifferentPath_ProducesDifferentSuffix()
    {
        string main = InstanceIdentity.MakeSuffix(@"D:\Projects\SparkAge", null);
        string clone = InstanceIdentity.MakeSuffix(@"D:\Projects\SparkAge_clone", null);

        Assert.AreNotEqual(main, clone);
    }

    [Test]
    public void PathCaseIsIgnored()
    {
        string lower = InstanceIdentity.MakeSuffix(@"d:\projects\sparkage", null);
        string upper = InstanceIdentity.MakeSuffix(@"D:\Projects\SparkAge", null);

        Assert.AreEqual(lower, upper);
    }

    [Test]
    public void CommandLineOverride_Wins()
    {
        string suffix = InstanceIdentity.MakeSuffix(@"D:\Projects\SparkAge", "B");

        Assert.AreEqual("B", suffix);
    }

    [Test]
    public void EmptyPath_FallsBackInsteadOfThrowing()
    {
        string suffix = InstanceIdentity.MakeSuffix(null, null);

        Assert.IsFalse(string.IsNullOrEmpty(suffix));
    }

    [Test]
    public void Suffix_IsUsableAsDirectoryName()
    {
        string suffix = InstanceIdentity.MakeSuffix(@"D:\Projects\SparkAge", "my clone");

        foreach (char invalid in Path.GetInvalidFileNameChars())
            Assert.IsFalse(suffix.Contains(invalid.ToString()), $"后缀包含非法字符：{invalid}");

        Assert.IsNotEmpty(suffix);
    }
}
