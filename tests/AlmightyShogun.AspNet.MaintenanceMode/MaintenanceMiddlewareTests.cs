using System.Net;
using System.Globalization;
using Microsoft.AspNetCore.Http;
using AlmightyShogun.AspNet.Core;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.Extensions.DependencyInjection;

namespace AlmightyShogun.AspNet.MaintenanceMode.Tests;

public sealed class MaintenanceMiddlewareTests
{
    private bool _nextCalled;

    private readonly FakeTimeProvider _timeProvider = new(_now);

    // Far from the real clock, so a test that reads the system time instead of the TimeProvider fails.
    private static readonly DateTimeOffset _now = new(2035, 6, 1, 12, 0, 0, TimeSpan.Zero);

    private static readonly IHttpErrorResponseWriter _responseWriter = new ServiceCollection()
        .AddHttpErrorResponseWriter()
        .BuildServiceProvider()
        .GetRequiredService<IHttpErrorResponseWriter>();

    [Fact]
    public async Task InvokeAsync_WhenMaintenanceIsDisabled_CallsNext()
    {
        DefaultHttpContext context = Context("/orders");

        await Invoke(new FakeMaintenanceStore(), context);

        Assert.True(_nextCalled);
        Assert.Equal(StatusCodes.Status200OK, context.Response.StatusCode);
        Assert.False(context.Response.Headers.ContainsKey("Cache-Control"));
    }

    [Fact]
    public async Task InvokeAsync_WhenTheWindowStartsLater_CallsNext()
    {
        DefaultHttpContext context = Context("/orders");

        await Invoke(Enabled(new PersistedMaintenanceState { IsEnabled = true, StartsAt = _now.AddSeconds(1) }), context);

        Assert.True(_nextCalled);
    }

    [Fact]
    public async Task InvokeAsync_WhenTheWindowStartedByTheTimeProvider_BlocksTheRequest()
    {
        DefaultHttpContext context = Context("/orders");

        await Invoke(Enabled(new PersistedMaintenanceState { IsEnabled = true, StartsAt = _now.AddMinutes(-1) }), context);

        Assert.False(_nextCalled);
        Assert.Equal(StatusCodes.Status503ServiceUnavailable, context.Response.StatusCode);
    }

    [Fact]
    public async Task InvokeAsync_WhenTheWindowExpiredWithAutoDisable_CallsNext()
    {
        PersistedMaintenanceState state = new() { IsEnabled = true, EndsAt = _now, AutoDisableWhenExpired = true };
        DefaultHttpContext context = Context("/orders");

        await Invoke(Enabled(state), context);

        Assert.True(_nextCalled);
    }

    [Fact]
    public async Task InvokeAsync_WhenARequestIsBlocked_Writes503WithTheMessageAndNoStore()
    {
        DefaultHttpContext context = Context("/orders");

        await Invoke(Enabled(new PersistedMaintenanceState { IsEnabled = true, Message = "Upgrading" }), context);

        HttpErrorResponse body = await ResponseBody.ReadJson<HttpErrorResponse>(context.Response.Body);

        Assert.False(_nextCalled);
        Assert.Equal(StatusCodes.Status503ServiceUnavailable, context.Response.StatusCode);
        Assert.Equal(new HttpErrorResponse { Code = 503, Error = "service_unavailable", ErrorDescription = "Upgrading" }, body);
        Assert.Equal("no-store", context.Response.Headers.CacheControl);
    }

    [Theory]
    [InlineData("HEAD")]
    [InlineData("OPTIONS")]
    [InlineData("POST")]
    [InlineData("DELETE")]
    public async Task InvokeAsync_WhenTheMethodIsNotGet_BlocksItTheSameWay(string method)
    {
        DefaultHttpContext context = Context("/orders", method: method);

        await Invoke(Enabled(), context);

        Assert.False(_nextCalled);
        Assert.Equal(StatusCodes.Status503ServiceUnavailable, context.Response.StatusCode);
        Assert.Equal("no-store", context.Response.Headers.CacheControl);
    }

