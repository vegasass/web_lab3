using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Backend.Models;

namespace Backend.Services
{
    public class JwtValidator
    {
        private readonly IHttpClientFactory _httpClientFactory;
        private readonly CasdoorService _casdoorService;

        public JwtValidator(IHttpClientFactory httpClientFactory, CasdoorService casdoorService)
        {
            _httpClientFactory = httpClientFactory;
            _casdoorService = casdoorService;
        }

        public async Task<JwtValidationResult> ValidateAsync(string jwt)
        {
            try
            {
                var parts = jwt.Split('.');

                if (parts.Length != 3)
                {
                    return JwtValidationResult.Fail("JWT must have 3 parts");
                }

                var headerJson = Encoding.UTF8.GetString(Base64UrlDecode(parts[0]));
                var payloadJson = Encoding.UTF8.GetString(Base64UrlDecode(parts[1]));

                using var headerDocument = JsonDocument.Parse(headerJson);
                using var payloadDocument = JsonDocument.Parse(payloadJson);

                var header = headerDocument.RootElement;
                var payload = payloadDocument.RootElement;

                var algorithm = header.TryGetProperty("alg", out var algElement) ? algElement.GetString() : null;

                if (algorithm != "RS256")
                {
                    return JwtValidationResult.Fail("Only RS256 is supported");
                }

                var keyId = header.TryGetProperty("kid", out var kidElement) ? kidElement.GetString() : null;

                var discovery = await _casdoorService.GetDiscoveryAsync();

                if (!CheckIssuer(payload, discovery.issuer))
                {
                    return JwtValidationResult.Fail("Invalid issuer");
                }

                if (!CheckExpiration(payload))
                {
                    return JwtValidationResult.Fail("Token expired");
                }

                if (!CheckAudience(payload, _casdoorService.GetConfig("ClientId")))
                {
                    return JwtValidationResult.Fail("Invalid audience");
                }

                var jwk = await FindJwkAsync(discovery.jwksUri, keyId);

                if (jwk is null)
                {
                    return JwtValidationResult.Fail("JWK public key not found");
                }

                var data = Encoding.ASCII.GetBytes(parts[0] + "." + parts[1]);
                var signature = Base64UrlDecode(parts[2]);

                using var rsa = RSA.Create();

                rsa.ImportParameters(new RSAParameters
                {
                    Modulus = Base64UrlDecode(jwk.N),
                    Exponent = Base64UrlDecode(jwk.E)
                });

                var signatureValid = rsa.VerifyData(
                    data,
                    signature,
                    HashAlgorithmName.SHA256,
                    RSASignaturePadding.Pkcs1);

                if (!signatureValid)
                {
                    return JwtValidationResult.Fail("Invalid JWT signature");
                }

                var claims = JsonSerializer.Deserialize<Dictionary<string, object>>(payloadJson) ?? new Dictionary<string, object>();

                return JwtValidationResult.Success(claims);
            }
            catch (Exception ex)
            {
                return JwtValidationResult.Fail(ex.Message);
            }
        }

        private async Task<Jwk?> FindJwkAsync(string jwksUri, string? keyId)
        {
            var client = _httpClientFactory.CreateClient();
            var json = await client.GetStringAsync(jwksUri);

            using var document = JsonDocument.Parse(json);

            var keys = document.RootElement.GetProperty("keys");

            foreach (var key in keys.EnumerateArray())
            {
                var currentKeyId = key.TryGetProperty("kid", out var kidElement) ? kidElement.GetString() : null;

                if (keyId is not null && currentKeyId != keyId)
                {
                    continue;
                }
                var keyType = key.TryGetProperty("kty", out var ktyElement) ? ktyElement.GetString() : null;

                if (keyType != "RSA")
                {
                    continue;
                }

                return new Jwk
                {
                    Kid = currentKeyId,
                    N = key.GetProperty("n").GetString()!,
                    E = key.GetProperty("e").GetString()!
                };
            }

            return null;
        }

        private static bool CheckIssuer(JsonElement payload, string expectedIssuer)
        {
            return payload.TryGetProperty("iss", out var issuer) && issuer.GetString() == expectedIssuer;
        }

        private static bool CheckExpiration(JsonElement payload)
        {
            if (!payload.TryGetProperty("exp", out var exp))
            {
                return false;
            }

            var expirationTime = exp.GetInt64();
            var currentTime = DateTimeOffset.UtcNow.ToUnixTimeSeconds();

            return currentTime < expirationTime;
        }

        private static bool CheckAudience(JsonElement payload, string expectedAudience)
        {
            if (!payload.TryGetProperty("aud", out var aud))
            {
                return false;
            }

            if (aud.ValueKind == JsonValueKind.String)
            {
                return aud.GetString() == expectedAudience;
            }

            if (aud.ValueKind == JsonValueKind.Array)
            {
                foreach (var item in aud.EnumerateArray())
                {
                    if (item.GetString() == expectedAudience)
                    {
                        return true;
                    }
                }
            }

            return false;
        }

        private static byte[] Base64UrlDecode(string value)
        {
            var base64 = value.Replace('-', '+').Replace('_', '/');

            while (base64.Length % 4 != 0)
            {
                base64 += "=";
            }

            return Convert.FromBase64String(base64);
        }
    }
}