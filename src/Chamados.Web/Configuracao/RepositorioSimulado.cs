using Chamados.Domain;

namespace Chamados.Web.Configuracao;

// Repositório "de laboratório" que envolve o repositório real (o do banco).
// Acrescenta, só para testes em desenvolvimento:
//   - um atraso de propósito nas consultas (Simulacao:LatenciaMs), para ver o "carregando" na tela;
//   - falhas de propósito na listagem (Simulacao:FalhaNaListagemACada), para testar o tratamento de erro.
//
// Isso se chama Decorator: implementa a mesma interface, repassa o trabalho para o repositório real
// e acrescenta um comportamento por fora. Substitui o RepositorioComFalhaSimulada do Módulo 6.
public sealed class RepositorioSimulado(IChamadoRepositorio interno, TimeProvider relogio, SimulacaoOptions opcoes)
    : IChamadoRepositorio
{
    // Quantas listagens já foram feitas.
    private int _listagens;

    public async Task<IReadOnlyList<ResumoChamado>> ListarAsync(
        FiltroChamados filtro, int pular = 0, int? pegar = null, CancellationToken cancellationToken = default)
    {
        await AtrasarAsync(cancellationToken);
        FalharSePedido();
        return await interno.ListarAsync(filtro, pular, pegar, cancellationToken);
    }

    public async Task<EstatisticasChamados> ObterEstatisticasAsync(CancellationToken cancellationToken = default)
    {
        await AtrasarAsync(cancellationToken);
        FalharSePedido();
        return await interno.ObterEstatisticasAsync(cancellationToken);
    }

    public async Task<int> ContarAsync(FiltroChamados filtro, CancellationToken cancellationToken = default)
    {
        await AtrasarAsync(cancellationToken);
        return await interno.ContarAsync(filtro, cancellationToken);
    }

    // Ler, adicionar e alterar um chamado só repassam para o repositório real, sem atraso nem falha.
    public Task<Chamado?> ObterAsync(Guid id, CancellationToken cancellationToken = default)
        => interno.ObterAsync(id, cancellationToken);

    public Task AdicionarAsync(Chamado chamado, CancellationToken cancellationToken = default)
        => interno.AdicionarAsync(chamado, cancellationToken);

    public Task<Chamado> AlterarAsync(Guid id, Action<Chamado> alteracao, CancellationToken cancellationToken = default)
        => interno.AlterarAsync(id, alteracao, cancellationToken);

    // Espera o tempo configurado. Usa o relógio injetado para os testes poderem controlar a espera.
    private Task AtrasarAsync(CancellationToken cancellationToken)
        => opcoes.LatenciaMs > 0
            ? Task.Delay(TimeSpan.FromMilliseconds(opcoes.LatenciaMs), relogio, cancellationToken)
            : Task.CompletedTask;

    private void FalharSePedido()
    {
        // Interlocked.Increment soma 1 de forma segura quando várias abas consultam ao mesmo tempo.
        if (opcoes.FalhaNaListagemACada > 0
            && Interlocked.Increment(ref _listagens) % opcoes.FalhaNaListagemACada == 0)
        {
            throw new InvalidOperationException(
                "Falha simulada na listagem (Simulacao:FalhaNaListagemACada).");
        }
    }
}
