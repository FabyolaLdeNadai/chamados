using Chamados.Infra;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace Chamados.Infra.Tests;

// Banco SQLite de verdade, mas na memória: ele existe enquanto a conexão estiver aberta.
// Cada teste cria o seu banco, aplica as migrations e descarta no final.
// Assim os testes são rápidos e um não interfere no outro.
//
// Implementa IDbContextFactory, a mesma interface que o RepositorioChamadosEf recebe na aplicação.
internal sealed class BancoEmMemoria : IDbContextFactory<ChamadosDbContext>, IAsyncDisposable
{
    // ":memory:" = banco na memória, sem arquivo. Some quando a conexão fecha.
    private readonly SqliteConnection _conexao = new("Data Source=:memory:");
    private readonly DbContextOptions<ChamadosDbContext> _opcoes;

    private BancoEmMemoria()
    {
        // A conexão fica aberta o teste inteiro. Se fechasse, o banco sumiria no meio do teste.
        _conexao.Open();
        _opcoes = new DbContextOptionsBuilder<ChamadosDbContext>().UseSqlite(_conexao).Options;
    }

    // Cria o banco e as tabelas, usando as mesmas migrations da aplicação.
    public static async Task<BancoEmMemoria> CriarAsync()
    {
        var banco = new BancoEmMemoria();
        await using var db = banco.CreateDbContext();
        await db.Database.MigrateAsync();
        return banco;
    }

    public ChamadosDbContext CreateDbContext() => new(_opcoes);

    // Fecha a conexão e, com isso, o banco é apagado.
    public ValueTask DisposeAsync() => _conexao.DisposeAsync();
}
