using System.Collections.Generic;
using System.Threading.Tasks;

namespace Monopoly5D
{
    public sealed class SessionManager
    {
        private readonly List<GameSession> _sessions = [];

        public IReadOnlyList<GameSession> Sessions => _sessions;

        public GameSession CreateSession(int? randomSeed = null)
        {
            GameSession session = new(randomSeed);
            _sessions.Add(session);
            return session;
        }

        public GameSession CreateSession(GameDefinition definition, int? randomSeed = null)
        {
            GameSession session = new(definition, randomSeed);
            _sessions.Add(session);
            return session;
        }

        public GameSession LoadSession(string path)
        {
            GameSession session = GameSession.Load(path);
            _sessions.Add(session);
            return session;
        }

        public void CloseSession(GameSession session)
        {
            if (_sessions.Remove(session))
            {
                session.Dispose();
            }
        }

        public async ValueTask CloseSessionAsync(GameSession session)
        {
            if (_sessions.Remove(session))
            {
                await session.DisposeAsync();
            }
        }
    }
}
