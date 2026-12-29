using Microsoft.EntityFrameworkCore;
using Zelar.Api.Common;
using Zelar.Api.Data;

namespace Zelar.Api.Modules.Assistant;

/// <summary>
/// Mantém os vetores iguais aos textos: calcula os novos e os mudados e tira os apagados. Fora do laço dos trabalhos
/// agendados, que tem os minutos da emergência contados.
/// </summary>
public class KnowledgeIndexer(
    IServiceScopeFactory scopes, IEmbedder embedder, TimeProvider clock, ILogger<KnowledgeIndexer> logger)
    : BackgroundService
{
    // Pequeno, para a pergunta de alguém não esperar muito atrás de um lote.
    private const int BatchSize = 8;
    private static readonly TimeSpan Interval = TimeSpan.FromSeconds(15);

    public async Task RunAsync(CancellationToken cancellationToken)
    {
        await IndexAsync(KnowledgeSource.Fact, KnowledgeTexts.Facts, KnowledgeText.Of, cancellationToken);
        await IndexAsync(KnowledgeSource.Record, KnowledgeTexts.Records, KnowledgeText.Of, cancellationToken);
        await IndexAsync(KnowledgeSource.Handoff, KnowledgeTexts.Handoffs, KnowledgeText.Of, cancellationToken);
        await IndexAsync(KnowledgeSource.HandoffNote, KnowledgeTexts.Notes, KnowledgeText.Of, cancellationToken);
    }

    private async Task IndexAsync<T>(
        KnowledgeSource source, Func<ZelarDbContext, IQueryable<T>> textsOf, Func<T, KnowledgeText> read,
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
        using var timer = new PeriodicTimer(Interval, clock);
        do
        {
            // O serviço fora do ar não derruba a API: a busca segue por palavras, e a próxima rodada tenta de novo.
            try
            {
                await RunAsync(stoppingToken);
            }
            catch (Exception exception) when (!stoppingToken.IsCancellationRequested)
            {
                logger.LogWarning("Falha ao calcular os vetores: {Reason}", exception.GetType().Name);
            }
        }
        while (await timer.WaitForNextTickAsync(stoppingToken));
    }
}
