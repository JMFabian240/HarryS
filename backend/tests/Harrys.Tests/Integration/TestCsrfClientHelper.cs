using System.Text.Json;

namespace Harrys.Tests.Integration;

internal static class TestCsrfClientHelper
{
    public static async Task<HttpResponseMessage> SendWithCsrfAsync(
        HttpClient client,
        HttpRequestMessage request,
        CancellationToken ct)
    {
        if (request.Method != HttpMethod.Get && request.Method != HttpMethod.Head)
        {
            using var csrfReq = new HttpRequestMessage(HttpMethod.Get, "/api/v1/auth/csrf");
            if (request.Headers.TryGetValues("X-Test-Role", out var roles))
            {
                csrfReq.Headers.Add("X-Test-Role", roles);
            }

            if (request.Headers.TryGetValues("X-Test-UserId", out var ids))
            {
                csrfReq.Headers.Add("X-Test-UserId", ids);
            }

            if (request.Headers.TryGetValues("Cookie", out var requestCookies))
            {
                csrfReq.Headers.Add("Cookie", requestCookies);
            }

            using var csrfRes = await client.SendAsync(csrfReq, ct);
            csrfRes.EnsureSuccessStatusCode();

            using var doc = JsonDocument.Parse(await csrfRes.Content.ReadAsStringAsync(ct));
            var token = doc.RootElement.GetProperty("token").GetString()
                ?? throw new InvalidOperationException("CSRF token missing in response.");

            request.Headers.Remove("X-CSRF-TOKEN");
            request.Headers.Add("X-CSRF-TOKEN", token);

            if (csrfRes.Headers.TryGetValues("Set-Cookie", out var setCookies))
            {
                var merged = new Dictionary<string, string>(StringComparer.Ordinal);
                if (request.Headers.TryGetValues("Cookie", out var existingHeaders))
                {
                    foreach (var header in existingHeaders)
                    {
                        foreach (var part in header.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
                        {
                            var eq = part.IndexOf('=', StringComparison.Ordinal);
                            if (eq > 0)
                            {
                                merged[part[..eq].Trim()] = part[(eq + 1)..].Trim();
                            }
                        }
                    }
                }

                foreach (var setCookie in setCookies)
                {
                    var pair = setCookie.Split(';', 2)[0].Trim();
                    var eq = pair.IndexOf('=', StringComparison.Ordinal);
                    if (eq > 0)
                    {
                        merged[pair[..eq].Trim()] = pair[(eq + 1)..].Trim();
                    }
                }

                if (merged.Count > 0)
                {
                    request.Headers.Remove("Cookie");
                    request.Headers.Add("Cookie", string.Join("; ", merged.Select(kv => $"{kv.Key}={kv.Value}")));
                }
            }
        }

        return await client.SendAsync(request, ct);
    }
}
