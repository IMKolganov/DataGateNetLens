namespace DataGateNetLens.Core;

/// <summary>Counts internet traffic of the current period and warns once at 80 and at 100 percent.</summary>
public sealed class PlanWatcher(NetLensStore store)
{
    // Summing a month of history every second would be wasted work.
    private static readonly TimeSpan Interval = TimeSpan.FromSeconds(10);
    private static readonly int[] Levels = [100, 80];

    private DateTimeOffset _checked = DateTimeOffset.MinValue;
    private volatile bool _stale = true;
    private (long Used, long Limit) _state;

    /// <summary>The plan was changed, so the next check must not use what it remembers.</summary>
    public void Invalidate() => _stale = true;

    /// <summary>Call once per second.</summary>
    public (long Used, long Limit, LogEvent? Warning) Check(DateTimeOffset now)
    {
        if (!_stale && now - _checked < Interval)
            return (_state.Used, _state.Limit, null);

        (_stale, _checked) = (false, now);
        var plan = store.Plan;
        if (plan.LimitBytes <= 0)
        {
            _state = default;
            return (0, 0, null);
        }

        var start = plan.PeriodStart(now);
        _state = (store.InternetBytes(start), plan.LimitBytes);

        var percent = _state.Used * 100.0 / plan.LimitBytes;
        var level = Levels.FirstOrDefault(l => percent >= l);
        var (warnedPeriod, warnedLevel) = store.Warned;
        var period = start.ToUnixTimeSeconds();
        if (level == 0 || (warnedPeriod == period && warnedLevel >= level))
            return (_state.Used, _state.Limit, null);

        store.Warned = (period, level);
        var warning = store.AddEvent(now, LogKind.DataLimit, "NetLens", level.ToString(), null, true);
        return (_state.Used, _state.Limit, warning);
    }
}
