using System.Net.WebSockets;
using Backend.Models;
using ProtoBuf;

namespace Backend.Services
{
    public class WebSocketSessionManager
    {
        private readonly List<(Guid Id, WebSocket Socket, List<string> Symbols)> _sessions = new();

        public Guid Add(WebSocket socket)
        {
            var id = Guid.NewGuid();

            _sessions.Add((id, socket, new List<string>()));

            return id;
        }

        public void Remove(Guid id) 
        {
            _sessions.RemoveAll(session => session.Id == id);
        }
        public void Subscribe(Guid id, List<string> symbols)
        {
            for (var i = 0; i < _sessions.Count; i++)
            {
                if (_sessions[i].Id == id)
                {
                    _sessions[i] = (
                        _sessions[i].Id,
                        _sessions[i].Socket,
                        symbols);

                    break;
                }
            }
        }
        public async Task BroadcastAsync(string symbol, string price, long eventTime)
        {
            var update = new MarketUpdate
            {
                Symbol = symbol.ToUpper(),
                Price = price,
                EventTime = eventTime
            };

            byte[] bytes;

            using (var stream = new MemoryStream())
            {
                Serializer.Serialize(stream, update);
                bytes = stream.ToArray();
            }

            foreach (var session in _sessions)
            {
                if (session.Socket.State != WebSocketState.Open)
                {
                    continue;
                }

                if (!session.Symbols.Contains(symbol.ToLower()))
                {
                    continue;
                }

                await session.Socket.SendAsync(
                    new ArraySegment<byte>(bytes),
                    WebSocketMessageType.Binary,
                    true,
                    CancellationToken.None);
            }
        }
    }
}