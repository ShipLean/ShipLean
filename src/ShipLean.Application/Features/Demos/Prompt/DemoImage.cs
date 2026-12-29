namespace ShipLean.Application.Features.Demos.Prompt;

/// <summary>C3: the one place ShipLean names the demo image. The handover prompt reads it through the <c>{{demo_image}}</c> placeholder.</summary>
public static class DemoImage
{
    // To update the image for handover demos, change this one line to the new published digest.
    public const string Reference = "ghcr.io/shiplean/shiplean-demo@sha256:e1b2aeac10282b3738155b3364db4d04efd616c2565b4b8abb086511d066ca52";
}
