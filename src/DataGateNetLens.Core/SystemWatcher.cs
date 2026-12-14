namespace DataGateNetLens.Core;

/// <summary>Someone who is looking at this computer's desktop from another one.</summary>
public sealed record RemoteSession(int Id, string Client, string User);

/// <summary>What the watcher compares from one look at the system to the next. Null means unknown.</summary>
/// <param name="Dns">DNS servers of every connected adapter.</param>
/// <param name="Proxy">Proxy of every signed in user, empty text for none.</param>
public sealed record SystemState(
    IReadOnlyDictionary<string, string> Dns,
    IReadOnlyDictionary<string, string> Proxy,
    bool? Internet,
    string HostsFile,
    string? HostsHash,
    IReadOnlyList<string>? Adapters,
    IReadOnlyList<RemoteSession> Remote);

public interface ISystemProbe
{
    SystemState Read();
}

/// <summary>
/// Turns changes of the system into log events. What was seen last is kept in the database,
/// so a change made while the service was not running is noticed too.
/// </summary>
public sealed class SystemWatcher(NetLensStore store)
{
    private readonly Dictionary<string, string> _previous = [];
    private readonly HashSet<(int Id, string Client)> _sessions = [];
    private bool? _online;
    private DateTimeOffset? _lostAt;

    /// <summary>
    /// The computer slept. The network needs a while to come back, and that is not an outage.
    /// </summary>
    public void Resumed()
    {
        _previous.Remove("internet");
        _online = null;
        _lostAt = null;
    }

    public List<LogEvent> Check(DateTimeOffset now, SystemState state)
    {
        var events = new List<LogEvent>();
        void Add(LogKind kind, string subject, string message) =>
            events.Add(store.AddEvent(now, kind, subject, message, null, true));

        // An adapter without servers is one that is still connecting.
        foreach (var (adapter, servers) in state.Dns.Where(d => d.Value.Length > 0))
        {
            if (Changed($"dns:{adapter}", servers) is { } before)
                Add(LogKind.DnsChanged, adapter, $"{before} → {servers}");
        }

        foreach (var (user, proxy) in state.Proxy)
        {
            var text = proxy.Length > 0 ? proxy : "—";
            if (Changed($"proxy:{user}", text) is { } before)
                Add(LogKind.ProxyChanged, "Windows", $"{before} → {text}");
        }

        if (state.HostsHash is { } hash && Changed("hosts", hash) is not null)
            Add(LogKind.HostsChanged, "hosts", state.HostsFile);

        if (state.Adapters is { } adapters
            && Changed("adapters", string.Join('\n', adapters.Order(StringComparer.Ordinal))) is { } old)
        {
            var known = old.Split('\n', StringSplitOptions.RemoveEmptyEntries);
            foreach (var added in adapters.Except(known))
                Add(LogKind.AdaptersChanged, added, "added");
            foreach (var removed in known.Except(adapters))
                Add(LogKind.AdaptersChanged, removed, "removed");
        }

        if (state.Internet is { } online && Settled("internet", online.ToString()))
        {
            // At start nothing is reported: right after a boot the network is often not up yet.
            if (_online == true && !online)
            {
                _lostAt = now;
                Add(LogKind.InternetChanged, "Internet", "lost");
            }
            else if (online && _lostAt is { } lost)
            {
                _lostAt = null;
                Add(LogKind.InternetChanged, "Internet", $"restored:{(int)Math.Ceiling((now - lost).TotalMinutes)}");
            }

            _online = online;
        }

        // A session that is already there at start is reported as well.
        foreach (var session in state.Remote)
        {
            if (_sessions.Add((session.Id, session.Client)))
                Add(LogKind.RemoteDesktop, session.Client, session.User);
        }

        _sessions.RemoveWhere(seen => !state.Remote.Any(s => s.Id == seen.Id && s.Client == seen.Client));
        return events;
    }

    /// <summary>A value counts after two equal readings, which passes over the flicker of reconnecting.</summary>
    private bool Settled(string key, string value)
    {
        var same = _previous.TryGetValue(key, out var last) && last == value;
        _previous[key] = value;
        return same;
    }

    /// <summary>Returns what was there before when a settled value differs from the remembered one.</summary>
    private string? Changed(string key, string value)
    {
        if (!Settled(key, value))
            return null;

        var known = store.Seen(key);
        if (known == value)
            return null;

        store.SetSeen(key, value);
        return known;
    }
}
