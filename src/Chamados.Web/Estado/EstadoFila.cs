using Chamados.Domain;
using Chamados.Web.Diagnostico;

namespace Chamados.Web.Estado;

// Guarda os totais da fila (quantos abertos, quantos em atendimento) para os componentes Blazor.
//
// Por que existe: a página de atendimento muda os chamados e o resumo do cabeçalho mostra os totais.
// Os dois não são pai e filho, então não dá para usar [Parameter] nem EventCallback.
// A solução é um serviço que os dois recebem por injeção de dependência.
//
// Registrado como Scoped no Program.cs. No Blazor, isso quer dizer uma instância por aba.
public sealed class EstadoFila(ChamadoServico servico, ILogger<EstadoFila> logger)
{
    // Totais da última atualização. Fica null até a primeira busca.
    // "private set": só esta classe pode mudar o valor.
    public EstatisticasChamados? Estatisticas { get; private set; }

    // Evento disparado quando os totais mudam. Quem quiser saber, se inscreve com +=.
    public event Action? Mudou;

    // Quantidade de chamados num status. Devolve 0 se ainda não houver dados.
    public int Contar(StatusChamado status)
        => Estatisticas?.PorStatus.GetValueOrDefault(status) ?? 0;

    // Busca os totais de novo e avisa os inscritos.
    public async Task AtualizarAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            Estatisticas = await servico.ObterEstatisticasAsync(cancellationToken);
            Mudou?.Invoke();
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // Os totais são só informação de apoio. Se falhar, continuam os últimos valores e o erro vai para o log.
            Registro.FalhaAoAtualizarTotais(logger, ex);
        }
    }
}