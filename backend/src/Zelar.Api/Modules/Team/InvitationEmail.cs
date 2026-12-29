using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Zelar.Api.Common;
using Zelar.Api.Data;

namespace Zelar.Api.Modules.Team;

/// <summary>O convite que o próprio Zelar manda, quando o contato é um e-mail.</summary>
public partial class InvitationEmail(
    ZelarDbContext database, EmailQueue emails, IEmailSender sender, IConfiguration configuration, TimeProvider clock)
{
    // O endereço é de um terceiro: o teto, por quem convida, protege a caixa de entrada dele.
    private const int MaxPerDay = 20;

    /// <summary>
    /// Chamado depois de o convite estar gravado: antes, o link poderia não valer. Não se cancela com o pedido, que
    /// repetido já não traria o código.
    /// </summary>
    /// <returns>Falso se o e-mail não sai, e a pessoa precisa mandar o link.</returns>
    public async Task<bool> SendAsync(Guid invitationId, string? code)
    {
        if (code is null || sender is FakeEmailSender)
        {
            return false;
        }

        var invite = await (
            from invitation in database.Invitations
            where invitation.Id == invitationId && invitation.Contact.Contains("@")
            join patient in database.Patients on invitation.PatientId equals patient.Id
            join user in database.Users on invitation.CreatedByUserId equals user.Id
            select new { invitation.Contact, patient.Nickname, UserId = user.Id, user.Name })
            .SingleOrDefaultAsync();
        // Os nomes são texto livre: com um endereço dentro, o Zelar entregaria o golpe de outra pessoa.
        if (invite is null || Link().IsMatch(invite.Name) || Link().IsMatch(invite.Nickname))
        {
            return false;
        }

        // Criar e reenviar ficam na auditoria, já com este convite.
        var dayAgo = clock.GetUtcNow().AddDays(-1);
        var sent = await database.AuditEntries.CountAsync(
            entry => entry.ActorUserId == invite.UserId && entry.EntityType == nameof(Invitation)
                && (entry.Action == "create" || entry.Action == "resend") && entry.At > dayAgo);
        if (sent > MaxPerDay)
        {
            return false;
        }

        emails.Enqueue(new Email(
            invite.Contact, "Convite para o Zelar",
            $"{invite.Name} convidou você para ajudar no cuidado de {invite.Nickname} pelo Zelar.\n\n"
            + $"Para responder, abra o link. Ele vale por 7 dias:\n{configuration["App:WebUrl"]}/convite/{code}\n\n"
            + "Se você não conhece quem convidou, ignore este e-mail."));
        return true;
    }

    [GeneratedRegex(@"\S\.\S|/|[\r\n]")]
    private static partial Regex Link();
}
