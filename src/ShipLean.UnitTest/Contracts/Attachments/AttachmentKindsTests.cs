using System.Text.Json;
using ShipLean.Contracts.Attachments;
using ShipLean.UnitTest.Dtos;
using Shouldly;

namespace ShipLean.UnitTest.Contracts.Attachments;

[TestFixture]
public class AttachmentKindsTests
{
    [TestCase("demo.mp4", "video/mp4")]
    [TestCase("demo.webm", "video/webm")]
    [TestCase("demo.mov", "video/quicktime")]
    [TestCase("demo.txt", "video/mp4")]
    [TestCase("demo.mp4", "video/mp4; codecs=avc1")]
    public void Of_WhenContentTypeIsVideo_ShouldBeVideo(string name, string contentType)
    {
        AttachmentKinds.Of(name, contentType).ShouldBe(AttachmentKind.Video);
    }

    [Test]
    public void Of_WhenOctetStreamWithVideoName_ShouldBeFile()
    {
        AttachmentKinds.Of("demo.mp4", "application/octet-stream").ShouldBe(AttachmentKind.File);
    }

    [Test]
    public void Kind_WhenSerialized_ShouldBeVideoString()
    {
        JsonSerializer.Serialize(AttachmentKind.Video, ApiJson.CreateOptions()).ShouldBe("\"video\"");
    }
}