    [Theory]
    [InlineData("text/html")]
    [InlineData("TEXT/HTML")]
    [InlineData("text/html,application/xhtml+xml,application/xml;q=0.9,*/*;q=0.8")]
    public async Task InvokeAsync_WhenRedirectIsOnAndTheClientAcceptsHtml_RedirectsWithNoStore(string accept)
    {
        DefaultHttpContext context = Context("/orders", accept);

        await Invoke(Enabled(new PersistedMaintenanceState { IsEnabled = true, RedirectBlockedRequests = true }), context);

        Assert.False(_nextCalled);
        Assert.Equal(StatusCodes.Status302Found, context.Response.StatusCode);
        Assert.Equal("/maintenance", context.Response.Headers.Location);
        Assert.Equal("no-store", context.Response.Headers.CacheControl);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("*/*")]
    [InlineData("application/json")]
    [InlineData("text/html;q=0, application/json")]
    public async Task InvokeAsync_WhenRedirectIsOnButHtmlIsNotAccepted_Writes503(string? accept)
    {
        DefaultHttpContext context = Context("/orders", accept);

        await Invoke(Enabled(new PersistedMaintenanceState { IsEnabled = true, RedirectBlockedRequests = true }), context);

        Assert.Equal(StatusCodes.Status503ServiceUnavailable, context.Response.StatusCode);
        Assert.False(context.Response.Headers.ContainsKey("Location"));
    }

    [Fact]
    public async Task InvokeAsync_WhenRedirectIsOff_Writes503AlsoForHtml()
    {
        DefaultHttpContext context = Context("/orders", "text/html");

        await Invoke(Enabled(new PersistedMaintenanceState { IsEnabled = true, RedirectBlockedRequests = false }), context);

        Assert.Equal(StatusCodes.Status503ServiceUnavailable, context.Response.StatusCode);
    }

    [Fact]
    public async Task InvokeAsync_WhenThereIsAPathBase_RedirectsBelowIt()
    {
        DefaultHttpContext context = Context("/orders", "text/html", pathBase: "/app");

        await Invoke(Enabled(new PersistedMaintenanceState { IsEnabled = true, RedirectBlockedRequests = true }), context);

        Assert.Equal("/app/maintenance", context.Response.Headers.Location);
    }

    [Fact]
    public async Task InvokeAsync_WhenTheMaintenancePathIsConfigured_RedirectsToItNormalized()
    {
        DefaultHttpContext context = Context("/orders", "text/html");
        PersistedMaintenanceState state = new() { IsEnabled = true, RedirectBlockedRequests = true };

        await Invoke(Enabled(state), context, new MaintenanceOptions { MaintenancePath = "status/" });

        Assert.Equal("/status", context.Response.Headers.Location);
    }

    [Theory]
    [InlineData(400, "1")]
    [InlineData(90_500, "91")]
    [InlineData(7_200_000, "7200")]
    public async Task InvokeAsync_WhenTheWindowHasAnEnd_SetsRetryAfterInWholeSeconds(int endsInMilliseconds, string expected)
    {
        DefaultHttpContext context = Context("/orders");

        PersistedMaintenanceState state = new() { IsEnabled = true, EndsAt = _now.AddMilliseconds(endsInMilliseconds) };

        await Invoke(Enabled(state), context);

        Assert.Equal(expected, context.Response.Headers.RetryAfter);
    }

    [Fact]
    public async Task InvokeAsync_WhenTheCultureGroupsDigits_WritesRetryAfterInTheInvariantCulture()
    {
        CultureInfo original = CultureInfo.CurrentCulture;
        DefaultHttpContext context = Context("/orders");

        try
        {
            CultureInfo.CurrentCulture = new CultureInfo("de-DE") { NumberFormat = { NumberGroupSeparator = "." } };

            await Invoke(Enabled(new PersistedMaintenanceState { IsEnabled = true, EndsAt = _now.AddDays(1) }), context);
        }
        finally
        {
            CultureInfo.CurrentCulture = original;
        }

        Assert.Equal("86400", context.Response.Headers.RetryAfter);
    }

    [Theory]
    [InlineData(-60)]
    [InlineData(0)]
    [InlineData(null)]
    public async Task InvokeAsync_WhenTheEndIsMissingOrPassed_OmitsRetryAfter(int? endsInSeconds)
    {
        DateTimeOffset? endsAt = endsInSeconds is { } seconds ? _now.AddSeconds(seconds) : null;
        DefaultHttpContext context = Context("/orders");

        await Invoke(Enabled(new PersistedMaintenanceState { IsEnabled = true, EndsAt = endsAt }), context);

        Assert.Equal(StatusCodes.Status503ServiceUnavailable, context.Response.StatusCode);
        Assert.False(context.Response.Headers.ContainsKey("Retry-After"));
    }

