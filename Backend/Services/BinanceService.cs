using System.Net.WebSockets;
using System.Text;
using System.Text.Json;

namespace Backend.Services
{
    public class BinanceService : BackgroundService
    {
        private readonly WebSocketSessionManager _sessionManager;

        public BinanceService(WebSocketSessionManager sessionManager)
        {
            _sessionManager = sessionManager;
        }

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            var url = "wss://stream.binance.com:9443/stream?streams=btcusdt@trade/ethusdt@trade/ltcusdt@trade/bnbusdt@trade";

            while (!stoppingToken.IsCancellationRequested)
            {
                try
                {
                    using var socket = new ClientWebSocket();


                    await socket.ConnectAsync(new Uri(url), stoppingToken);


                    while (socket.State == WebSocketState.Open && !stoppingToken.IsCancellationRequested)
                    {
                        var json = await ReceiveText(socket, stoppingToken);

                        using var document = JsonDocument.Parse(json);

                        var data = document.RootElement.GetProperty("data");

                        var symbol = data.GetProperty("s").GetString();
                        var price = data.GetProperty("p").GetString();
                        var eventTime = data.GetProperty("E").GetInt64();

                        await _sessionManager.BroadcastAsync(
                                symbol.ToLower(),
                                price.ToString(),
                                eventTime
                        );
                    }
                }
                catch(Exception ex)
                {
                    Console.WriteLine(ex.Message);
                }
            }
        }

        private static async Task<string> ReceiveText(ClientWebSocket socket, CancellationToken token)
        {
            var buffer = new byte[8192];

            using var memoryStream = new MemoryStream();

            WebSocketReceiveResult result;

            do
            {
                result = await socket.ReceiveAsync(
                    new ArraySegment<byte>(buffer),
                    token
                );

                memoryStream.Write(buffer, 0, result.Count);
            }
            while (!result.EndOfMessage);

            return Encoding.UTF8.GetString(memoryStream.ToArray());
        }
    }
}