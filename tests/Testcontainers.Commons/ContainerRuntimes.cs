namespace DotNet.Testcontainers.Commons;

/// <summary>
/// Container runtimes the CI runs the tests against.
/// </summary>
/// <remarks>
/// Mark a test with <c>[Trait(ContainerRuntimes.Unsupported, ContainerRuntimes.Podman)]</c>
/// to skip it on Podman. The values match the test project '.container-runtimes' files.
/// </remarks>
[PublicAPI]
public static class ContainerRuntimes
{
    /// <summary>
    /// Trait name. The CI skips a test if the trait value matches the container runtime of the job.
    /// </summary>
    public const string Unsupported = "UnsupportedContainerRuntime";

    /// <summary>
    /// Docker container runtime.
    /// </summary>
    public const string Docker = "docker";

    /// <summary>
    /// Podman container runtime.
    /// </summary>
    public const string Podman = "podman";
}
