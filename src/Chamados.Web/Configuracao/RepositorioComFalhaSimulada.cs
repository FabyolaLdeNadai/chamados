using Chamados.Domain;

namespace Chamados.Web.Configuracao;

// Repositório "de mentira" que envolve o repositório real e faz a listagem falhar de vez em quando.
// Existe só para testar se a tela aguenta um erro sem travar.
// É ligado pela configuração Simulacao:FalhaNaListagemACada.
//
// Isso se chama Decorator: a classe implementa a mesma interface (IChamadoRepositorio),
// repassa o trabalho para o repositório real e acrescenta um comportamento por fora.
public sealed class RepositorioComFalhaSimulada(IChamadoRepositorio interno, int aCada) : IChamadoRepositorio
{
    // Quantas listagens já foram feitas.
    private int _listagens;

    public Task<IReadOnlyList<Chamado>> ListarAsync(CancellationToken cancellationToken = default)
    {
        // Interlocked.Increment soma 1 de forma segura quando várias abas listam ao mesmo tempo.
        // Um _listagens++ comum poderia contar errado nesse caso.
        if (Interlocked.Increment(ref _listagens) % aCada == 0)
        {
            throw new InvalidOperationException(
                "Falha simulada na listagem (Simulacao:FalhaNaListagemACada).");
        }

        return interno.ListarAsync(cancellationToken);
    }

    // Os outros métodos só repassam para o repositório real, sem falhar.
    public Task<Chamado?> ObterAsync(Guid id, CancellationToken cancellationToken = default)
        => interno.ObterAsync(id, cancellationToken);

    public Task AdicionarAsync(Chamado chamado, CancellationToken cancellationToken = default)
        => interno.AdicionarAsync(chamado, cancellationToken);

    public Task AtualizarAsync(Chamado chamado, CancellationToken cancellationToken = default)
        => interno.AtualizarAsync(chamado, cancellationToken);
}