    [Fact]
    public async Task InvokeAsync_WhenTheRedirectedWindowHasAnEnd_SetsRetryAfter()
    {
        PersistedMaintenanceState state = new() { IsEnabled = true, RedirectBlockedRequests = true, EndsAt = _now.AddMinutes(2) };
        DefaultHttpContext context = Context("/orders", "text/html");

        await Invoke(Enabled(state), context);

        Assert.Equal(StatusCodes.Status302Found, context.Response.StatusCode);
        Assert.Equal("120", context.Response.Headers.RetryAfter);
    }

    [Theory]
    [InlineData("10.0.0.1", "10.0.0.1", true)]
    [InlineData("10.0.0.1", "10.0.0.2", false)]
    [InlineData("10.0.0.1", "::ffff:10.0.0.1", true)]
    [InlineData("::ffff:10.0.0.1", "10.0.0.1", true)]
    [InlineData("2001:db8::1", "2001:db8::1", true)]
    [InlineData("fe80::1", "fe80::1%3", true)]
    [InlineData("fe80::1%3", "fe80::1%3", true)]
    [InlineData("fe80::1%3", "fe80::1%4", false)]
    [InlineData("fe80::1%3", "fe80::1", false)]
    public async Task InvokeAsync_WhenTheClientAddressIsChecked_AllowsOnlyListedAddresses(string entry, string remote, bool allowed)
    {
        DefaultHttpContext context = Context("/orders", remote: remote);

        await Invoke(Enabled(new PersistedMaintenanceState { IsEnabled = true, AllowedIpAddresses = [entry] }), context);

        Assert.Equal(allowed, _nextCalled);
        Assert.Equal(allowed ? StatusCodes.Status200OK : StatusCodes.Status503ServiceUnavailable, context.Response.StatusCode);
    }

    [Fact]
    public async Task InvokeAsync_WhenTheClientAddressIsUnknown_BlocksTheRequest()
    {
        DefaultHttpContext context = Context("/orders");

        await Invoke(Enabled(new PersistedMaintenanceState { IsEnabled = true, AllowedIpAddresses = ["10.0.0.1"] }), context);

        Assert.False(_nextCalled);
    }

    [Theory]
    [InlineData("/health", "/health", true)]
    [InlineData("/health", "/health/", true)]
    [InlineData("/health", "/health//", true)]
    [InlineData("/health", "/HEALTH", true)]
    [InlineData("/health/", "/health", true)]
    [InlineData("health", "/health", true)]
    [InlineData("/health", "/health/live", false)]
    [InlineData("/health", "/healthz", false)]
    [InlineData("/health/live", "/health%2Flive", false)]
    public async Task InvokeAsync_WhenAnExactPathIsAllowed_AllowsOnlyThatPath(string allowedPath, string requestPath, bool allowed)
    {
        DefaultHttpContext context = Context(requestPath);

        await Invoke(Enabled(new PersistedMaintenanceState { IsEnabled = true, AllowedPaths = [allowedPath] }), context);

        Assert.Equal(allowed, _nextCalled);
    }

    [Theory]
    [InlineData("/api", "/api", true)]
    [InlineData("/api", "/api/", true)]
    [InlineData("/api", "/api/orders", true)]
    [InlineData("/api", "/API/Orders", true)]
    [InlineData("/api/", "/api/orders", true)]
    [InlineData("/api", "/apis", false)]
    [InlineData("/api", "/api-docs", false)]
    [InlineData("/api", "/api%2Forders", false)]
    [InlineData("/api/admin", "/api%2Fadmin", false)]
    public async Task InvokeAsync_WhenAPathPrefixIsAllowed_MatchesWholeSegments(string prefix, string requestPath, bool allowed)
    {
        DefaultHttpContext context = Context(requestPath);

        await Invoke(Enabled(new PersistedMaintenanceState { IsEnabled = true, AllowedPathPrefixes = [prefix] }), context);

        Assert.Equal(allowed, _nextCalled);
    }

    [Fact]
    public async Task InvokeAsync_WhenThereIsAPathBase_MatchesAllowedPathsBelowIt()
    {
        DefaultHttpContext context = Context("/health", pathBase: "/app");

        await Invoke(Enabled(new PersistedMaintenanceState { IsEnabled = true, AllowedPaths = ["/health"] }), context);

        Assert.True(_nextCalled);
    }

