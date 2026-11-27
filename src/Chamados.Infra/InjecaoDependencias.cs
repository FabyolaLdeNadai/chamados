using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Chamados.Infra;

// Métodos de extensão para o Program.cs registrar o banco com uma linha só.
public static class InjecaoDependencias
{
    // Registra o EF Core com SQLite e o repositório.
    // A fábrica de DbContext cria um contexto novo para cada operação.
    // O repositório não guarda nada entre uma chamada e outra, então pode ser Singleton (um só para a aplicação).
    public static IServiceCollection AddPersistenciaChamados(this IServiceCollection services, string stringDeConexao)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(stringDeConexao);

        services.AddDbContextFactory<ChamadosDbContext>(opcoes => opcoes.UseSqlite(stringDeConexao));
        services.AddSingleton<RepositorioChamadosEf>();
        return services;
    }

    // Cria o banco (se não existir) e aplica as migrations que ainda não foram aplicadas.
    // O Program.cs chama isso ao iniciar, só em desenvolvimento.
    public static async Task AplicarMigrationsAsync(this IServiceProvider services, CancellationToken cancellationToken = default)
    {
        var fabrica = services.GetRequiredService<IDbContextFactory<ChamadosDbContext>>();
        await using var db = await fabrica.CreateDbContextAsync(cancellationToken);
        await db.Database.MigrateAsync(cancellationToken);
    }
}
