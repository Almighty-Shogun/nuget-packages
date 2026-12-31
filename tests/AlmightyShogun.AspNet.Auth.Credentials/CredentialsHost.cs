using System.Net;
using System.Transactions;
using AlmightyShogun.AspNet.Core;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Routing;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.EntityFrameworkCore.Infrastructure;
using AlmightyShogun.AspNet.Localization;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace AlmightyShogun.AspNet.Auth.Credentials.Tests;

// A TestServer host wired as the documentation shows, on a SQLite file of its own, with hooks to fail or race its database writes.
public sealed class CredentialsHost : IAsyncDisposable
{
    public CommitHook Commits { get; }

    public CommandHook Commands { get; }

    public AffectedRowsHook AffectedRows { get; }

    public const string IpAddress = "203.0.113.7";

    public const string Password = "Correct-Horse-9";

    public IServiceProvider Services => _host.Services;

    public const string UserAgent = "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/120.0 Safari/537.36";

    private readonly IHost _host;

    private readonly string _databasePath;

    private CredentialsHost(IHost host, string databasePath, CommandHook commands, CommitHook commits, AffectedRowsHook affectedRows)
    {
        _host = host;
        _databasePath = databasePath;
        Commands = commands;
        Commits = commits;
        AffectedRows = affectedRows;
    }

    public static async Task<CredentialsHost> StartAsync(
        IReadOnlyDictionary<string, string?>? overrides = null,
        bool registerExceptionHandler = true,
        Action<IEndpointRouteBuilder>? mapEndpoints = null,
        Action<IServiceCollection>? configureServices = null,
        Action<SqliteDbContextOptionsBuilder>? configureSqlite = null,
        bool pooled = false
    )
    {
        IConfiguration configuration = TestConfiguration.Create(overrides);
        string databasePath = Path.Combine(Path.GetTempPath(), $"auth-credentials-tests-{Guid.NewGuid():N}.db");
        string connectionString = $"Data Source={databasePath};Pooling=False";
        CommandHook commands = new();
        CommitHook commits = new();
        AffectedRowsHook affectedRows = new();

        IHost host = new HostBuilder()
            .UseDefaultServiceProvider(options =>
            {
                options.ValidateScopes = true;
                options.ValidateOnBuild = true;
            })
            .ConfigureWebHost(webHost => webHost
                .UseTestServer()
                .ConfigureServices(services =>
                {
                    void ConfigureDatabase(DbContextOptionsBuilder options) => options
                        .UseSqlite(connectionString, sqlite => configureSqlite?.Invoke(sqlite))
                        .AddInterceptors(commands, commits, affectedRows);

                    // The consumer may register the context either way; the package needs no other setup for either.
                    if (pooled)
                    {
                        services.AddDbContextPool<TestDbContext>(ConfigureDatabase);
                    }
                    else
                    {
                        services.AddDbContext<TestDbContext>(ConfigureDatabase);
                    }

                    services
                        .AddRouting()
                        .AddSingleton<IMessageResolver, KeyMessageResolver>()
                        .AddHttpErrorResponseWriter()
                        .AddAuth(configuration)
                        .AddAuthCredentials<TestDbContext, TestUser>(configuration, registerExceptionHandler)
                        .AddExceptionHandling()
                        .AddDataProtection()
                        .UseEphemeralDataProtectionProvider();

                    configureServices?.Invoke(services);
                })
                .Configure(app => app
                    .UseHttpErrorResponses()
                    .UseRouting()
                    .UseEndpoints(endpoints => mapEndpoints?.Invoke(endpoints))))
            .Build();

        try
        {
            await host.StartAsync(TestContext.Current.CancellationToken);

            await using AsyncServiceScope scope = host.Services.CreateAsyncScope();

            await scope.ServiceProvider.GetRequiredService<TestDbContext>().Database
                .EnsureCreatedAsync(TestContext.Current.CancellationToken);
        }
        catch
        {
            host.Dispose();
            DeleteDatabase(databasePath);

            throw;
        }

        return new CredentialsHost(host, databasePath, commands, commits, affectedRows);
    }

    public HttpClient CreateClient() => _host.GetTestClient();