    [Theory]
    [InlineData("/maintenance", "")]
    [InlineData("/maintenance/", "")]
    [InlineData("/MAINTENANCE", "")]
    [InlineData("/maintenance", "/app")]
    public async Task InvokeAsync_WhenTheDetailsAreRequestedDuringMaintenance_Writes503WithTheDetails(string path, string pathBase)
    {
        PersistedMaintenanceState state = new()
        {
            IsEnabled = true,
            Message = "Upgrading",
            StartsAt = _now.AddMinutes(-5),
            EndsAt = _now.AddMinutes(10),
            EnabledAt = _now.AddMinutes(-6),
            RedirectBlockedRequests = true
        };
        DefaultHttpContext context = Context(path, "text/html", pathBase: pathBase);

        await Invoke(Enabled(state), context);

        MaintenanceResponse body = await ResponseBody.ReadJson<MaintenanceResponse>(context.Response.Body);

        Assert.False(_nextCalled);
        Assert.Equal(StatusCodes.Status503ServiceUnavailable, context.Response.StatusCode);
        Assert.Equal(
            new MaintenanceResponse
            {
                Message = "Upgrading",
                StartsAt = _now.AddMinutes(-5),
                EndsAt = _now.AddMinutes(10),
                EnabledAt = _now.AddMinutes(-6)
            },
            body
        );
        Assert.Equal("no-store", context.Response.Headers.CacheControl);
        Assert.Equal("600", context.Response.Headers.RetryAfter);
    }

    [Theory]
    [InlineData("/maintenance")]
    [InlineData("/maintenance/")]
    public async Task InvokeAsync_WhenTheDetailsAreRequestedWithoutMaintenance_Returns404(string path)
    {
        DefaultHttpContext context = Context(path);

        await Invoke(new FakeMaintenanceStore(), context);

        Assert.False(_nextCalled);
        Assert.Equal(StatusCodes.Status404NotFound, context.Response.StatusCode);
        Assert.Equal(0, context.Response.Body.Length);
    }

    [Fact]
    public async Task InvokeAsync_WhenTheDetailsAreRequestedBeforeTheWindowStarts_Returns404()
    {
        DefaultHttpContext context = Context("/maintenance");

        await Invoke(Enabled(new PersistedMaintenanceState { IsEnabled = true, StartsAt = _now.AddMinutes(1) }), context);

        Assert.Equal(StatusCodes.Status404NotFound, context.Response.StatusCode);
    }

    [Fact]
    public async Task InvokeAsync_WhenTheMaintenancePathIsConfigured_ServesTheDetailsThere()
    {
        DefaultHttpContext details = Context("/status/");
        DefaultHttpContext defaultPath = Context("/maintenance");
        MaintenanceOptions options = new() { MaintenancePath = "/status" };

        await Invoke(Enabled(new PersistedMaintenanceState { IsEnabled = true, Message = "Upgrading" }), details, options);
        await Invoke(Enabled(new PersistedMaintenanceState { IsEnabled = true, Message = "Upgrading" }), defaultPath, options);

        Assert.Equal("Upgrading", (await ResponseBody.ReadJson<MaintenanceResponse>(details.Response.Body)).Message);
        Assert.Equal("service_unavailable", (await ResponseBody.ReadJson<HttpErrorResponse>(defaultPath.Response.Body)).Error);
    }

    [Fact]
    public async Task InvokeAsync_WhenTheMaintenancePathIsBlank_ServesTheDetailsAtTheDefaultPath()
    {
        DefaultHttpContext context = Context("/maintenance");

        await Invoke(Enabled(), context, new MaintenanceOptions { MaintenancePath = " " });

        Assert.NotNull((await ResponseBody.ReadJson<MaintenanceResponse>(context.Response.Body)).Message);
    }

    [Theory]
    [InlineData(null, StatusCodes.Status503ServiceUnavailable)]
    [InlineData("text/html", StatusCodes.Status302Found)]
    public async Task InvokeAsync_WhenTheStateFileIsCorrupt_BlocksWithTheConfiguredDefaults(string? accept, int expectedStatus)
    {
        FakeMaintenanceStore store = new() { Read = new DiskRead(DiskReadOutcome.Corrupt, null) };
        DefaultHttpContext context = Context("/orders", accept);

        await Invoke(store, context, new MaintenanceOptions { DefaultMessage = "Back soon", RedirectBlockedRequests = true });

        Assert.False(_nextCalled);
        Assert.Equal(expectedStatus, context.Response.StatusCode);

        if (expectedStatus is StatusCodes.Status503ServiceUnavailable)
        {
            Assert.Equal("Back soon", (await ResponseBody.ReadJson<HttpErrorResponse>(context.Response.Body)).ErrorDescription);
        }
    }

