using ShipLean.Contracts.Demos.Assets;

namespace ShipLean.UnitTest.Demos.Assets;

[TestFixture]
public class DemoAssetLinksTests
{
    [TestCase("a.MP3", "asset-2.mp3")]
    [TestCase("a", "asset-2.bin")]
    [TestCase("a.", "asset-2.bin")]
    [TestCase("x.tar.gz", "asset-2.gz")]
    [TestCase("a.m'p3", "asset-2.bin")]
    [TestCase("a.verylongextension", "asset-2.bin")]
    [TestCase("a.12345678", "asset-2.12345678")]
    [TestCase("a.123456789", "asset-2.123456789")]
    [TestCase("a.123456789012", "asset-2.123456789012")]
    [TestCase("a.1234567890123", "asset-2.bin")]
    [TestCase("a.safetensors", "asset-2.safetensors")]
    [TestCase("a.SafeTensors", "asset-2.safetensors")]
    [TestCase("x; rm -rf ~.mp3", "asset-2.mp3")]
    [TestCase("a.m p3", "asset-2.bin")]
    [TestCase(".mp3", "asset-2.mp3")]
    public void LocalName_WhenGivenAFileName_ShouldKeepOnlyASafeExtension(string fileName, string expected)
    {
        DemoAssetLinks.LocalName(2, fileName).ShouldBe(expected);
    }

    [Test]
    public void LocalName_WhenTheFileNameHasUnicodeLetters_ShouldUseBin()
    {
        DemoAssetLinks.LocalName(7, "song.mp\u0663").ShouldBe("asset-7.bin");
    }

    [Test]
    public void Links_WhenBuilt_ShouldPutTheTokenInTheQueryOfTheRightRoute()
    {
        var download = DemoAssetLinks.Download("https://shiplean.example/", "tok-en_1");
        var upload = DemoAssetLinks.Upload("https://shiplean.example", "a b");

        (download, upload).ShouldBe(("https://shiplean.example/api/downloads/demo-asset?token=tok-en_1", "https://shiplean.example/api/uploads/demo-asset?token=a%20b"));
    }
}
