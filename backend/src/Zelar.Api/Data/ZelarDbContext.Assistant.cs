using Microsoft.EntityFrameworkCore;
using Zelar.Api.Modules.Assistant;
using Zelar.Api.Modules.Auth;
using Zelar.Api.Modules.Patients;

namespace Zelar.Api.Data;

public partial class ZelarDbContext
{
    public DbSet<Conversation> Conversations => Set<Conversation>();
    public DbSet<AssistantMessage> AssistantMessages => Set<AssistantMessage>();
    public DbSet<AssistantTurn> AssistantTurns => Set<AssistantTurn>();

    public DbSet<PatientMemory> PatientMemories => Set<PatientMemory>();
    public DbSet<AgentAction> AgentActions => Set<AgentAction>();

    public DbSet<PendingAction> PendingActions => Set<PendingAction>();

    private static void ConfigureAssistant(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Conversation>(conversation =>
        {
            conversation.HasOne<Patient>().WithMany().HasForeignKey(entity => entity.PatientId);
            conversation.HasOne<User>().WithMany().HasForeignKey(entity => entity.UserId);
            conversation.HasIndex(entity => new { entity.PatientId, entity.UserId }).IsUnique();
        });
        modelBuilder.Entity<AssistantMessage>(message =>
        {
            message.Property(entity => entity.Id).ValueGeneratedNever();
            message.Property(entity => entity.From).HasConversion<string>();
            // json, e não jsonb, que reordena as chaves: o histórico volta como veio.
            message.Property(entity => entity.Content).HasColumnType("json");
            message.Property(entity => entity.Reply).HasColumnType("json");
            message.HasOne<Conversation>().WithMany().HasForeignKey(entity => entity.ConversationId);
            message.HasIndex(entity => new { entity.ConversationId, entity.Seq }).IsUnique();
            message.HasIndex(entity => new { entity.ConversationId, entity.CreatedAt });
            message.HasIndex(entity => entity.ReplyToId).IsUnique();
        });
        modelBuilder.Entity<AgentAction>(action =>
        {
            action.Property(entity => entity.Id).ValueGeneratedNever();
            action.Property(entity => entity.Seq).UseIdentityAlwaysColumn();
            action.Property(entity => entity.Before).HasColumnType("jsonb");
            action.Property(entity => entity.After).HasColumnType("jsonb");
            action.HasOne<Patient>().WithMany().HasForeignKey(entity => entity.PatientId);
            action.HasOne<User>().WithMany().HasForeignKey(entity => entity.UserId);
            action.HasIndex(entity => new { entity.PatientId, entity.Seq });
            action.HasIndex(entity => entity.EntityId);
            action.HasIndex(entity => entity.MessageId);
        });
        modelBuilder.Entity<PendingAction>(pending =>
        {
            // json, para o comando voltar como foi escrito: o discriminador precisa vir primeiro.
            pending.Property(entity => entity.Command).HasColumnType("json");
            pending.HasOne<Patient>().WithMany().HasForeignKey(entity => entity.PatientId);
            pending.HasOne<User>().WithMany().HasForeignKey(entity => entity.UserId);
            pending.HasIndex(entity => entity.MessageId).IsUnique();
        });
        modelBuilder.Entity<PatientMemory>(memory =>
        {
            memory.HasKey(entity => entity.PatientId);
            memory.Property(entity => entity.PatientId).ValueGeneratedNever();
            memory.Property(entity => entity.Text).HasMaxLength(2000);
            memory.Property(entity => entity.Version).IsRowVersion();
            memory.HasOne<Patient>().WithOne().HasForeignKey<PatientMemory>(entity => entity.PatientId);
            memory.HasOne<User>().WithMany().HasForeignKey(entity => entity.UpdatedBy);
        });
        modelBuilder.Entity<AssistantTurn>(turn =>
        {
            turn.HasKey(entity => entity.MessageId);
            turn.Property(entity => entity.MessageId).ValueGeneratedNever();
            turn.Property(entity => entity.Status).HasConversion<string>();
            turn.HasOne<Conversation>().WithMany().HasForeignKey(entity => entity.ConversationId);
            turn.HasIndex(entity => entity.ConversationId).IsUnique().HasFilter("\"Status\" = 'Processing'");
        });
    }
}
