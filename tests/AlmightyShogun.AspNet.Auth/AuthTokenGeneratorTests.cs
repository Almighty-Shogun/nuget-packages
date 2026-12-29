using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using Microsoft.Extensions.Time.Testing;
using Microsoft.IdentityModel.JsonWebTokens;

namespace AlmightyShogun.AspNet.Auth.Tests;

public sealed class AuthTokenGeneratorTests
{
    private static readonly JsonWebTokenHandler _tokenHandler = new();

    private static readonly AuthOptions _scoped = TestConfiguration.Options with
    {
        Hosts = new Dictionary<string, string> { ["admin.example.com"] = "admin" }
    };

    [Fact]
    public async Task Generate_WhenCalled_ReturnsATokenSignedWithTheSecretForTheIssuer()
    {
        AuthToken token = Generator(TestConfiguration.Options, null).Generate([]);

        TokenValidationResult result = await _tokenHandler.ValidateTokenAsync(token.Token, new TokenValidationParameters
        {
            ValidIssuer = TestConfiguration.Issuer,
            ValidAudience = TestConfiguration.DefaultApp,
            IssuerSigningKey = AuthSigningKey.Create(TestConfiguration.Secret),
            // The fixed clock lies in the past of the system clock that validation reads; these tests check the signature.
            ValidateLifetime = false
        });

        Assert.True(result.IsValid, result.Exception?.Message);
        Assert.Equal(SecurityAlgorithms.HmacSha256, _tokenHandler.ReadJsonWebToken(token.Token).Alg);
    }

    [Fact]
    public async Task Generate_WhenSignedWithAnotherSecret_FailsValidation()
    {
        AuthToken token = Generator(TestConfiguration.Options with { Secret = new string('x', 32) }, null).Generate([]);

        TokenValidationResult result = await _tokenHandler.ValidateTokenAsync(token.Token, new TokenValidationParameters
        {
            ValidIssuer = TestConfiguration.Issuer,
            ValidAudience = TestConfiguration.DefaultApp,
            IssuerSigningKey = AuthSigningKey.Create(TestConfiguration.Secret),
            // The fixed clock lies in the past of the system clock that validation reads; these tests check the signature.
            ValidateLifetime = false
        });

        Assert.False(result.IsValid);
    }

    [Fact]
    public void Generate_WhenClaimsAreGiven_WritesEachClaimIntoTheToken()
    {
        AuthToken token = Generator(TestConfiguration.Options, null).Generate([
            new Claim(AuthClaimTypes.UserId, "0195f0c8-9a1e-7d3f-8b21-5c9a4e2f7d10"),
            new Claim(AuthClaimTypes.Permission, "users.read"),
            new Claim(AuthClaimTypes.Permission, "orders.read")
        ]);

        JsonWebToken jwt = _tokenHandler.ReadJsonWebToken(token.Token);

        Assert.Equal("0195f0c8-9a1e-7d3f-8b21-5c9a4e2f7d10", jwt.GetClaim(AuthClaimTypes.UserId).Value);
        Assert.Equal(
            ["users.read", "orders.read"],
            jwt.Claims.Where(claim => claim.Type == AuthClaimTypes.Permission).Select(claim => claim.Value)
        );
        Assert.Equal(TestConfiguration.Issuer, jwt.Issuer);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(60)]
    [InlineData(1440)]
    public void Generate_WhenCalled_ExpiresAfterTheAccessTokenLifetimeFromTheClock(int minutes)
    {
        AuthToken token = Generator(TestConfiguration.Options with { AccessTokenMinutes = minutes }, null).Generate([]);

        DateTimeOffset expected = TestConfiguration.Now.AddMinutes(minutes);

        Assert.Equal(expected, token.ExpiresAt);
        Assert.Equal(TimeSpan.Zero, token.ExpiresAt.Offset);
        Assert.Equal(expected.UtcDateTime, _tokenHandler.ReadJsonWebToken(token.Token).ValidTo);
    }

