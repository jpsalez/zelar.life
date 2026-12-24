namespace Zelar.Tests;

public class FakeClock(DateTimeOffset now) : TimeProvider
{
    public DateTimeOffset Now { get; set; } = now;

    private Action _expire = () => { };

    public override DateTimeOffset GetUtcNow() => Now;

    public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
    {
        _expire = () => callback(state);
        return base.CreateTimer(callback, state, dueTime, period);
    }

    /// <summary>Vence já o último temporizador criado, como o prazo de um turno.</summary>
    public void ExpireLastTimer() => _expire();
}
