namespace ShipLean.Application.Features.Demos.Prompt;

/// <summary>C3: the one place ShipLean names the demo image. The handover prompt reads it through the <c>{{demo_image}}</c> placeholder.</summary>
public static class DemoImage
{
    // To update the image for handover demos, change this one line to the new published digest.
    public const string Reference = "ghcr.io/shiplean/shiplean-demo@sha256:e9ce4e8b87a2ff5bef84ad10d4147ac3fac9c8e792907b60a19a3666b8c7a549";
}
