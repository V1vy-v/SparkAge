using NUnit.Framework;
using SparkAge.Config;
using UnityEditor;

/// <summary>
/// 配置资产装配的回归用例：确保 GameConfig 索引不会在重命名/移动资产时悄悄断链。
/// </summary>
public class ConfigTests
{
    private const string ConfigPath = "Assets/Configs/GameConfig.asset";

    [Test]
    public void GameConfig_AssetExistsAndIsWired()
    {
        GameConfig config = AssetDatabase.LoadAssetAtPath<GameConfig>(ConfigPath);

        Assert.IsNotNull(config, $"找不到配置索引资产：{ConfigPath}");
        Assert.Greater(config.Characters.Count, 0, "角色列表为空");
        Assert.Greater(config.Units.Count, 0, "单位列表为空");
        Assert.Greater(config.Cities.Count, 0, "城市列表为空");
        Assert.Greater(config.Maps.Count, 0, "地图列表为空");
    }

    [Test]
    public void GameConfig_ValidateHasNoErrors()
    {
        GameConfig config = AssetDatabase.LoadAssetAtPath<GameConfig>(ConfigPath);
        Assert.IsNotNull(config);

        var errors = config.Validate();
        Assert.IsEmpty(errors, "配置校验失败：" + string.Join(" / ", errors));
    }

    [Test]
    public void GameConfig_ContainsExpectedUnitTypes()
    {
        GameConfig config = AssetDatabase.LoadAssetAtPath<GameConfig>(ConfigPath);
        Assert.IsNotNull(config);

        bool hasSettler = false;
        bool hasWarrior = false;

        foreach (var unit in config.Units)
        {
            if (unit.Type == SparkAge.Core.Units.UnitType.Settler) hasSettler = true;
            if (unit.Type == SparkAge.Core.Units.UnitType.Warrior) hasWarrior = true;
        }

        Assert.IsTrue(hasSettler, "缺少 Settler 配置");
        Assert.IsTrue(hasWarrior, "缺少 Warrior 配置");
    }
}
