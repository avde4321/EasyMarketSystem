using TestDeIa.Client.Options;

namespace TestDeIa.Tests.Client;

public sealed class ApiOptionsTests
{
    [Fact]
    public void ResolveBaseAddress_UsesClientOriginWhenNoApiOriginIsConfigured()
    {
        var options = new ApiOptions();

        var result = options.ResolveBaseAddress("https://demo.example.com/", isDevelopment: false);

        Assert.Equal(new Uri("https://demo.example.com/"), result);
    }

    [Fact]
    public void ResolveBaseAddress_UsesLoopbackClientOriginForIisDiagnostics()
    {
        var result = new ApiOptions().ResolveBaseAddress("http://127.0.0.1:8081/", isDevelopment: false);
        Assert.Equal(new Uri("http://127.0.0.1:8081/"), result);
    }

    [Fact]
    public void ResolveBaseAddress_UsesExplicitApiOriginWhenConfigured()
    {
        var options = new ApiOptions { BaseUrl = "https://api.example.com/" };

        var result = options.ResolveBaseAddress("https://demo.example.com/", isDevelopment: false);

        Assert.Equal(new Uri("https://api.example.com/"), result);
    }

    [Fact]
    public void ResolveBaseAddress_AllowsLocalHttpDuringDevelopment()
    {
        var options = new ApiOptions { BaseUrl = "http://localhost:5002/" };

        var result = options.ResolveBaseAddress("http://localhost:5159/", isDevelopment: true);

        Assert.Equal(new Uri("http://localhost:5002/"), result);
    }

    [Theory]
    [InlineData("https://api.example.com/v1/")]
    [InlineData("http://api.example.com/")]
    [InlineData("not-a-url")]
    public void ResolveBaseAddress_RejectsInvalidConfiguredOrigins(string baseUrl)
    {
        var options = new ApiOptions { BaseUrl = baseUrl };

        Assert.Throws<InvalidOperationException>(() => options.ResolveBaseAddress("https://demo.example.com/", isDevelopment: false));
    }

    [Theory]
    [InlineData("http://api.example.com/")]
    [InlineData("https://localhost:5002/")]
    public void ResolveBaseAddress_RejectsInsecureOriginsOutsideDevelopment(string baseUrl)
    {
        var options = new ApiOptions { BaseUrl = baseUrl };

        Assert.Throws<InvalidOperationException>(() => options.ResolveBaseAddress("https://demo.example.com/", isDevelopment: false));
    }
}
