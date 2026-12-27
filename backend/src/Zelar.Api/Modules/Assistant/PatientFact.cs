using NpgsqlTypes;
using Zelar.Api.Common;

namespace Zelar.Api.Modules.Assistant;

/// <summary>Um fato duradouro sobre o paciente, que o assistente aprendeu ou alguém anotou.</summary>
public class PatientFact
{
    private string _text = "";

    public required Guid Id { get; init; }
    public required Guid PatientId { get; init; }
    public required string Text
    {
        get => _text;
        set => (_text, Words) = (value, TextWords.Of(value));
    }

    /// <summary>O texto sem acentos, para a busca achar quem escreve sem eles.</summary>
    public string Words { get; private set; } = "";

    /// <summary>Gerada pelo banco a partir de <see cref="Text"/> e <see cref="Words"/>.</summary>
    public NpgsqlTsVector Search { get; private set; } = null!;
    public required Guid AuthorUserId { get; init; }
    public required AuditVia Via { get; init; }
    public required DateTimeOffset CreatedAt { get; init; }
    public Guid? ReplacedById { get; set; }
    public DateTimeOffset? DeletedAt { get; set; }
    public uint Version { get; set; }
}
