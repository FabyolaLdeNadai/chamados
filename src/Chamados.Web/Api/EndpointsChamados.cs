using Chamados.Domain;
using Chamados.Web.Pages.Chamados;
using Microsoft.AspNetCore.Http.HttpResults;

namespace Chamados.Web.Api;

// API JSON dos chamados, toda debaixo de /api/chamados.
// O FiltroExcecoesDominio transforma os erros do domínio em respostas HTTP (400, 404 ou 409),
// então nenhum endpoint precisa de try/catch.
// O WithSummary de cada endpoint aparece na documentação da API (/openapi/v1.json).
public static class EndpointsChamados
{
    public static RouteGroupBuilder MapApiChamados(this IEndpointRouteBuilder app)
    {
        var api = app.MapGroup("/api/chamados")
            .AddEndpointFilter<FiltroExcecoesDominio>()
            .WithTags("Chamados");   // agrupa estes endpoints na documentação

        api.MapGet("/", (StatusChamado? status, Prioridade? prioridadeMinima, string? texto, OrdemChamados? ordem,
                ChamadoServico servico, CancellationToken cancellationToken)
            => servico.ListarAsync(
                new FiltroChamados(status, prioridadeMinima, texto, ordem ?? OrdemChamados.Prioridade),
                cancellationToken))
            .WithSummary("Lista chamados, com filtros opcionais por status, prioridade mínima e texto");

        api.MapGet("/estatisticas", (ChamadoServico servico, CancellationToken cancellationToken)
            => servico.ObterEstatisticasAsync(cancellationToken))
            .WithSummary("Totais por status e prioridade e tempo médio de resolução");

        // O tipo de retorno Results<Ok<...>, NotFound> já diz os dois resultados possíveis (200 ou 404).
        // Com isso, a documentação da API lista os dois sozinha.
        api.MapGet("/{id:guid}", async Task<Results<Ok<DetalheChamadoResposta>, NotFound>> (Guid id,
                ChamadoServico servico, CancellationToken cancellationToken)
            => await servico.ObterAsync(id, cancellationToken) is { } chamado
                ? TypedResults.Ok(DetalheChamadoResposta.De(chamado))
                : TypedResults.NotFound())
            .WithSummary("Detalhe de um chamado, com o histórico de status");

        // O corpo usa o mesmo ChamadoInput das telas, com os mesmos [Required], [StringLength] e [TextoSignificativo].
        // A validação automática (AddValidation no Program.cs) confere antes de o código rodar.
        // Se algo estiver errado, responde 400 com a lista de erros por campo.
        api.MapPost("/", async (ChamadoInput entrada, ChamadoServico servico, CancellationToken cancellationToken) =>
        {
            var chamado = await servico.AbrirAsync(entrada.ParaComando(), cancellationToken);
            return TypedResults.Created($"/api/chamados/{chamado.Id}", ResumoChamado.De(chamado));
        })
        .WithSummary("Abre um chamado")
        .ProducesValidationProblem();

        // Edição: o corpo traz a versão lida. Se a versão estiver desatualizada, o filtro responde 409.
        api.MapPut("/{id:guid}", async (Guid id, EdicaoChamado comando, ChamadoServico servico,
                CancellationToken cancellationToken)
            => ResumoChamado.De(await servico.EditarAsync(id, comando, cancellationToken)))
            .WithSummary("Edita título, prioridade e descrição, conferindo a versão lida");

        api.MapPost("/{id:guid}/atendimento", async (Guid id, IniciarAtendimentoRequest requisicao,
                ChamadoServico servico, CancellationToken cancellationToken)
            => ResumoChamado.De(await servico.IniciarAtendimentoAsync(id, requisicao.Responsavel, cancellationToken)))
            .WithSummary("Inicia o atendimento, atribuindo um responsável");

        // Rotas do desafio do Módulo 2: resolver e cancelar pela API.
        api.MapPost("/{id:guid}/resolucao", async (Guid id, ResolverRequest requisicao,
                ChamadoServico servico, CancellationToken cancellationToken)
            => ResumoChamado.De(await servico.ResolverAsync(id, requisicao.Solucao, cancellationToken)))
            .WithSummary("Resolve o chamado, registrando a solução aplicada");

        api.MapPost("/{id:guid}/cancelamento", async (Guid id, CancelarRequest requisicao,
                ChamadoServico servico, CancellationToken cancellationToken)
            => ResumoChamado.De(await servico.CancelarAsync(id, requisicao.Motivo, cancellationToken)))
            .WithSummary("Cancela o chamado, registrando o motivo");

        return api;
    }
}

// Corpos (JSON) das requisições de iniciar, resolver e cancelar.
public sealed record IniciarAtendimentoRequest(string Responsavel);

public sealed record ResolverRequest(string Solucao);

public sealed record CancelarRequest(string Motivo);
