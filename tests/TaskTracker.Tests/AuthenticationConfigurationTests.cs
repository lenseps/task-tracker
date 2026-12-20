using System.Net;
using Microsoft.Data.Sqlite;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;
using TaskTracker.Infrastructure.Data;
using TaskTracker.Infrastructure.Identity;

namespace TaskTracker.Tests;

public class AuthenticationConfigurationTests : IDisposable
{
    private readonly TestApplicationFactory _factory = new("Testing");

    public void Dispose()
    {
        _factory.Dispose();
    }

    [Fact]
    public async Task IdentityAndAuthorizationServicesAreRegistered()
    {
        using var scope = _factory.Services.CreateScope();
        var services = scope.ServiceProvider;

        Assert.Equal("Testing", services.GetRequiredService<IWebHostEnvironment>().EnvironmentName);
        Assert.NotNull(services.GetRequiredService<UserManager<ApplicationUser>>());
        Assert.NotNull(services.GetRequiredService<SignInManager<ApplicationUser>>());
        Assert.NotNull(services.GetRequiredService<IAuthorizationService>());
        Assert.Equal(
            "Microsoft.EntityFrameworkCore.Sqlite",
            services.GetRequiredService<ApplicationDbContext>().Database.ProviderName);

        var schemes = services.GetRequiredService<IAuthenticationSchemeProvider>();
        Assert.NotNull(await schemes.GetSchemeAsync(IdentityConstants.ApplicationScheme));

        var cookieOptions = services.GetRequiredService<IOptionsMonitor<CookieAuthenticationOptions>>()
            .Get(IdentityConstants.ApplicationScheme);
        Assert.True(cookieOptions.Cookie.HttpOnly);
        Assert.Equal(SameSiteMode.Lax, cookieOptions.Cookie.SameSite);
        Assert.Equal(CookieSecurePolicy.SameAsRequest, cookieOptions.Cookie.SecurePolicy);
        Assert.Equal(TimeSpan.FromDays(14), cookieOptions.ExpireTimeSpan);
        Assert.True(cookieOptions.SlidingExpiration);
    }

    [Fact]
    public void CookieIsSecureInProduction()
    {
        using var factory = new TestApplicationFactory("Production");
        var cookieOptions = factory.Services
            .GetRequiredService<IOptionsMonitor<CookieAuthenticationOptions>>()
            .Get(IdentityConstants.ApplicationScheme);

        Assert.Equal(CookieSecurePolicy.Always, cookieOptions.Cookie.SecurePolicy);
    }

    [Fact]
    public async Task ProtectedApiEndpointReturnsUnauthorizedAndAnonymousEndpointIsAccessible()
    {
        using var client = _factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            AllowAutoRedirect = false,
            BaseAddress = new Uri("https://localhost")
        });

        var protectedResponse = await client.GetAsync("/test/protected");
        var anonymousResponse = await client.GetAsync("/test/anonymous");
        var forbiddenResponse = await client.GetAsync("/test/forbidden");

        Assert.Equal(HttpStatusCode.Unauthorized, protectedResponse.StatusCode);
        Assert.Null(protectedResponse.Headers.Location);
        Assert.Equal(HttpStatusCode.OK, anonymousResponse.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, forbiddenResponse.StatusCode);
        Assert.Null(forbiddenResponse.Headers.Location);
    }
}

public sealed class TestApplicationFactory : WebApplicationFactory<Program>
{
    private readonly string _environmentName;
    private readonly SqliteConnection _connection = new("Data Source=:memory:");

    public TestApplicationFactory(string environmentName)
    {
        _environmentName = environmentName;
        _connection.Open();
    }

    internal SqliteConnection Connection => _connection;

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment(_environmentName);
        builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<DbContextOptions<ApplicationDbContext>>();
            services.AddDbContext<ApplicationDbContext>(options =>
                options.UseSqlite(_connection));
        });
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);

        if (disposing)
        {
            _connection.Dispose();
        }
    }
}
