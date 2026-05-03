using System.Text.Json;

namespace Backend.Services
{
    public class CasdoorService
    {
        private readonly IHttpClientFactory _httpClientFactory;
        private readonly IConfiguration _configuration;

        public CasdoorService(IHttpClientFactory httpClientFactory, IConfiguration configuration)
        {
            _httpClientFactory = httpClientFactory;
            _configuration = configuration;
        }

        public async Task<(string issuer, string authorizationEndpoint, string tokenEndpoint, string jwksUri)> GetDiscoveryAsync()
        {
            var authority = GetConfig("Authority").TrimEnd('/');
            var discoveryUrl = authority + "/.well-known/openid-configuration";

            var client = _httpClientFactory.CreateClient();
            var json = await client.GetStringAsync(discoveryUrl);

            using var document = JsonDocument.Parse(json);
            var root = document.RootElement;

            return (
                issuer: root.GetProperty("issuer").GetString()!,
                authorizationEndpoint: root.GetProperty("authorization_endpoint").GetString()!,
                tokenEndpoint: root.GetProperty("token_endpoint").GetString()!,
                jwksUri: root.GetProperty("jwks_uri").GetString()!
            );
        }

        public async Task<string> BuildAuthorizationUrlAsync(string state)
        {
            var discovery = await GetDiscoveryAsync();

            return discovery.authorizationEndpoint +
                   "?response_type=code" +
                   "&client_id=" + Uri.EscapeDataString(GetConfig("ClientId")) +
                   "&redirect_uri=" + Uri.EscapeDataString(GetConfig("RedirectUri")) +
                   "&scope=" + Uri.EscapeDataString(GetConfig("Scope")) +
                   "&state=" + Uri.EscapeDataString(state);
        }

        public async Task<string?> ExchangeCodeForTokenAsync(string code)
        {
            var discovery = await GetDiscoveryAsync();

            var form = new Dictionary<string, string>
            {
                ["grant_type"] = "authorization_code",
                ["client_id"] = GetConfig("ClientId"),
                ["client_secret"] = GetConfig("ClientSecret"),
                ["code"] = code,
                ["redirect_uri"] = GetConfig("RedirectUri")
            };

            var client = _httpClientFactory.CreateClient();

            var response = await client.PostAsync(discovery.tokenEndpoint, new FormUrlEncodedContent(form));

            var responseText = await response.Content.ReadAsStringAsync();

            if (!response.IsSuccessStatusCode)
            {
                throw new Exception("Casdoor token endpoint error: " + responseText);
            }

            using var document = JsonDocument.Parse(responseText);
            var root = document.RootElement;

            var idToken = root.TryGetProperty("id_token", out var idTokenElement) ? idTokenElement.GetString() : null;

            var accessToken = root.TryGetProperty("access_token", out var accessTokenElement) ? accessTokenElement.GetString() : null;

            return idToken ?? accessToken;
        }

        public string GetConfig(string key)
        {
            return _configuration[$"Casdoor:{key}"] ?? throw new Exception($"Missing config: Casdoor:{key}");
        }
    }
}