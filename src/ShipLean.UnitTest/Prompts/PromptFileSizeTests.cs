using ShipLean.Application.Features.Prompts.Files;

namespace ShipLean.UnitTest.Prompts;

[TestFixture]
public class PromptFileSizeTests
{
    [TestCase(410, "0.4 KB")]
    [TestCase(12_595, "12.3 KB")]
    [TestCase(65_536, "64 KB")]
    [TestCase(1_024, "1 KB")]
    [TestCase(256, "0.3 KB")]
    public void Label_WhenGivenBytes_ShouldRoundToOneDecimal(int bytes, string label)
    {
        PromptFileSize.Label(bytes).ShouldBe(label);
    }
}
