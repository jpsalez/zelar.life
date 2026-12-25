using System.Threading.Channels;

namespace Zelar.Api.Common;

public record Email(string To, string Subject, string Body);

/// <summary>
/// E-mails saem depois da resposta: o que é feito dentro do pedido (procurar a conta, gravar, chamar o fornecedor)
/// faz a demora dizer se a conta existe. A fila fica na memória porque o corpo leva um link secreto, que não deve
/// ir ao banco; o que estiver nela numa queda se perde, e a pessoa pede de novo.
/// </summary>
public sealed class EmailQueue(IServiceScopeFactory scopes, IEmailSender sender, ILogger<EmailQueue> logger)
{
    private const int Capacity = 1000;

    private readonly Channel<Func<IServiceProvider, CancellationToken, Task<Email?>>> _pending =
        Channel.CreateBounded<Func<IServiceProvider, CancellationToken, Task<Email?>>>(Capacity);

    public void Enqueue(Email email) => Enqueue((_, _) => Task.FromResult<Email?>(email));

    /// <param name="prepare">Roda fora do pedido, num escopo próprio; nulo se não há o que enviar.</param>
    public void Enqueue(Func<IServiceProvider, CancellationToken, Task<Email?>> prepare)
    {
        if (!_pending.Writer.TryWrite(prepare))
        {
            logger.LogError("Fila de e-mails cheia: um e-mail não foi enviado.");
        }
    }

    public async Task SendPendingAsync(CancellationToken cancellationToken)
    {
        while (_pending.Reader.TryRead(out var prepare))
        {
            try
            {
                await using var scope = scopes.CreateAsyncScope();
                if (await prepare(scope.ServiceProvider, cancellationToken) is { } email)
                {
                    await sender.SendAsync(email.To, email.Subject, email.Body, cancellationToken);
                }
            }
            catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
            {
                // Só o tipo: a mensagem do fornecedor pode trazer o endereço ou o link.
                logger.LogError("Falha no envio de um e-mail: {Error}", exception.GetType().Name);
            }
        }
    }

    public ValueTask<bool> WaitAsync(CancellationToken cancellationToken) =>
        _pending.Reader.WaitToReadAsync(cancellationToken);
}

public class EmailDispatcher(EmailQueue queue) : BackgroundService
{
    private static readonly TimeSpan ShutdownGrace = TimeSpan.FromSeconds(5);

    /// <summary>No desligamento, o que já estava na fila ainda tem uns segundos para sair.</summary>
    public override async Task StopAsync(CancellationToken cancellationToken)
    {
        await base.StopAsync(cancellationToken);
        using var grace = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        grace.CancelAfter(ShutdownGrace);
        try
        {
            await queue.SendPendingAsync(grace.Token);
        }
        catch (OperationCanceledException)
        {
            // O prazo acabou: o que sobrou se perde, como numa queda.
        }
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (await queue.WaitAsync(stoppingToken))
        {
            await queue.SendPendingAsync(stoppingToken);
        }
    }
}
