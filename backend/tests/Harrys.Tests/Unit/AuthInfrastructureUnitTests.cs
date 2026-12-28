using System.Net;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using DnsClient;
using DnsClient.Protocol;
using Harrys.Api.Common.Errors;
using Harrys.Api.Common.Security;
using Harrys.Api.Modules.Auth.Infrastructure;
using Harrys.Api.Modules.Auth.Models;
using Harrys.Api.Modules.Auth.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Xunit;

namespace Harrys.Tests.Unit;

public sealed class AuthInfrastructureUnitTests
{
    private sealed class FakeLookupClient(Func<string, QueryType, IDnsQueryResponse> handler) : ILookupClient
    {
        public bool UseCache { get; set; }
        public LookupClientSettings Settings => throw new NotSupportedException();
        public IReadOnlyCollection<NameServer> NameServers => [];

        public IDnsQueryResponse QueryCache(DnsQuestion question) => throw new NotSupportedException();
        public IDnsQueryResponse QueryCache(string query, QueryType queryType, QueryClass queryClass = QueryClass.IN) => throw new NotSupportedException();

        public Task<IDnsQueryResponse> QueryAsync(string query, QueryType queryType, QueryClass queryClass = QueryClass.IN, CancellationToken cancellationToken = default) =>
            Task.FromResult(handler(query, queryType));

