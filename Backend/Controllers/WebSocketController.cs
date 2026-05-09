using Backend.Models;
using Backend.Services;
using Microsoft.AspNetCore.Mvc;
using ProtoBuf;
using System.Net.WebSockets;
using System.Text;

namespace Backend.Controllers
{
    [ApiController]
    [Route("")]
    public class WebSocketController : ControllerBase
    {
        private readonly JwtValidator _jwtValidator;
        private readonly WebSocketSessionManager _sessionManager;

        public WebSocketController(
            JwtValidator jwtValidator,
            WebSocketSessionManager sessionManager)
        {
            _jwtValidator = jwtValidator;
            _sessionManager = sessionManager;
        }

        [HttpGet("ws")]
        public async Task<IActionResult> Connect()
        {

            var token = Request.Cookies["auth_token"];

            if (string.IsNullOrEmpty(token))
            {
                return Unauthorized(new { error = "Token cookie is missing" });
            }

            var validationResult = await _jwtValidator.ValidateAsync(token);

            if (!validationResult.IsValid)
            {
                return Unauthorized(new { error = validationResult.Error });
            }

            using var socket = await HttpContext.WebSockets.AcceptWebSocketAsync();

            var sessionId = _sessionManager.Add(socket);

            try
            {
                await ReceiveLoop(socket, sessionId);
            }
            finally
            {
                _sessionManager.Remove(sessionId);
            }

            return new EmptyResult();
        }

        private async Task ReceiveLoop(WebSocket socket, Guid sessionId)
        {
            var buffer = new byte[4096];

            while (socket.State == WebSocketState.Open)
            {
                var result = await socket.ReceiveAsync(
                    new ArraySegment<byte>(buffer),
                    CancellationToken.None);

                if (result.MessageType == WebSocketMessageType.Close)
                {
                    await socket.CloseAsync(
                        WebSocketCloseStatus.NormalClosure,
                        "Closed",
                        CancellationToken.None);

                    break;
                }

                using var memoryStream = new MemoryStream(buffer, 0, result.Count);

                var subscription = Serializer.Deserialize<SubscriptionRequest>(memoryStream);

                var symbols = subscription.Symbols
                    .Select(symbol => symbol.Trim().ToLower())
                    .Where(symbol => !string.IsNullOrWhiteSpace(symbol))
                    .ToList();

                _sessionManager.Subscribe(sessionId, symbols);
            }
        }
    }
}