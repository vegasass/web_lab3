using System.Security.Cryptography;
using Backend.Models;
using Backend.Services;
using Microsoft.AspNetCore.Mvc;

namespace Backend.Controllers
{
    [ApiController]
    [Route("")]
    public class AuthController : ControllerBase
    {
        private readonly CasdoorService _casdoorService;
        private readonly JwtValidator _jwtValidator;

        public AuthController(CasdoorService casdoorService, JwtValidator jwtValidator)
        {
            _casdoorService = casdoorService;
            _jwtValidator = jwtValidator;
        }

        [HttpGet("login")]
        public async Task<IActionResult> Login()
        {
            var code = Request.Query["code"].ToString();
            var returnedState = Request.Query["state"].ToString();

            if (string.IsNullOrEmpty(code))
            {
                return await RedirectToCasdoor();
            }

            return await GetTokenFromCasdoor(code, returnedState);
        }

        [HttpGet("user-info")]
        public async Task<IActionResult> UserInfo()
        {
            var token = Request.Cookies["auth_token"];
                
            if (string.IsNullOrEmpty(token))
            {
                return Unauthorized(new { error = "Token cookie is missing" });
            }

            var result = await ValidateJwt(token);

            if (!result.IsValid)
            {
                return Unauthorized(new { error = result.Error });
            }

            return Ok(new
            {
                message = "JWT token is valid",
                claims = result.Claims
            });
        }

        private async Task<IActionResult> RedirectToCasdoor()
        {
            var state = GenerateState();

            Response.Cookies.Append("oidc_state", state, new CookieOptions
            {
                HttpOnly = true,
                Secure = true,
                SameSite = SameSiteMode.Lax,
                MaxAge = TimeSpan.FromMinutes(10)
            });

            var authorizationUrl = await _casdoorService.BuildAuthorizationUrlAsync(state);

            return Redirect(authorizationUrl);
        }

        private async Task<IActionResult> GetTokenFromCasdoor(string code, string returnedState)
        {
            var savedState = Request.Cookies["oidc_state"];

            if (string.IsNullOrEmpty(savedState) || savedState != returnedState)
            {
                return Unauthorized();
            }

            var token = await _casdoorService.ExchangeCodeForTokenAsync(code);

            if (string.IsNullOrEmpty(token))
            {
                return Unauthorized();
            }

            Response.Cookies.Append("auth_token", token, new CookieOptions
            {
                HttpOnly = true,
                Secure = true,
                SameSite = SameSiteMode.None,
                MaxAge = TimeSpan.FromHours(1)
            });

            Response.Cookies.Delete("oidc_state");

            return Redirect("http://localhost:5500/lab3/Frontend/index.html");

        }

        private async Task<JwtValidationResult> ValidateJwt(string token)
        {
            return await _jwtValidator.ValidateAsync(token);
        }

        private static string GenerateState()
        {
            var bytes = RandomNumberGenerator.GetBytes(32);

            return Convert.ToBase64String(bytes)
                .TrimEnd('=')
                .Replace('+', '-')
                .Replace('/', '_');
        }
    }
}