    [Fact]
    public async Task InvokeAsync_WhenTheStateFileIsCorrupt_ServesDetailsWithoutAnEnabledTime()
    {
        FakeMaintenanceStore store = new() { Read = new DiskRead(DiskReadOutcome.Corrupt, null) };
        DefaultHttpContext context = Context("/maintenance");

        await Invoke(store, context, new MaintenanceOptions { DefaultMessage = "Back soon" });

        MaintenanceResponse body = await ResponseBody.ReadJson<MaintenanceResponse>(context.Response.Body);

        Assert.Equal(new MaintenanceResponse { Message = "Back soon", StartsAt = null, EndsAt = null, EnabledAt = null }, body);
    }

    [Fact]
    public async Task InvokeAsync_WhenTheClockMovesDuringTheRequest_UsesOneTimeForExpiryAndRetryAfter()
    {
        // Every read of the clock moves it one second, so a second read would see the window end.
        _timeProvider.AutoAdvanceAmount = TimeSpan.FromSeconds(1);
        PersistedMaintenanceState state = new() { IsEnabled = true, EndsAt = _now.AddSeconds(1), AutoDisableWhenExpired = true };
        DefaultHttpContext context = Context("/orders");

        await Invoke(Enabled(state), context);

        Assert.False(_nextCalled);
        Assert.Equal(StatusCodes.Status503ServiceUnavailable, context.Response.StatusCode);
        Assert.Equal("1", context.Response.Headers.RetryAfter);
    }

    [Theory]
    [InlineData("/orders", "text/html", true)]
    [InlineData("/maintenance", null, true)]
    [InlineData("/maintenance", null, false)]
    public async Task InvokeAsync_WhenTheResponseHasStarted_NeitherThrowsNorWrites(string path, string? accept, bool enabled)
    {
        DefaultHttpContext context = Context(path, accept);
        context.Features.Set<IHttpResponseFeature>(new StartedResponseFeature());
        PersistedMaintenanceState state = new() { IsEnabled = true, RedirectBlockedRequests = true, EndsAt = _now.AddMinutes(5) };

        await Invoke(enabled ? Enabled(state) : new FakeMaintenanceStore(), context);

        Assert.False(_nextCalled);
        Assert.Empty(context.Response.Headers);
        Assert.Equal(0, context.Response.Body.Length);
    }

    [Fact]
    public async Task InvokeAsync_WhenTheResponseHasStarted_SetsNoHeadersAndWritesNothing()
    {
        DefaultHttpContext context = Context("/orders");
        context.Features.Set<IHttpResponseFeature>(new StartedResponseFeature());

        await Invoke(Enabled(new PersistedMaintenanceState { IsEnabled = true, EndsAt = _now.AddMinutes(5) }), context);

        Assert.False(_nextCalled);
        Assert.False(context.Response.Headers.ContainsKey("Cache-Control"));
        Assert.False(context.Response.Headers.ContainsKey("Retry-After"));
        Assert.Equal(0, context.Response.Body.Length);
    }

    private static FakeMaintenanceStore Enabled(PersistedMaintenanceState? state = null)
        => FakeMaintenanceStore.Loaded(state ?? new PersistedMaintenanceState { IsEnabled = true, Message = "Down" });

    private static DefaultHttpContext Context(
        string path,
        string? accept = null,
        string method = "GET",
        string? remote = null,
        string pathBase = ""
    )
    {
        DefaultHttpContext context = new();

        context.Request.Method = method;
        context.Request.Path = new PathString(path);
        context.Request.PathBase = new PathString(pathBase);
        context.Response.Body = new MemoryStream();

        if (accept is not null)
        {
            context.Request.Headers.Accept = accept;
        }

        if (remote is not null)
        {
            context.Connection.RemoteIpAddress = IPAddress.Parse(remote);
        }

        return context;
    }

    private Task Invoke(IMaintenanceStore store, HttpContext context, MaintenanceOptions? options = null)
    {
        IOptions<MaintenanceOptions> maintenanceOptions = Options.Create(options ?? new MaintenanceOptions());
        MaintenanceService service = new(maintenanceOptions, store, _timeProvider);

        MaintenanceMiddleware middleware = new(
            _ =>
            {
                _nextCalled = true;

                return Task.CompletedTask;
            },
            service,
            maintenanceOptions,
            _responseWriter,
            _timeProvider
        );

        return middleware.InvokeAsync(context);
    }
}