    // A request from a known client on the given host; it also becomes the current request the host resolver reads.
    public HttpContext CreateHttpContext(string host = "localhost")
    {
        DefaultHttpContext httpContext = new();

        httpContext.Request.Host = new HostString(host);
        httpContext.Request.Headers.UserAgent = UserAgent;
        httpContext.Connection.RemoteIpAddress = IPAddress.Parse(IpAddress);

        Services.GetRequiredService<IHttpContextAccessor>().HttpContext = httpContext;

        return httpContext;
    }

    public async Task<TResult> RunAsync<TService, TResult>(Func<TService, Task<TResult>> action) where TService : notnull
    {
        await using AsyncServiceScope scope = Services.CreateAsyncScope();

        return await action(scope.ServiceProvider.GetRequiredService<TService>());
    }

    public async Task RunAsync<TService>(Func<TService, Task> action) where TService : notnull
    {
        await using AsyncServiceScope scope = Services.CreateAsyncScope();

        await action(scope.ServiceProvider.GetRequiredService<TService>());
    }

    // Reads or writes through a context of its own, so the assertion sees what the database holds.
    public Task<TResult> QueryAsync<TResult>(Func<TestDbContext, Task<TResult>> query) => RunAsync(query);

    public Task ExecuteAsync(Func<TestDbContext, Task> command) => RunAsync(command);

    public async Task<TestUser> AddUserAsync(
        string username = "ada",
        string? email = null,
        string password = Password,
        bool isActive = true,
        string[]? permissions = null
    )
    {
        TestUser user = new()
        {
            Username = username,
            Email = email ?? $"{username}@example.com",
            IsActive = isActive,
            Permissions = permissions ?? []
        };

        return await RunAsync((IAuthUserService<TestUser> users) => users.CreateUserAsync(user, password, TestContext.Current.CancellationToken));
    }

    // Makes the next existence checks on the users find nothing, as checks do that run just before a concurrent request inserts its
    // row, so the write after them meets the unique index.
    public void PassUserExistenceChecks(int times) => Commands.On(
        sql => sql.StartsWith("SELECT EXISTS") && sql.Contains("FROM \"users\""),
        command =>
        {
            command.CommandText = "SELECT 0";

            return Task.CompletedTask;
        },
        times
    );

    // Puts the user and a second user, "grace", in a new tenant, which every user query then includes.
    public async Task AddTenantAsync(TestUser user)
    {
        TestUser grace = await AddUserAsync("grace");

        await ExecuteAsync(async database =>
        {
            TestTenant tenant = new() { Name = "Analytical Engines" };

            database.Tenants.Add(tenant);
            await database.SaveChangesAsync(TestContext.Current.CancellationToken);

            await database.Users
                .Where(candidate => candidate.Id == user.Id || candidate.Id == grace.Id)
                .ExecuteUpdateAsync(setters => setters.SetProperty(candidate => candidate.TenantId, tenant.Id), TestContext.Current.CancellationToken);
        });
    }

    // Makes a scope's context track the tenant of AddTenantAsync: not at all, by itself, or through the other user, whose query
    // includes it.
    public static async Task TrackTenantAsync(TestDbContext database, string through)
    {
        switch (through)
        {
            case "tenant":
                await database.Tenants.SingleAsync(TestContext.Current.CancellationToken);
                break;
            case "other-user":
                await database.Users.SingleAsync(candidate => candidate.Username == "grace", TestContext.Current.CancellationToken);
                break;
        }
    }

    public Task<AuthLoginResult<TestUser>> LoginAsync(string identifier = "ada", string password = Password, HttpContext? httpContext = null)
    {
        LoginRequest request = new() { Identifier = identifier, Password = password };
        HttpContext context = httpContext ?? CreateHttpContext();

        return RunAsync((IAuthUserService<TestUser> users) => users.LoginAsync(request, context, TestContext.Current.CancellationToken));
    }

    public Task<AuthSessionResult<TestUser>> CompleteTwoFactorLoginAsync(string challenge, string code, HttpContext? httpContext = null)
    {
        CompleteTwoFactorLoginRequest request = new() { Challenge = challenge, Code = code };
        HttpContext context = httpContext ?? CreateHttpContext();

        return RunAsync((IAuthUserService<TestUser> users) => users.CompleteTwoFactorLoginAsync(request, context, TestContext.Current.CancellationToken));
    }