        public IDnsQueryResponse Query(string query, QueryType queryType, QueryClass queryClass = QueryClass.IN) => throw new NotSupportedException();
        public IDnsQueryResponse Query(DnsQuestion question) => throw new NotSupportedException();
        public IDnsQueryResponse Query(DnsQuestion question, DnsQueryAndServerOptions queryOptions) => throw new NotSupportedException();
        public Task<IDnsQueryResponse> QueryAsync(DnsQuestion question, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<IDnsQueryResponse> QueryAsync(DnsQuestion question, DnsQueryAndServerOptions queryOptions, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public IDnsQueryResponse QueryReverse(IPAddress ipAddress) => throw new NotSupportedException();
        public IDnsQueryResponse QueryReverse(IPAddress ipAddress, DnsQueryAndServerOptions queryOptions) => throw new NotSupportedException();
        public Task<IDnsQueryResponse> QueryReverseAsync(IPAddress ipAddress, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<IDnsQueryResponse> QueryReverseAsync(IPAddress ipAddress, DnsQueryAndServerOptions queryOptions, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public IDnsQueryResponse QueryServer(IReadOnlyCollection<IPEndPoint> servers, string query, QueryType queryType, QueryClass queryClass = QueryClass.IN) => throw new NotSupportedException();
        public IDnsQueryResponse QueryServer(IReadOnlyCollection<IPAddress> servers, string query, QueryType queryType, QueryClass queryClass = QueryClass.IN) => throw new NotSupportedException();
        public IDnsQueryResponse QueryServer(IReadOnlyCollection<NameServer> servers, string query, QueryType queryType, QueryClass queryClass = QueryClass.IN) => throw new NotSupportedException();
        public IDnsQueryResponse QueryServer(IReadOnlyCollection<NameServer> servers, DnsQuestion question) => throw new NotSupportedException();
        public IDnsQueryResponse QueryServer(IReadOnlyCollection<NameServer> servers, DnsQuestion question, DnsQueryOptions queryOptions) => throw new NotSupportedException();
        public Task<IDnsQueryResponse> QueryServerAsync(IReadOnlyCollection<IPEndPoint> servers, string query, QueryType queryType, QueryClass queryClass = QueryClass.IN, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<IDnsQueryResponse> QueryServerAsync(IReadOnlyCollection<IPAddress> servers, string query, QueryType queryType, QueryClass queryClass = QueryClass.IN, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<IDnsQueryResponse> QueryServerAsync(IReadOnlyCollection<NameServer> servers, string query, QueryType queryType, QueryClass queryClass = QueryClass.IN, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<IDnsQueryResponse> QueryServerAsync(IReadOnlyCollection<NameServer> servers, DnsQuestion question, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<IDnsQueryResponse> QueryServerAsync(IReadOnlyCollection<NameServer> servers, DnsQuestion question, DnsQueryOptions queryOptions, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public IDnsQueryResponse QueryServerReverse(IReadOnlyCollection<IPAddress> servers, IPAddress ipAddress) => throw new NotSupportedException();
        public IDnsQueryResponse QueryServerReverse(IReadOnlyCollection<IPEndPoint> servers, IPAddress ipAddress) => throw new NotSupportedException();
        public IDnsQueryResponse QueryServerReverse(IReadOnlyCollection<NameServer> servers, IPAddress ipAddress) => throw new NotSupportedException();
        public IDnsQueryResponse QueryServerReverse(IReadOnlyCollection<NameServer> servers, IPAddress ipAddress, DnsQueryOptions queryOptions) => throw new NotSupportedException();
        public Task<IDnsQueryResponse> QueryServerReverseAsync(IReadOnlyCollection<IPAddress> servers, IPAddress ipAddress, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<IDnsQueryResponse> QueryServerReverseAsync(IReadOnlyCollection<IPEndPoint> servers, IPAddress ipAddress, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<IDnsQueryResponse> QueryServerReverseAsync(IReadOnlyCollection<NameServer> servers, IPAddress ipAddress, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<IDnsQueryResponse> QueryServerReverseAsync(IReadOnlyCollection<NameServer> servers, IPAddress ipAddress, DnsQueryOptions queryOptions, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<IPHostEntry> GetHostEntryAsync(string hostNameOrAddress) => throw new NotSupportedException();
        public Task<IPHostEntry> GetHostEntryAsync(IPAddress address) => throw new NotSupportedException();
        public Task<string> GetHostNameAsync(IPAddress address) => throw new NotSupportedException();
        public IPHostEntry GetHostEntry(string hostNameOrAddress) => throw new NotSupportedException();
        public IPHostEntry GetHostEntry(IPAddress address) => throw new NotSupportedException();
        public string GetHostName(IPAddress address) => throw new NotSupportedException();
    }

    private sealed class FakeDnsQueryResponse(
        bool hasError,
        DnsHeaderResponseCode responseCode,
        IReadOnlyList<DnsResourceRecord> answers) : IDnsQueryResponse
    {
        public DnsResponseHeader Header { get; } = new(1, (ushort)responseCode, 1, answers.Count, 0, 0);
        public IReadOnlyList<DnsQuestion> Questions => [];
        public IReadOnlyList<DnsResourceRecord> Answers => answers;
        public IReadOnlyList<DnsResourceRecord> Authorities => [];
        public IReadOnlyList<DnsResourceRecord> Additionals => [];
        public IEnumerable<DnsResourceRecord> AllRecords => answers;
        public string AuditTrail => string.Empty;
        public string ErrorMessage => hasError ? responseCode.ToString() : string.Empty;
        public bool HasError => hasError;
        public int MessageSize => 0;
        public NameServer NameServer => NameServer.GooglePublicDns;
        public DnsQuerySettings Settings => throw new NotSupportedException();
    }

    [Fact]
    public void Argon2idNeedsRehashAndConstantTimeVerifyWorkPerPs05AndPs08()
    {
        var hasher = new Argon2idPasswordHasher();
        var validHash = hasher.Hash("MiClaveSeguraUnica2026");

        Assert.False(hasher.NeedsRehash(validHash));
        Assert.True(hasher.NeedsRehash("$argon2id$v=19$m=4096,t=1,p=1$c2FsdA$aGFzaA"));
        Assert.True(hasher.NeedsRehash(null));

        Assert.True(hasher.VerifyConstantTime("MiClaveSeguraUnica2026", validHash));
        Assert.False(hasher.VerifyConstantTime("OtraClave", validHash));
        Assert.False(hasher.VerifyConstantTime("OtraClave", null));
        Assert.False(hasher.VerifyConstantTime("OtraClave", "invalid-phc"));
    }

    [Fact]
    public void PasswordPolicyAnd10kDictionaryComplyWithPs06AndPs14()
    {
        Assert.True(CommonPasswordsCatalog.Count >= 10_000, $"Expected >=10000 passwords, got {CommonPasswordsCatalog.Count}");
        Assert.True(CommonPasswordsCatalog.Contains("password12345678"));
        Assert.True(CommonPasswordsCatalog.Contains("administrador123"));
        Assert.True(CommonPasswordsCatalog.Contains("qwertyuiop"));
        Assert.True(CommonPasswordsCatalog.Contains("trustno1"));
        Assert.True(CommonPasswordsCatalog.Contains("sunshine1"));
        Assert.True(CommonPasswordsCatalog.Contains("iloveyou1"));
        Assert.True(CommonPasswordsCatalog.Contains("football1"));
        Assert.True(CommonPasswordsCatalog.Contains("letmein123"));

        // CLIENTE: 8..128 without composition rules.
        Assert.True(PasswordPolicyValidator.Validate("sololuna", "CLIENTE", "ana", "ana@uaq.mx").IsValid);
        Assert.False(PasswordPolicyValidator.Validate("corta7!", "CLIENTE", "ana", "ana@uaq.mx").IsValid);
        Assert.False(PasswordPolicyValidator.Validate(new string('x', 129), "CLIENTE", "ana", "ana@uaq.mx").IsValid);
        Assert.False(PasswordPolicyValidator.Validate("ana_user1", "CLIENTE", "ana_user1", "ana@uaq.mx").IsValid);
        Assert.False(PasswordPolicyValidator.Validate(" ana_user1 ", "CLIENTE", "ana_user1", "ana@uaq.mx").IsValid);
        Assert.False(PasswordPolicyValidator.Validate("ANA@UAQ.MX", "CLIENTE", "ana", "ana@uaq.mx").IsValid);
        Assert.False(PasswordPolicyValidator.Validate(" ana@uaq.mx ", "CLIENTE", "ana", "ana@uaq.mx").IsValid);
        Assert.False(PasswordPolicyValidator.Validate("password123", "CLIENTE", "ana", "ana@uaq.mx").IsValid);
        Assert.False(PasswordPolicyValidator.Validate("        ", "CLIENTE", "ana", "ana@uaq.mx").IsValid);
        Assert.True(PasswordPolicyValidator.Validate("mi frase segura", "CLIENTE", "ana", "ana@uaq.mx").IsValid);

        // ADMIN: 16..128.
        Assert.False(PasswordPolicyValidator.Validate("quincecaracter!", "ADMIN", "admin", "admin@harrys.local").IsValid);
        Assert.False(PasswordPolicyValidator.Validate("                ", "ADMIN", "admin", "admin@harrys.local").IsValid);
        Assert.True(PasswordPolicyValidator.Validate("dieciseis-seguro!", "ADMIN", "admin", "admin@harrys.local").IsValid);
    }

    [Fact]
    public void AuthOptionsValidatorFailsClosedInProductionPerPs01AndPs45()
    {
        const string validHmac = "test-hmac-key-minimum-32-bytes-long!!";

        var insecure = new AuthOptions { CookieSecure = false, AllowedHosts = "harrys.example", SecurityEventHmacKey = validHmac, KeysRoot = "/app/keys", DataProtectionCertPath = "/missing.pfx" };
        var insecureEx = Assert.Throws<InvalidOperationException>(() => AuthOptionsValidator.ValidateForEnvironment(insecure, requireStrictEnvironment: true));
        Assert.Contains("PS-01", insecureEx.Message, StringComparison.Ordinal);

        var noHmac = new AuthOptions { CookieSecure = true, TrustedProxies = ["172.18.0.0/16"], AllowedHosts = "harrys.example", KeysRoot = "/app/keys", DataProtectionCertPath = "/nonexistent-cert.pfx" };
        var noHmacEx = Assert.Throws<InvalidOperationException>(() => AuthOptionsValidator.ValidateForEnvironment(noHmac, requireStrictEnvironment: true));
        Assert.Contains("PS-47", noHmacEx.Message, StringComparison.Ordinal);

        var shortHmac = new AuthOptions { CookieSecure = false, SecurityEventHmacKey = "short-key" };
        var shortHmacEx = Assert.Throws<InvalidOperationException>(() => AuthOptionsValidator.ValidateForEnvironment(shortHmac, requireStrictEnvironment: false));
        Assert.Contains("PS-47", shortHmacEx.Message, StringComparison.Ordinal);

        var wildcardHosts = new AuthOptions { CookieSecure = true, TrustedProxies = ["172.18.0.0/16"], AllowedHosts = "*", SecurityEventHmacKey = validHmac, KeysRoot = "/app/keys", DataProtectionCertPath = "/nonexistent-cert.pfx" };
        var wildcardHostsEx = Assert.Throws<InvalidOperationException>(() => AuthOptionsValidator.ValidateForEnvironment(wildcardHosts, requireStrictEnvironment: true));
        Assert.Contains("AllowedHosts", wildcardHostsEx.Message, StringComparison.Ordinal);

        var nonEmptyOrigins = new AuthOptions { CookieSecure = true, TrustedProxies = ["172.18.0.0/16"], AllowedHosts = "harrys.example", AllowedOrigins = ["http://localhost:5173"], SecurityEventHmacKey = validHmac, KeysRoot = "/app/keys", DataProtectionCertPath = "/nonexistent-cert.pfx" };
        var nonEmptyOriginsEx = Assert.Throws<InvalidOperationException>(() => AuthOptionsValidator.ValidateForEnvironment(nonEmptyOrigins, requireStrictEnvironment: true));
        Assert.Contains("AUTH__ALLOWED_ORIGINS", nonEmptyOriginsEx.Message, StringComparison.Ordinal);

        var noKeys = new AuthOptions { CookieSecure = true, TrustedProxies = ["172.18.0.0/16"], AllowedHosts = "harrys.example", SecurityEventHmacKey = validHmac, KeysRoot = "", DataProtectionCertPath = "/missing.pfx" };
        var noKeysEx = Assert.Throws<InvalidOperationException>(() => AuthOptionsValidator.ValidateForEnvironment(noKeys, requireStrictEnvironment: true));
        Assert.Contains("APP__KEYS_ROOT", noKeysEx.Message, StringComparison.Ordinal);

        var noCert = new AuthOptions { CookieSecure = true, TrustedProxies = ["172.18.0.0/16"], AllowedHosts = "harrys.example", SecurityEventHmacKey = validHmac, KeysRoot = "/app/keys", DataProtectionCertPath = "/nonexistent-cert.pfx" };
        var noCertEx = Assert.Throws<InvalidOperationException>(() => AuthOptionsValidator.ValidateForEnvironment(noCert, requireStrictEnvironment: true));
        Assert.Contains("DATA_PROTECTION__CERT_PATH", noCertEx.Message, StringComparison.Ordinal);

        var noProxies = new AuthOptions { CookieSecure = true, TrustedProxies = [], AllowedHosts = "harrys.example", SecurityEventHmacKey = validHmac, KeysRoot = "/app/keys", DataProtectionCertPath = "/nonexistent-cert.pfx" };
        var noProxiesEx = Assert.Throws<InvalidOperationException>(() => AuthOptionsValidator.ValidateForEnvironment(noProxies, requireStrictEnvironment: true));
        Assert.Contains("NETWORK__TRUSTED_PROXIES", noProxiesEx.Message, StringComparison.Ordinal);

        var badProxy = new AuthOptions { CookieSecure = false, TrustedProxies = ["not-a-cidr"] };
        var badProxyEx = Assert.Throws<InvalidOperationException>(() => AuthOptionsValidator.ValidateForEnvironment(badProxy, requireStrictEnvironment: false));
        Assert.Contains("NETWORK__TRUSTED_PROXIES", badProxyEx.Message, StringComparison.Ordinal);

        var wildcardV4 = new AuthOptions { CookieSecure = false, TrustedProxies = ["0.0.0.0/0"] };
        var wildcardV4Ex = Assert.Throws<InvalidOperationException>(() => AuthOptionsValidator.ValidateForEnvironment(wildcardV4, requireStrictEnvironment: false));
        Assert.Contains("wildcard", wildcardV4Ex.Message, StringComparison.OrdinalIgnoreCase);

        var wildcardV6 = new AuthOptions { CookieSecure = false, TrustedProxies = ["::/0"] };
        var wildcardV6Ex = Assert.Throws<InvalidOperationException>(() => AuthOptionsValidator.ValidateForEnvironment(wildcardV6, requireStrictEnvironment: false));
        Assert.Contains("wildcard", wildcardV6Ex.Message, StringComparison.OrdinalIgnoreCase);

        var missingPwdFile = new AuthOptions { DataProtectionCertPasswordFile = "/nonexistent-secret-file" };
        var missingPwdEx = Assert.Throws<InvalidOperationException>(missingPwdFile.ResolveDataProtectionCertPassword);
        Assert.Contains("DATA_PROTECTION__CERT_PASSWORD_FILE", missingPwdEx.Message, StringComparison.Ordinal);

        Assert.Null(AuthOptionsBinder.NormalizeOrigin("https://evil:pass@harrys.example"));
        Assert.Null(AuthOptionsBinder.NormalizeOrigin("https://harrys.example/path"));
        Assert.Null(AuthOptionsBinder.NormalizeOrigin("https://harrys.example?x=1"));
        Assert.Null(AuthOptionsBinder.NormalizeOrigin("https://harrys.example#frag"));
        Assert.Equal("https://harrys.example", AuthOptionsBinder.NormalizeOrigin("HTTPS://HARRYS.EXAMPLE:443/"));

        // Non-production allows insecure HTTP cookies for local dev/testing.
        AuthOptionsValidator.ValidateForEnvironment(insecure, requireStrictEnvironment: false);
    }

    [Fact]
    public void DataProtectionEncryptsKeysWithCertificateAtRestPerPs45()
    {
        var tempDir = Path.Combine(Path.GetTempPath(), $"harrys-dp-test-{Guid.NewGuid():N}");
        Directory.CreateDirectory(tempDir);
        var certPath = Path.Combine(tempDir, "dp.pfx");
        var keysDir = Path.Combine(tempDir, "keys");
        const string certPassword = "TestCertPassword2026!";

        try
        {
            using (var rsa = RSA.Create(2048))
            {
                var req = new CertificateRequest("CN=HarrysDataProtectionTest", rsa, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
                using var cert = req.CreateSelfSigned(DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddYears(1));
                File.WriteAllBytes(certPath, cert.Export(X509ContentType.Pfx, certPassword));
            }

            var services = new ServiceCollection();
            services.AddHarrysDataProtection(new AuthOptions
            {
                KeysRoot = keysDir,
                DataProtectionCertPath = certPath,
                DataProtectionCertPassword = certPassword,
            }, requireStrictEnvironment: true);

            using var provider = services.BuildServiceProvider();
            var protector = provider.GetRequiredService<IDataProtectionProvider>().CreateProtector("Harrys.Totp");
            var protectedValue = protector.Protect("JBSWY3DPEHPK3PXP");
            Assert.Equal("JBSWY3DPEHPK3PXP", protector.Unprotect(protectedValue));

            var keyFiles = Directory.GetFiles(keysDir, "key-*.xml");
            Assert.NotEmpty(keyFiles);
            var xml = File.ReadAllText(keyFiles[0]);
            Assert.Contains("encryptedSecret", xml, StringComparison.Ordinal);
            Assert.DoesNotContain("<masterKey", xml, StringComparison.Ordinal);
        }
        finally
        {
            if (Directory.Exists(tempDir))
            {
                Directory.Delete(tempDir, recursive: true);
            }
        }
    }

    [Fact]
    public async Task DnsClientMxValidatorEnforcesMxNullMxAndAddressFallback()
    {
        var ct = TestContext.Current.CancellationToken;

        // Valid MX record.
        var validMx = new DnsClientMxValidator(
            new FakeLookupClient((_, qt) => qt == QueryType.MX
                ? new FakeDnsQueryResponse(false, DnsHeaderResponseCode.NoError,
                    [new MxRecord(new ResourceRecordInfo("uaq.mx", ResourceRecordType.MX, QueryClass.IN, 300, 10), 10, DnsString.Parse("mail.uaq.mx."))])
                : new FakeDnsQueryResponse(true, DnsHeaderResponseCode.NotExistentDomain, [])),
            NullLogger<DnsClientMxValidator>.Instance);
        Assert.True(await validMx.HasValidMailDomainAsync("student@uaq.mx", ct));

        // RFC 7505 Null MX "." MUST return false and NOT fall back to A.
        var aQueried = false;
        var nullMx = new DnsClientMxValidator(
            new FakeLookupClient((_, qt) =>
            {
                if (qt == QueryType.MX)
                {
                    return new FakeDnsQueryResponse(false, DnsHeaderResponseCode.NoError,
                        [new MxRecord(new ResourceRecordInfo("nomail.example", ResourceRecordType.MX, QueryClass.IN, 300, 10), 0, DnsString.Parse("."))]);
                }

                aQueried = true;
                return new FakeDnsQueryResponse(false, DnsHeaderResponseCode.NoError,
                    [new ARecord(new ResourceRecordInfo("nomail.example", ResourceRecordType.A, QueryClass.IN, 300, 4), IPAddress.Loopback)]);
            }),
            NullLogger<DnsClientMxValidator>.Instance);
        Assert.False(await nullMx.HasValidMailDomainAsync("user@nomail.example", ct));
        Assert.False(aQueried);

        // No MX -> falls back to A record (RFC 5321 §5.1).
        var aFallback = new DnsClientMxValidator(
            new FakeLookupClient((_, qt) => qt == QueryType.A
                ? new FakeDnsQueryResponse(false, DnsHeaderResponseCode.NoError,
                    [new ARecord(new ResourceRecordInfo("aonly.example", ResourceRecordType.A, QueryClass.IN, 300, 4), IPAddress.Parse("93.184.216.34"))])
                : new FakeDnsQueryResponse(false, DnsHeaderResponseCode.NoError, [])),
            NullLogger<DnsClientMxValidator>.Instance);
        Assert.True(await aFallback.HasValidMailDomainAsync("user@aonly.example", ct));

        // NXDOMAIN -> false.
        var nxDomain = new DnsClientMxValidator(
            new FakeLookupClient((_, _) => new FakeDnsQueryResponse(true, DnsHeaderResponseCode.NotExistentDomain, [])),
            NullLogger<DnsClientMxValidator>.Instance);
        Assert.False(await nxDomain.HasValidMailDomainAsync("user@noexiste.invalid", ct));

        // SERVFAIL on MX MUST fail closed and NOT fall back to A/AAAA.
        var servFailFallbackCalled = false;
        var servFail = new DnsClientMxValidator(
            new FakeLookupClient((_, qt) =>
            {
                if (qt == QueryType.MX)
                {
                    return new FakeDnsQueryResponse(true, DnsHeaderResponseCode.ServerFailure, []);
                }

                servFailFallbackCalled = true;
                return new FakeDnsQueryResponse(false, DnsHeaderResponseCode.NoError,
                    [new ARecord(new ResourceRecordInfo("flaky.example", ResourceRecordType.A, QueryClass.IN, 300, 4), IPAddress.Parse("93.184.216.34"))]);
            }),
            NullLogger<DnsClientMxValidator>.Instance);
        Assert.False(await servFail.HasValidMailDomainAsync("user@flaky.example", ct));
        Assert.False(servFailFallbackCalled);

        // Malformed / localhost / IP literal / STD3 violations -> false without DNS call.
        Assert.False(await validMx.HasValidMailDomainAsync("user@localhost", ct));
        Assert.False(await validMx.HasValidMailDomainAsync("user@127.0.0.1", ct));
        Assert.False(await validMx.HasValidMailDomainAsync("not-an-email", ct));
        Assert.False(await validMx.HasValidMailDomainAsync("a@b@uaq.mx", ct));
        Assert.False(await validMx.HasValidMailDomainAsync("user@uaq.mx..", ct));
        Assert.True(await validMx.HasValidMailDomainAsync("user@uaq.mx.", ct));
        Assert.False(await validMx.HasValidMailDomainAsync("user@.example.com", ct));
        Assert.False(await validMx.HasValidMailDomainAsync("user@a..b.com", ct));
        Assert.False(await validMx.HasValidMailDomainAsync("user@exa mple.com", ct));
        Assert.False(await validMx.HasValidMailDomainAsync("user@[127.0.0.1]", ct));
        Assert.False(await validMx.HasValidMailDomainAsync($"user@{new string('a', 64)}.com", ct));

        // ArgumentException thrown by DNS client must fail closed as false (not HTTP 500).
        var throwingDns = new DnsClientMxValidator(
            new FakeLookupClient((_, _) => throw new ArgumentException("invalid label")),
            NullLogger<DnsClientMxValidator>.Instance);
        Assert.False(await throwingDns.HasValidMailDomainAsync("user@example.com", ct));
    }

    [Fact]
    public async Task UnrestrictedSessionHandlerFailsClosedWhenClaimsAreMissing()
    {
        var handler = new UnrestrictedSessionAuthorizationHandler();
        var requirement = new UnrestrictedSessionRequirement();

        var adminMissingTotp = new ClaimsPrincipal(new ClaimsIdentity(
        [
            new Claim(ClaimTypes.NameIdentifier, "1"),
            new Claim(ClaimTypes.Role, "ADMIN"),
            new Claim(HarrysClaimTypes.DebeCambiarPassword, "false"),
        ], "Test"));
        var adminCtx = new AuthorizationHandlerContext([requirement], adminMissingTotp, null);
        await handler.HandleAsync(adminCtx);
        Assert.True(adminCtx.HasFailed);
        Assert.Contains(adminCtx.FailureReasons, r => r.Message == ErrorCodes.TotpRequerido);

        var clienteMissingPwdFlag = new ClaimsPrincipal(new ClaimsIdentity(
        [
            new Claim(ClaimTypes.NameIdentifier, "2"),
            new Claim(ClaimTypes.Role, "CLIENTE"),
        ], "Test"));
        var clienteCtx = new AuthorizationHandlerContext([requirement], clienteMissingPwdFlag, null);
        await handler.HandleAsync(clienteCtx);
        Assert.True(clienteCtx.HasFailed);
        Assert.Contains(clienteCtx.FailureReasons, r => r.Message == ErrorCodes.CambioPasswordRequerido);
    }

    [Fact]
    public void AuthCookieServiceUsesHostPrefixOnlyWhenSecureIsTrue()
    {
        var exp = DateTimeOffset.UtcNow.AddMinutes(10);

        var secureSvc = new AuthCookieService(Options.Create(new AuthOptions { CookieSecure = true }));
        var secureCtx = new DefaultHttpContext();
        secureSvc.AppendSessionCookie(secureCtx.Response, "tok_s", exp);
        secureSvc.AppendTwoFactorCookie(secureCtx.Response, "tok_2fa", exp);
        secureSvc.AppendDeviceCookie(secureCtx.Response, "tok_dev", exp);
        var secureHeaders = secureCtx.Response.Headers.SetCookie.ToArray();
        Assert.Contains(secureHeaders, c => c!.StartsWith("__Host-harrys_session=", StringComparison.Ordinal) && c.Contains("secure", StringComparison.OrdinalIgnoreCase));
        Assert.Contains(secureHeaders, c => c!.StartsWith("__Host-harrys_2fa=", StringComparison.Ordinal) && c.Contains("secure", StringComparison.OrdinalIgnoreCase));
        Assert.Contains(secureHeaders, c => c!.StartsWith("__Host-harrys_device=", StringComparison.Ordinal) && c.Contains("secure", StringComparison.OrdinalIgnoreCase));

        var devSvc = new AuthCookieService(Options.Create(new AuthOptions { CookieSecure = false }));
        var devCtx = new DefaultHttpContext();
        devSvc.AppendSessionCookie(devCtx.Response, "tok_s", exp);
        devSvc.AppendTwoFactorCookie(devCtx.Response, "tok_2fa", exp);
        devSvc.AppendDeviceCookie(devCtx.Response, "tok_dev", exp);
        var devHeaders = devCtx.Response.Headers.SetCookie.ToArray();
        Assert.Contains(devHeaders, c => c!.StartsWith("harrys_session=", StringComparison.Ordinal) && !c.Contains("secure", StringComparison.OrdinalIgnoreCase));
        Assert.Contains(devHeaders, c => c!.StartsWith("harrys_2fa=", StringComparison.Ordinal) && !c.Contains("secure", StringComparison.OrdinalIgnoreCase));
        Assert.Contains(devHeaders, c => c!.StartsWith("harrys_device=", StringComparison.Ordinal) && !c.Contains("secure", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void TokenCryptoHelperUsesBase64UrlHmacAndStrictHexCompare()
    {
        var token = TokenCryptoHelper.GenerateUrlSafeToken(32);
        Assert.Equal(43, token.Length);
        Assert.DoesNotContain('+', token);
        Assert.DoesNotContain('/', token);
        Assert.DoesNotContain('=', token);

        var hashA = TokenCryptoHelper.ComputeSha256Hex(token);
        var hashB = TokenCryptoHelper.ComputeSha256Hex(token);
        Assert.Equal(64, hashA.Length);
        Assert.True(TokenCryptoHelper.FixedTimeEqualsHex(hashA, hashB));
        Assert.False(TokenCryptoHelper.FixedTimeEqualsHex(hashA, TokenCryptoHelper.ComputeSha256Hex("other")));
        Assert.False(TokenCryptoHelper.FixedTimeEqualsHex("ññ", "éé"));
        Assert.False(TokenCryptoHelper.FixedTimeEqualsHex("zz", "zz"));

        var key = Encoding.UTF8.GetBytes("test-hmac-key-minimum-32-bytes-long!!");
        var hmac = TokenCryptoHelper.ComputeHmacSha256Hex("admin_t2", key);
        Assert.Equal(64, hmac.Length);
        Assert.NotEqual(TokenCryptoHelper.ComputeSha256Hex("admin_t2"), hmac);
    }
}
