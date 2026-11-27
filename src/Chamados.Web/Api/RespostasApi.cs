using Chamados.Domain;

namespace Chamados.Web.Api;

// Formato da resposta do detalhe de um chamado na API (DTO = objeto só para transportar dados).
// A API nunca devolve a classe Chamado direto. Motivos:
//   - se a classe Chamado mudar, o JSON da API continua igual e quem usa a API não quebra;
//   - sai só o que quem chamou precisa ver.
public sealed record DetalheChamadoResposta(
    Guid Id,
    string Titulo,
    string? Descricao,
    StatusChamado Status,
    Prioridade Prioridade,
    string? Responsavel,
    string? Solucao,
    DateTimeOffset CriadoEm,
    DateTimeOffset? EncerradoEm,
    int Versao,
    IReadOnlyList<RegistroHistoricoResposta> Historico)
{
    // Monta a resposta a partir de um Chamado.
    public static DetalheChamadoResposta De(Chamado chamado) => new(
        chamado.Id, chamado.Titulo, chamado.Descricao, chamado.Status, chamado.Prioridade,
        chamado.Responsavel, chamado.Solucao, chamado.CriadoEm, chamado.EncerradoEm, chamado.Versao,
        [.. chamado.Historico.Select(r => new RegistroHistoricoResposta(r.De, r.Para, r.Em, r.Observacao))]);
}

// Um item do histórico, no formato da API.
public sealed record RegistroHistoricoResposta(StatusChamado De, StatusChamado Para, DateTimeOffset Em, string? Observacao);