    // Enrols with the code of the previous time step, so the current and next steps stay free for the test.
    public async Task<TestEnrolment> EnrolAsync(TestUser user)
    {
        await TotpCodes.WaitForFreshStepAsync();

        AuthTwoFactorResult started = await RunAsync((IAuthTwoFactorService<TestUser> twoFactor)
            => twoFactor.BeginEnrolmentAsync(user.Identifier, "Tests", TestContext.Current.CancellationToken));

        IReadOnlyList<string> recoveryCodes = await RunAsync((IAuthTwoFactorService<TestUser> twoFactor)
            => twoFactor.CompleteEnrolmentAsync(user.Identifier, TotpCodes.Code(started.Secret, -1), TestContext.Current.CancellationToken));

        return new TestEnrolment(started.Secret, recoveryCodes);
    }

    public Task<UserLockout?> GetLockoutAsync(int userId) => QueryAsync(database => database.UserLockouts
        .AsNoTracking()
        .FirstOrDefaultAsync(lockout => lockout.UserId == userId, TestContext.Current.CancellationToken));

    public Task<UserTwoFactor> GetTwoFactorAsync(int userId) => QueryAsync(database => database.UserTwoFactors
        .AsNoTracking()
        .SingleAsync(twoFactor => twoFactor.UserId == userId, TestContext.Current.CancellationToken));

    public Task SetTwoFactorAttemptsAsync(int userId, int failedAttempts, DateTimeOffset? blockedUntil = null) => ExecuteAsync(database => database.UserTwoFactors
        .Where(twoFactor => twoFactor.UserId == userId)
        .ExecuteUpdateAsync(
            setters => setters
                .SetProperty(twoFactor => twoFactor.FailedAttempts, failedAttempts)
                .SetProperty(twoFactor => twoFactor.BlockedUntil, blockedUntil),
            TestContext.Current.CancellationToken
        ));

    public Task SetLockoutAsync(int userId, int accessFailedCount, DateTimeOffset? lockoutEnd = null) => ExecuteAsync(async database =>
    {
        UserLockout? lockout = await database.UserLockouts
            .FirstOrDefaultAsync(candidate => candidate.UserId == userId, TestContext.Current.CancellationToken);

        if (lockout is null)
        {
            lockout = new UserLockout { UserId = userId };
            database.UserLockouts.Add(lockout);
        }

        lockout.AccessFailedCount = accessFailedCount;
        lockout.LockoutEnd = lockoutEnd;

        await database.SaveChangesAsync(TestContext.Current.CancellationToken);
    });

    // Calls a package method while the caller holds a transaction, on the scope's context or ambient, and asserts the refusal
    // came before any statement ran.
    public async Task AssertRefusedInTransactionAsync<TService>(bool ambient, string methodName, Func<TService, Task> call)
        where TService : notnull
    {
        await using AsyncServiceScope scope = Services.CreateAsyncScope();
        TService service = scope.ServiceProvider.GetRequiredService<TService>();
        TestDbContext database = scope.ServiceProvider.GetRequiredService<TestDbContext>();

        using TransactionScope? ambientTransaction = ambient ? new TransactionScope(TransactionScopeAsyncFlowOption.Enabled) : null;
        await using IDbContextTransaction? transaction = ambient
            ? null
            : await database.Database.BeginTransactionAsync(TestContext.Current.CancellationToken);

        int executed = Commands.Executed.Count;

        InvalidOperationException exception = await Assert.ThrowsAsync<InvalidOperationException>(() => call(service));

        Assert.Equal($"Commit or roll back the open transaction before calling {methodName}.", exception.Message);
        Assert.Equal(executed, Commands.Executed.Count);
    }

    public async ValueTask DisposeAsync()
    {
        await _host.StopAsync();

        _host.Dispose();
        DeleteDatabase(_databasePath);
    }

    private static void DeleteDatabase(string databasePath)
    {
        SqliteConnection.ClearAllPools();

        foreach (string path in new[] { databasePath, $"{databasePath}-journal", $"{databasePath}-wal", $"{databasePath}-shm" })
        {
            try
            {
                File.Delete(path);
            }
            catch (IOException)
            {
                // A file still held open is left to the temporary directory's own cleanup.
            }
        }
    }
}
