namespace Chamados.Domain;

// Casos de uso dos chamados: abrir, editar, iniciar, resolver, cancelar e listar.
// Recebe por injeção de dependência o repositório (onde guardar) e o relógio (que horas são).
// Não sabe se os dados estão na memória ou num banco: só conhece a interface IChamadoRepositorio.
public sealed class ChamadoServico(IChamadoRepositorio repositorio, TimeProvider relogio)
{
    public async Task<Chamado> AbrirAsync(NovoChamado comando, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(comando);

        var chamado = new Chamado(comando.Titulo, comando.Prioridade, comando.Descricao, relogio.GetUtcNow());
        await repositorio.AdicionarAsync(chamado, cancellationToken);
        return chamado;
    }

    // Busca um chamado. Devolve null quando o Id não existe.
    public Task<Chamado?> ObterAsync(Guid id, CancellationToken cancellationToken = default)
        => repositorio.ObterAsync(id, cancellationToken);

    // Edita título, prioridade e descrição.
    // Só aceita se a versão que o usuário leu ainda for a atual (ninguém mudou o chamado nesse meio tempo).
    public Task<Chamado> EditarAsync(Guid id, EdicaoChamado comando, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(comando);

        return AlterarAsync(id, chamado =>
        {
            if (chamado.Versao != comando.VersaoEsperada)
            {
                throw new ConcorrenciaException(id, comando.VersaoEsperada, chamado.Versao);
            }

            chamado.Editar(comando.Titulo, comando.Prioridade, comando.Descricao);
        }, cancellationToken);
    }

    public Task<Chamado> IniciarAtendimentoAsync(Guid id, string responsavel, CancellationToken cancellationToken = default)
        => AlterarAsync(id, chamado => chamado.IniciarAtendimento(responsavel, relogio.GetUtcNow()), cancellationToken);

    public Task<Chamado> ResolverAsync(Guid id, string solucao, CancellationToken cancellationToken = default)
        => AlterarAsync(id, chamado => chamado.Resolver(solucao, relogio.GetUtcNow()), cancellationToken);

    public Task<Chamado> CancelarAsync(Guid id, string motivo, CancellationToken cancellationToken = default)
        => AlterarAsync(id, chamado => chamado.Cancelar(motivo, relogio.GetUtcNow()), cancellationToken);

    public Task<IReadOnlyList<ResumoChamado>> ListarAsync(
        FiltroChamados filtro,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(filtro);
        return repositorio.ListarAsync(filtro, cancellationToken: cancellationToken);
    }

    // Uma página da lista.
    // Se o número da página não existir, usa a mais próxima: ?pagina=99 mostra a última, sem erro.
    // Faz duas consultas: uma conta o total e a outra traz só os itens da página.
    public async Task<Pagina<ResumoChamado>> ListarPaginaAsync(
        FiltroChamados filtro,
        int numero,
        int tamanhoPagina,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(filtro);
        ArgumentOutOfRangeException.ThrowIfLessThan(tamanhoPagina, 1);

        var total = await repositorio.ContarAsync(filtro, cancellationToken);
        var totalPaginas = Math.Max(1, (total + tamanhoPagina - 1) / tamanhoPagina);
        numero = Math.Clamp(numero, 1, totalPaginas);

        var itens = await repositorio.ListarAsync(
            filtro, (numero - 1) * tamanhoPagina, tamanhoPagina, cancellationToken);

        return new Pagina<ResumoChamado>(itens, numero, tamanhoPagina, total);
    }

    public Task<EstatisticasChamados> ObterEstatisticasAsync(CancellationToken cancellationToken = default)
        => repositorio.ObterEstatisticasAsync(cancellationToken);

    // Buscar, alterar e gravar de uma vez é tarefa do repositório.
    // Com banco de dados, é lá que o EF Core acompanha o que mudou e confere a versão.
    private Task<Chamado> AlterarAsync(Guid id, Action<Chamado> alteracao, CancellationToken cancellationToken)
        => repositorio.AlterarAsync(id, alteracao, cancellationToken);
}
