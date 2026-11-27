using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Chamados.Domain;

namespace Chamados.Web.Api;

// Cliente HTTP da API de chamados: em vez de chamar o serviço direto, faz uma requisição para /api.
// É assim que um outro programa (um app de celular, por exemplo) usaria o sistema.
// Registrado com AddHttpClient no Program.cs: o HttpClient já vem com o endereço base configurado.
public sealed class ChamadosApiCliente(HttpClient http)
{
    // As mesmas regras de JSON do servidor: nomes em camelCase e enums como texto ("EmAtendimento").
    private static readonly JsonSerializerOptions OpcoesJson = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() }
    };

    // GET /api/chamados/estatisticas e converte o JSON da resposta em EstatisticasChamados.
    public async Task<EstatisticasChamados> ObterEstatisticasAsync(CancellationToken cancellationToken = default)
        => await http.GetFromJsonAsync<EstatisticasChamados>("api/chamados/estatisticas", OpcoesJson, cancellationToken)
           ?? throw new InvalidOperationException("A API respondeu sem conteúdo.");
}