    [Fact]
    public void Generate_WhenCalled_IssuesTheTokenAtTheClockTime()
    {
        JsonWebToken jwt = _tokenHandler.ReadJsonWebToken(Generator(TestConfiguration.Options, null).Generate([]).Token);

        Assert.Equal(TestConfiguration.Now.UtcDateTime, jwt.IssuedAt);
        Assert.Equal(TestConfiguration.Now.UtcDateTime, jwt.ValidFrom);
    }

    [Fact]
    public void Generate_WhenTheClockMoves_UsesTheCurrentClockTime()
    {
        FakeTimeProvider timeProvider = new(TestConfiguration.Now);
        AuthTokenGenerator generator = Generator(TestConfiguration.Options, null, timeProvider);

        AuthToken first = generator.Generate([]);
        timeProvider.Advance(TimeSpan.FromMinutes(5));
        AuthToken second = generator.Generate([]);

        Assert.Equal(TestConfiguration.Now.AddMinutes(60), first.ExpiresAt);
        Assert.Equal(TestConfiguration.Now.AddMinutes(65), second.ExpiresAt);
        Assert.Equal(TestConfiguration.Now.AddMinutes(5).UtcDateTime, _tokenHandler.ReadJsonWebToken(second.Token).IssuedAt);
    }

    [Fact]
    public void Generate_WhenScopingIsOff_UsesDefaultAppAsTheAudience()
    {
        AuthToken token = Generator(TestConfiguration.Options, "admin.example.com").Generate([]);

        Assert.Equal([TestConfiguration.DefaultApp], _tokenHandler.ReadJsonWebToken(token.Token).Audiences);
    }

    [Fact]
    public void Generate_WhenScopingIsOn_UsesTheAppOfTheRequestHost()
    {
        AuthToken token = Generator(_scoped, "admin.example.com").Generate([]);

        Assert.Equal(["admin"], _tokenHandler.ReadJsonWebToken(token.Token).Audiences);
    }

    [Theory]
    [InlineData("unknown.example.com")]
    [InlineData(null)]
    public void Generate_WhenScopingIsOnAndTheHostMapsToNoApp_ThrowsUnknownAppExceptionInsteadOfUsingDefaultApp(string? host)
    {
        var exception = Assert.Throws<UnknownAppException>(() => Generator(_scoped, host).Generate([]));

        Assert.Equal(host, exception.Host);
    }

    [Theory]
    [InlineData("admin.example.com")]
    [InlineData("unknown.example.com")]
    [InlineData(null)]
    public void Generate_WhenAnAudienceIsGiven_UsesItWhateverTheHost(string? host)
    {
        AuthToken token = Generator(_scoped, host).Generate([], "example-admin");

        Assert.Equal(["example-admin"], _tokenHandler.ReadJsonWebToken(token.Token).Audiences);
    }

    [Fact]
    public void Generate_WhenScopingIsOffAndNoDefaultAppIsSet_ThrowsInvalidOperationException()
    {
        AuthTokenGenerator generator = Generator(TestConfiguration.Options with { DefaultApp = null }, null);

        var exception = Assert.Throws<InvalidOperationException>(() => generator.Generate([]));

        Assert.StartsWith("No audience could be resolved.", exception.Message);
    }

    [Fact]
    public void Constructor_WhenTheSecretIsTooShort_Throws()
    {
        Assert.Throws<InvalidOperationException>(() => Generator(TestConfiguration.Options with { Secret = "short" }, null));
    }

    private static AuthTokenGenerator Generator(AuthOptions options, string? requestHost, TimeProvider? timeProvider = null)
    {
        DefaultHttpContext? httpContext = null;

        if (requestHost is not null)
        {
            httpContext = new DefaultHttpContext();
            httpContext.Request.Host = new HostString(requestHost);
        }

        IOptions<AuthOptions> authOptions = Options.Create(options);

        return new AuthTokenGenerator(
            authOptions,
            new AppHostResolver(authOptions, new HttpContextAccessor { HttpContext = httpContext }),
            timeProvider ?? new FakeTimeProvider(TestConfiguration.Now)
        );
    }
}
