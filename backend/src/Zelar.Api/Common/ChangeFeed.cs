using System.Collections.Concurrent;
using System.Threading.Channels;

namespace Zelar.Api.Common;

/// <summary>O que mudou, sem o conteúdo: quem recebe busca de novo.</summary>
/// <param name="UserId">Só em <see cref="ChangeTopics.Inbox"/> e <see cref="ChangeTopics.Members"/>: de quem é.</param>
public record DataChange(string Topic, Guid PatientId, Guid? UserId);

/// <summary>Os assuntos que os gatilhos do banco anunciam (migração PatientChanges).</summary>
public static class ChangeTopics
{
    public const string Care = "care";
    public const string Emergency = "emergency";
    public const string Inbox = "inbox";
    public const string Members = "members";
    public const string Knowledge = "knowledge";
    public const string Delivery = "delivery";
}

/// <summary>Distribui, nesta instância, as mudanças que o banco anuncia.</summary>
public sealed class ChangeFeed
{
    private const int Capacity = 100;

    private readonly ConcurrentDictionary<ChannelWriter<DataChange>, Func<DataChange, bool>> _subscribers = new();

    /// <summary>Sem ouvir o banco, uma conexão de pé enganaria o app, que deixaria de perguntar.</summary>
    public bool IsListening { get; private set; }

    /// <returns>As mudanças. Terminam se alguma se perdeu: quem assina precisa buscar tudo e assinar de novo.</returns>
    public ChannelReader<DataChange> Subscribe(Func<DataChange, bool> wants, CancellationToken until)
    {
        var channel = Channel.CreateBounded<DataChange>(Capacity);
        _subscribers[channel.Writer] = wants;
        until.Register(() => End(channel.Writer));
        return channel.Reader;
    }

    public void Publish(DataChange change)
    {
        foreach (var (writer, wants) in _subscribers)
        {
            if (wants(change) && !writer.TryWrite(change))
            {
                End(writer);
            }
        }
    }

    /// <summary>Quem assinava antes pode ter perdido alguma mudança, e recomeça.</summary>
    public void SetListening(bool listening)
    {
        IsListening = listening;
        foreach (var writer in _subscribers.Keys)
        {
            End(writer);
        }
    }

    private void End(ChannelWriter<DataChange> writer)
    {
        _subscribers.TryRemove(writer, out _);
        writer.TryComplete();
    }
}
