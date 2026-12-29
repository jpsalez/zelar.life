using Microsoft.EntityFrameworkCore;
using Zelar.Api.Common;
using Zelar.Api.Data;

namespace Zelar.Api.Modules.Assistant;

/// <summary>
/// Mantém os vetores iguais aos textos: calcula os novos e os mudados e tira os apagados, um paciente por
/// vez, quando um texto dele muda. Fora do laço dos trabalhos agendados, que tem os minutos da emergência contados.
/// </summary>
public class KnowledgeIndexer(
    IServiceScopeFactory scopes, IEmbedder embedder, ChangeFeed feed, ILogger<KnowledgeIndexer> logger)
    : BackgroundService
{
    // Pequeno, para a pergunta de alguém não esperar muito atrás de um lote.
    private const int BatchSize = 8;
    private const long Turn = 0x5645544F52;
    private static readonly TimeSpan Retry = TimeSpan.FromSeconds(15);

    /// <param name="patientId">Nulo para todos.</param>
    public async Task RunAsync(Guid? patientId, CancellationToken cancellationToken)
    {
        // Uma instância por vez: a seguinte já encontra os vetores prontos, em vez de calcular os mesmos.
        await using var scope = scopes.CreateAsyncScope();
        var database = scope.ServiceProvider.GetRequiredService<ZelarDbContext>().Database;
        await database.OpenConnectionAsync(cancellationToken);
        await database.ExecuteSqlAsync($"SELECT pg_advisory_lock({Turn})", cancellationToken);
        try
        {
            await IndexAsync(
                patientId, KnowledgeSource.Fact, KnowledgeTexts.Facts, KnowledgeText.Of, cancellationToken);
            await IndexAsync(
                patientId, KnowledgeSource.Record, KnowledgeTexts.Records, KnowledgeText.Of, cancellationToken);
            await IndexAsync(
                patientId, KnowledgeSource.Handoff, KnowledgeTexts.Handoffs, KnowledgeText.Of, cancellationToken);
            await IndexAsync(
                patientId, KnowledgeSource.HandoffNote, KnowledgeTexts.Notes, KnowledgeText.Of, cancellationToken);
        }
        finally
        {
            await database.ExecuteSqlAsync($"SELECT pg_advisory_unlock({Turn})", CancellationToken.None);
        }
    }

    private async Task IndexAsync<T>(
        Guid? patientId, KnowledgeSource source, Func<ZelarDbContext, IQueryable<T>> textsOf, Func<T, KnowledgeText> read,
        CancellationToken cancellationToken)
        where T : class
    {
        int count;
        do
        {
            // Um contexto por lote: o acervo inteiro não fica na memória.
            await using var scope = scopes.CreateAsyncScope();
            var database = scope.ServiceProvider.GetRequiredService<ZelarDbContext>();
            var texts = textsOf(database);
            var vectors = database.KnowledgeVectors.Where(vector => vector.Source == source);
            if (patientId is not null)
            {
                texts = texts.Where(text => EF.Property<Guid>(text, "PatientId") == patientId);
                vectors = vectors.Where(vector => vector.PatientId == patientId);
            }

            var outdated = await texts
                .Where(text => !vectors.Any(vector => vector.SourceId == EF.Property<Guid>(text, "Id")
                    && vector.SourceVersion == EF.Property<uint>(text, "Version")))
                .Take(BatchSize)
                .ToListAsync(cancellationToken);
            await SaveAsync(database, outdated, read, cancellationToken);
            count = outdated.Count;
            if (count < BatchSize)
            {
                await vectors.Where(vector => !texts.Any(text => EF.Property<Guid>(text, "Id") == vector.SourceId))
                    .ExecuteDeleteAsync(cancellationToken);
            }
        }
        while (count == BatchSize);
    }

    private async Task SaveAsync<T>(
        ZelarDbContext database, List<T> entities, Func<T, KnowledgeText> read, CancellationToken cancellationToken)
        where T : class
    {
        if (entities.Count == 0)
        {
            return;
        }

        KnowledgeText[] texts = [.. entities.Select(read)];
        var embeddings = await embedder.EmbedTextsAsync(texts.Select(text => text.Text), cancellationToken);
        foreach (var (entity, text, embedding) in entities.Zip(texts, embeddings))
        {
            var version = database.Entry(entity).Property<uint>("Version").CurrentValue;
            if (await database.KnowledgeVectors.FindAsync([text.Source, text.Id], cancellationToken) is { } vector)
            {
                (vector.SourceVersion, vector.Embedding) = (version, embedding);
                continue;
            }

            database.Add(new KnowledgeVector
            {
                Source = text.Source,
                SourceId = text.Id,
                PatientId = text.PatientId,
                SourceVersion = version,
                Embedding = embedding,
            });
        }

        await database.SaveChangesAsync(cancellationToken);
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            // O serviço fora do ar não derruba a API: a busca segue por palavras, e a próxima volta tenta de novo.
            try
            {
                await FollowAsync(stoppingToken);
            }
            catch (Exception exception) when (!stoppingToken.IsCancellationRequested)
            {
                logger.LogWarning("Falha ao calcular os vetores: {Reason}", exception.GetType().Name);
                await Task.Delay(Retry, stoppingToken);
            }
        }
    }

    /// <summary>Tudo uma vez e, daí em diante, só o que muda; até falhar ou perder alguma mudança.</summary>
    private async Task FollowAsync(CancellationToken stoppingToken)
    {
        using var end = CancellationTokenSource.CreateLinkedTokenSource(stoppingToken);
        try
        {
            var changes = feed.Subscribe(change => change.Topic == ChangeTopics.Knowledge, end.Token);
            await RunAsync(null, stoppingToken);
            await foreach (var change in changes.ReadAllAsync(stoppingToken))
            {
                await RunAsync(change.PatientId, stoppingToken);
            }
        }
        finally
        {
            await end.CancelAsync();
        }
    }
}
