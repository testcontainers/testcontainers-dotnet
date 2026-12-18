namespace Testcontainers.Tests;

using System.IO;
using System.Linq;
using System.Text.Json;
using Microsoft.Extensions.Logging.Abstractions;

public sealed class CredsHelperProviderTest
{
    private const string DockerRegistry = "https://index.docker.io/v1/";

    static CredsHelperProviderTest()
    {
        Environment.SetEnvironmentVariable("PATH", string.Join(Path.PathSeparator, (Environment.GetEnvironmentVariable("PATH") ?? string.Empty)
            .Split(Path.PathSeparator)
            .Prepend(Path.Combine(Environment.CurrentDirectory, "Assets", "credHelpers"))
            .Distinct()));
    }

    public static bool IsWindows
    {
        get
        {
            return OperatingSystem.IsWindows();
        }
    }

    [Theory(SkipUnless = nameof(IsWindows), Skip = "Only Windows looks credential helpers up by their PATHEXT extension.")]
    [InlineData("password")]
    [InlineData("relative")]
    public void ShouldGetAuthConfigFromScriptConfiguredWithoutExtension(string credHelperName)
    {
        // Given
        var jsonDocument = "{\"credHelpers\":{\"" + DockerRegistry + "\":\"" + credHelperName + "\"}}";
        var jsonElement = JsonDocument.Parse(jsonDocument).RootElement;

        // When
        var authenticationProvider = new CredsHelperProvider(jsonElement, NullLogger.Instance);
        var authConfig = authenticationProvider.GetAuthConfig(DockerRegistry);

        // Then
        Assert.NotNull(authConfig);
        Assert.Equal("username", authConfig.Username);
        Assert.Equal("password", authConfig.Password);
    }
}
