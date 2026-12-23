using Microsoft.EntityFrameworkCore;
using Zelar.Api.Data;

namespace Zelar.Tests;

/// <summary>Entidade editável de teste, enquanto o modelo não tem nenhuma.</summary>
public class Note
{
    public Guid Id { get; init; } = Guid.CreateVersion7();
    public required string Text { get; set; }
    public uint Version { get; set; }
}

public class TestDbContext(DbContextOptions<ZelarDbContext> options) : ZelarDbContext(options)
{
    public DbSet<Note> Notes => Set<Note>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        modelBuilder.Entity<Note>().Property(note => note.Version).IsRowVersion();
    }
}
