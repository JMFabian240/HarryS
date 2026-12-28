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

            using var csrfRes = await client.SendAsync(csrfReq, ct);
            csrfRes.EnsureSuccessStatusCode();

            using var doc = JsonDocument.Parse(await csrfRes.Content.ReadAsStringAsync(ct));
            var token = doc.RootElement.GetProperty("token").GetString()
                ?? throw new InvalidOperationException("CSRF token missing in response.");

            request.Headers.Remove("X-CSRF-TOKEN");
            request.Headers.Add("X-CSRF-TOKEN", token);

            if (csrfRes.Headers.TryGetValues("Set-Cookie", out var setCookies))
            {
                var cookiePairs = setCookies
                    .Select(c => c.Split(';', 2)[0].Trim())
                    .Where(c => c.Length > 0)
                    .ToList();
                if (cookiePairs.Count > 0)
                {
                    request.Headers.Remove("Cookie");
                    request.Headers.Add("Cookie", string.Join("; ", cookiePairs));
                }
            }
        }

        return await client.SendAsync(request, ct);
    }
}
