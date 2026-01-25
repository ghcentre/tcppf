using System.Collections.Concurrent;
using System.Net;

namespace Tcppf;

internal class SessionCounter
{
    private readonly ConcurrentDictionary<string, SessionItem> _sessions = new();
    private long _completedSessions = 0;

    public void RegisterSession(string listenerName, string sessionId, EndPoint? remoteEndpoint)
    {
        ArgumentException.ThrowIfNullOrEmpty(listenerName);
        ArgumentException.ThrowIfNullOrEmpty(sessionId);
        ArgumentNullException.ThrowIfNull(remoteEndpoint);

        var item = new SessionItem(listenerName, sessionId, remoteEndpoint);
        if (!_sessions.TryAdd(sessionId, item))
        {
            throw new ArgumentException($"Session {sessionId} already exists.");
        }
    }

    public void UnregisterSession(string sessionId)
    {
        ArgumentException.ThrowIfNullOrEmpty(sessionId);
        if(_sessions.TryRemove(sessionId, out _))
        {
            Interlocked.Increment(ref _completedSessions);
        }
    }

    public IEnumerable<IGrouping<string, SessionItem>> GetCurrentSessions()
    {
        var items = _sessions.Values;
        return items.GroupBy(x => x.ListenerName);
    }

    public long CompletedSessions => Interlocked.Read(ref _completedSessions);

    public class SessionItem(string listenerName, string sessionId, EndPoint? remoteEndpoint)
    {
        public string ListenerName { get; } = listenerName;
        public string SessionId { get; } = sessionId;
        public EndPoint? RemoteEndpoint { get; } = remoteEndpoint;
    }
}
