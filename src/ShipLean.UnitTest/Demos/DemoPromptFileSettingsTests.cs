using Microsoft.Extensions.Configuration;
using ShipLean.Application.Features.Demos.Prompt;

namespace ShipLean.UnitTest.Demos;

[TestFixture]
public class DemoPromptFileSettingsTests
{
    [Test]
    public void FromConfiguration_WhenUnset_ShouldNotUseTheTool()
    {
        DemoPromptFileSettings.FromConfiguration(new ConfigurationBuilder().Build()).UseTool.ShouldBeFalse();
    }

    [TestCase("true", true)]
    [TestCase("false", false)]
    public void FromConfiguration_WhenSet_ShouldReadIt(string value, bool expected)
    {
        DemoPromptFileSettings.FromConfiguration(With(value)).UseTool.ShouldBe(expected);
    }

    [Test]
    public void FromConfiguration_WhenTheValueIsBad_ShouldNameTheSetting()
    {
        var error = Should.Throw<InvalidOperationException>(() => DemoPromptFileSettings.FromConfiguration(With("yes")));

        error.Message.ShouldContain("SHIPLEAN_DEMO_PROMPT_FILE_TOOL");
    }

    private static IConfiguration With(string value) => new ConfigurationBuilder()
        .AddInMemoryCollection(new Dictionary<string, string?> { [DemoPromptFileSettings.ConfigKey] = value })
        .Build();
}
