namespace Zelar.Api.Jobs;

public static class Schedule
{
    /// <summary>Um anúncio perdido, ou uma mudança feita com o banco fora do ar, só atrasa o trabalho até aqui.</summary>
    private static readonly TimeSpan Longest = TimeSpan.FromMinutes(1);

    /// <summary>O que acabou de rodar e segue vencido espera um pouco, para não girar em falso.</summary>
    public static readonly TimeSpan Retry = TimeSpan.FromSeconds(10);

    /// <summary>Quanto dormir até a próxima hora marcada.</summary>
    public static TimeSpan SleepUntil(DateTimeOffset? next, DateTimeOffset now) =>
        next is null || next > now + Longest ? Longest
        : next <= now ? Retry
        : next.Value - now;
}
