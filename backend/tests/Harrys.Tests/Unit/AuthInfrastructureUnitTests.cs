using System.Net;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using DnsClient;
using DnsClient.Protocol;
using Harrys.Api.Common.Security;
using Harrys.Api.Modules.Auth.Infrastructure;
using Harrys.Api.Modules.Auth.Models;
using Harrys.Api.Modules.Auth.Services;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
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

        // CLIENTE: 8..128 without composition rules.
        Assert.True(PasswordPolicyValidator.Validate("sololuna", "CLIENTE", "ana", "ana@uaq.mx").IsValid);
        Assert.False(PasswordPolicyValidator.Validate("corta7!", "CLIENTE", "ana", "ana@uaq.mx").IsValid);
        Assert.False(PasswordPolicyValidator.Validate(new string('x', 129), "CLIENTE", "ana", "ana@uaq.mx").IsValid);
        Assert.False(PasswordPolicyValidator.Validate("ana_user1", "CLIENTE", "ana_user1", "ana@uaq.mx").IsValid);
        Assert.False(PasswordPolicyValidator.Validate("ANA@UAQ.MX", "CLIENTE", "ana", "ana@uaq.mx").IsValid);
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
        var insecure = new AuthOptions { CookieSecure = false, KeysRoot = "/app/keys", DataProtectionCertPath = "/missing.pfx" };
        Assert.Throws<InvalidOperationException>(() => AuthOptionsValidator.ValidateForEnvironment(insecure, isProduction: true));

        var noKeys = new AuthOptions { CookieSecure = true, KeysRoot = "", DataProtectionCertPath = "/missing.pfx" };
        Assert.Throws<InvalidOperationException>(() => AuthOptionsValidator.ValidateForEnvironment(noKeys, isProduction: true));

        var noCert = new AuthOptions { CookieSecure = true, TrustedProxies = ["172.18.0.0/16"], KeysRoot = "/app/keys", DataProtectionCertPath = "/nonexistent-cert.pfx" };
        Assert.Throws<InvalidOperationException>(() => AuthOptionsValidator.ValidateForEnvironment(noCert, isProduction: true));

        var noProxies = new AuthOptions { CookieSecure = true, TrustedProxies = [], KeysRoot = "/app/keys", DataProtectionCertPath = "/nonexistent-cert.pfx" };
        Assert.Throws<InvalidOperationException>(() => AuthOptionsValidator.ValidateForEnvironment(noProxies, isProduction: true));

        var badProxy = new AuthOptions { CookieSecure = false, TrustedProxies = ["not-a-cidr"] };
        Assert.Throws<InvalidOperationException>(() => AuthOptionsValidator.ValidateForEnvironment(badProxy, isProduction: false));

        var missingPwdFile = new AuthOptions { DataProtectionCertPasswordFile = "/nonexistent-secret-file" };
        Assert.Throws<InvalidOperationException>(missingPwdFile.ResolveDataProtectionCertPassword);

        Assert.Null(AuthOptionsBinder.NormalizeOrigin("https://evil:pass@harrys.example"));
        Assert.Null(AuthOptionsBinder.NormalizeOrigin("https://harrys.example/path"));
        Assert.Null(AuthOptionsBinder.NormalizeOrigin("https://harrys.example?x=1"));
        Assert.Null(AuthOptionsBinder.NormalizeOrigin("https://harrys.example#frag"));
        Assert.Equal("https://harrys.example", AuthOptionsBinder.NormalizeOrigin("HTTPS://HARRYS.EXAMPLE:443/"));

        // Non-production allows insecure HTTP cookies for local dev/testing.
        AuthOptionsValidator.ValidateForEnvironment(insecure, isProduction: false);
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
            }, isProduction: true);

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

        // Malformed / localhost / IP literal -> false without DNS call.
        Assert.False(await validMx.HasValidMailDomainAsync("user@localhost", ct));
        Assert.False(await validMx.HasValidMailDomainAsync("user@127.0.0.1", ct));
        Assert.False(await validMx.HasValidMailDomainAsync("not-an-email", ct));
    }

    [Fact]
    public void TokenCryptoHelperUsesBase64UrlAndFixedTimeHexCompare()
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
    }
}
