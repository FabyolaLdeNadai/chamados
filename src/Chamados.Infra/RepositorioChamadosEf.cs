using Chamados.Domain;
using Microsoft.EntityFrameworkCore;

namespace Chamados.Infra;

// Guarda os chamados no banco SQLite usando o Entity Framework Core.
// Cada método cria o próprio DbContext, usa e descarta (o "await using" faz o descarte).
// Motivo: no Blazor, a mesma aba pode fazer duas coisas ao mesmo tempo (a fila e o resumo do cabeçalho),
// e um DbContext não pode ser usado por duas operações ao mesmo tempo.
public sealed class RepositorioChamadosEf(IDbContextFactory<ChamadosDbContext> fabrica) : IChamadoRepositorio
{
    public async Task<Chamado?> ObterAsync(Guid id, CancellationToken cancellationToken = default)
    {
        await using var db = await fabrica.CreateDbContextAsync(cancellationToken);

        // AsNoTracking: é só leitura, então o EF não precisa guardar uma cópia para saber o que mudou.
        // O histórico vem junto automaticamente, porque é uma entidade "owned" (faz parte do chamado).
        return await db.Chamados.AsNoTracking().FirstOrDefaultAsync(c => c.Id == id, cancellationToken);
    }

    public async Task AdicionarAsync(Chamado chamado, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(chamado);
        await using var db = await fabrica.CreateDbContextAsync(cancellationToken);

        db.Chamados.Add(chamado);
        // Grava: um INSERT em cada tabela (chamado e histórico), dentro de uma transação.
        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task<Chamado> AlterarAsync(Guid id, Action<Chamado> alteracao, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(alteracao);
        await using var db = await fabrica.CreateDbContextAsync(cancellationToken);

        // Aqui SEM AsNoTracking: o EF guarda os valores lidos para, no SaveChanges, gravar só o que mudou.
        var chamado = await db.Chamados.FirstOrDefaultAsync(c => c.Id == id, cancellationToken)
            ?? throw new ChamadoNaoEncontradoException(id);

        var versaoLida = chamado.Versao;
        alteracao(chamado);

        try
        {
            // Gera "UPDATE ... WHERE Id = @id AND Versao = @versaoLida" e o INSERT do histórico novo,
            // na mesma transação: ou grava tudo, ou não grava nada.
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            // Nenhuma linha passou no WHERE: alguém gravou depois da nossa leitura (ou apagou o chamado).
            // Descobre a versão atual para montar uma mensagem de erro clara.
            var versaoAtual = await db.Chamados.AsNoTracking()
                .Where(c => c.Id == id)
                .Select(c => (int?)c.Versao)
                .FirstOrDefaultAsync(cancellationToken);

            throw versaoAtual is { } atual
                ? new ConcorrenciaException(id, versaoLida, atual)
                : new ChamadoNaoEncontradoException(id);
        }

        return chamado;
    }

    public async Task<int> ContarAsync(FiltroChamados filtro, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(filtro);
        await using var db = await fabrica.CreateDbContextAsync(cancellationToken);

        // Vira "SELECT COUNT(*) ... WHERE ...": o banco conta, sem trazer os chamados.
        return await Filtrar(db.Chamados, filtro).CountAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<ResumoChamado>> ListarAsync(
        FiltroChamados filtro, int pular = 0, int? pegar = null, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(filtro);
        await using var db = await fabrica.CreateDbContextAsync(cancellationToken);

        var consulta = Ordenar(Filtrar(db.Chamados.AsNoTracking(), filtro), filtro.Ordem);
        if (pular > 0)
        {
            consulta = consulta.Skip(pular);
        }

        if (pegar is { } quantidade)
        {
            // Skip e Take viram OFFSET e LIMIT no SQL: o banco devolve só a página pedida.
            consulta = consulta.Take(quantidade);
        }

        // Select (projeção): o SQL traz só as colunas do resumo, sem descrição nem histórico.
        return await consulta
            .Select(c => new ResumoChamado(c.Id, c.Titulo, c.Status, c.Prioridade, c.Responsavel, c.CriadoEm, c.Versao))
            .ToListAsync(cancellationToken);
    }

    public async Task<EstatisticasChamados> ObterEstatisticasAsync(CancellationToken cancellationToken = default)
    {
        await using var db = await fabrica.CreateDbContextAsync(cancellationToken);

        // GroupBy vira GROUP BY no SQL: o banco devolve só as contagens, não os chamados.
        var contagemStatus = await db.Chamados
            .GroupBy(c => c.Status)
            .Select(g => new { Status = g.Key, Total = g.Count() })
            .ToListAsync(cancellationToken);

        var porStatus = Enum.GetValues<StatusChamado>().ToDictionary(
            status => status,
            status => contagemStatus.FirstOrDefault(x => x.Status == status)?.Total ?? 0);

        var porPrioridade = await db.Chamados
            .GroupBy(c => c.Prioridade)
            .Select(g => new { Prioridade = g.Key, Total = g.Count() })
            .ToDictionaryAsync(x => x.Prioridade, x => x.Total, cancellationToken);

        // O SQLite não sabe subtrair essas datas no SQL. Então trazemos só as duas colunas e calculamos em C#.
        var datas = await db.Chamados
            .Where(c => c.Status == StatusChamado.Resolvido)
            .Select(c => new { c.CriadoEm, c.EncerradoEm })
            .ToListAsync(cancellationToken);

        TimeSpan? tempoMedio = datas.Count == 0
            ? null
            : TimeSpan.FromTicks((long)datas.Average(d => (d.EncerradoEm!.Value - d.CriadoEm).Ticks));

        return new EstatisticasChamados(porStatus.Values.Sum(), porStatus, porPrioridade, tempoMedio);
    }

    private static IQueryable<Chamado> Filtrar(IQueryable<Chamado> chamados, FiltroChamados filtro)
    {
        // Cada Where vira uma condição no WHERE do SQL. Nada é filtrado na memória.
        if (filtro.Status is { } status)
        {
            chamados = chamados.Where(c => c.Status == status);
        }

        if (filtro.PrioridadeMinima is { } minima)
        {
            chamados = chamados.Where(c => c.Prioridade >= minima);
        }

        if (!string.IsNullOrWhiteSpace(filtro.Texto))
        {
            // LIKE com parâmetro: o texto digitado nunca é colado direto no SQL (isso evita SQL Injection).
            // Se o usuário digitar % ou _, eles são "escapados" para valerem como texto comum.
            var padrao = "%" + EscaparLike(filtro.Texto.Trim()) + "%";
            chamados = chamados.Where(c => EF.Functions.Like(c.Titulo, padrao, "\\")
                || (c.Descricao != null && EF.Functions.Like(c.Descricao, padrao, "\\")));
        }

        return chamados;
    }

    private static IQueryable<Chamado> Ordenar(IQueryable<Chamado> chamados, OrdemChamados ordem) => ordem switch
    {
        OrdemChamados.MaisRecentes => chamados.OrderByDescending(c => c.CriadoEm),
        OrdemChamados.MaisAntigos => chamados.OrderBy(c => c.CriadoEm),
        OrdemChamados.Titulo => chamados.OrderBy(c => c.Titulo),
        _ => chamados.OrderByDescending(c => c.Prioridade).ThenBy(c => c.CriadoEm)
    };

    private static string EscaparLike(string texto)
        => texto.Replace("\\", "\\\\").Replace("%", "\\%").Replace("_", "\\_");
}
