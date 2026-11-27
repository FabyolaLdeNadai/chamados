namespace Chamados.Domain;

// Contrato de "onde os chamados ficam guardados".
// O domínio só diz o que precisa; quem implementa decide como fazer.
// Hoje existem duas implementações:
//   - RepositorioChamadosEmMemoria: lista na memória, usada nos testes do domínio (rápidos, sem arquivo).
//   - RepositorioChamadosEf: banco SQLite com Entity Framework Core, usada pela aplicação (projeto Infra).
//
// As consultas recebem o filtro e devolvem só o que a tela precisa.
// Assim o banco faz o trabalho pesado (filtrar, ordenar, paginar) em vez do C#.
public interface IChamadoRepositorio
{
    // Um chamado completo, com o histórico. Devolve null se o Id não existir.
    Task<Chamado?> ObterAsync(Guid id, CancellationToken cancellationToken = default);

    Task AdicionarAsync(Chamado chamado, CancellationToken cancellationToken = default);

    // Busca o chamado, aplica a alteração e grava, tudo de uma vez.
    // Lança ChamadoNaoEncontradoException se o Id não existir
    // e ConcorrenciaException se outra pessoa gravou o chamado antes.
    Task<Chamado> AlterarAsync(Guid id, Action<Chamado> alteracao, CancellationToken cancellationToken = default);

    // Quantos chamados atendem ao filtro (usado na paginação).
    Task<int> ContarAsync(FiltroChamados filtro, CancellationToken cancellationToken = default);

    // Resumos filtrados e ordenados. "pular" e "pegar" servem para paginar.
    Task<IReadOnlyList<ResumoChamado>> ListarAsync(
        FiltroChamados filtro, int pular = 0, int? pegar = null, CancellationToken cancellationToken = default);

    Task<EstatisticasChamados> ObterEstatisticasAsync(CancellationToken cancellationToken = default);
}
