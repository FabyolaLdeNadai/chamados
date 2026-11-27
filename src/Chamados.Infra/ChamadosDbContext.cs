using Chamados.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace Chamados.Infra;

// O DbContext representa uma "conversa" com o banco de dados.
// Ele sabe quais classes viram tabelas (DbSet), como cada uma é mapeada (OnModelCreating)
// e anota o que foi alterado até a hora de gravar (SaveChanges).
// Deve ter vida curta: cria, usa numa operação e descarta.
public sealed class ChamadosDbContext(DbContextOptions<ChamadosDbContext> options) : DbContext(options)
{
    // A tabela de chamados. Cada Chamado vira uma linha.
    public DbSet<Chamado> Chamados => Set<Chamado>();

    // Procura neste projeto todas as classes de configuração (pasta Configuracoes) e aplica.
    protected override void OnModelCreating(ModelBuilder modelBuilder)
        => modelBuilder.ApplyConfigurationsFromAssembly(typeof(ChamadosDbContext).Assembly);

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        // O SQLite não tem um tipo próprio para data com fuso horário.
        // Sem isto, o EF guardaria as datas como texto, e o banco não conseguiria ordenar nem comparar.
        // Guardando como número, o ORDER BY por data funciona. (Perde só frações menores que 1 milissegundo.)
        configurationBuilder.Properties<DateTimeOffset>().HaveConversion<DateTimeOffsetToBinaryConverter>();
        configurationBuilder.Properties<DateTimeOffset?>().HaveConversion<DateTimeOffsetToBinaryConverter>();
    }
}
