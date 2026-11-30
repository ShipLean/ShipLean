namespace ShipLean.Application.Features.Demos.Prompt;

/// <summary>C3: the one place ShipLean names the demo image. The handover prompt reads it through the <c>{{demo_image}}</c> placeholder.</summary>
public static class DemoImage
{
    // To update the image for handover demos, change this one line to the new published digest.
    public const string Reference = "ghcr.io/shiplean/shiplean-demo@sha256:70ebd6b374cb5e82503649d36ab9c15a51dc8b1445c2b503663e08c4dd3d6a81";
}
