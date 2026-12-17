namespace ShipLean.Application.Features.Demos.Prompt;

/// <summary>C3: the one place ShipLean names the demo image. The handover prompt reads it through the <c>{{demo_image}}</c> placeholder.</summary>
public static class DemoImage
{
    // To update the image for handover demos, change this one line to the new published digest.
    public const string Reference = "ghcr.io/shiplean/shiplean-demo@sha256:a5c2aa9df2ba8ed0040bc79cdb3c10db4b78de369d0b148d442404637b7c3dcc";
}
