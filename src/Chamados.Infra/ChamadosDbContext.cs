using Chamados.Domain;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace Chamados.Infra;

// O DbContext representa uma "conversa" com o banco de dados.
// Ele sabe quais classes viram tabelas (DbSet), como cada uma é mapeada (OnModelCreating)
// e anota o que foi alterado até a hora de gravar (SaveChanges).
// Deve ter vida curta: cria, usa numa operação e descarta.
//
// Herda de IdentityDbContext (e não mais de DbContext): isso acrescenta as tabelas do Identity,
// como AspNetUsers (usuários e hash da senha), AspNetRoles (papéis),
// AspNetUserRoles (quem tem qual papel) e AspNetUserClaims (claims, como o cargo).
public sealed class ChamadosDbContext(DbContextOptions<ChamadosDbContext> options) : IdentityDbContext<IdentityUser>(options)
{
    // A tabela de chamados. Cada Chamado vira uma linha.
    public DbSet<Chamado> Chamados => Set<Chamado>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        // PRIMEIRO o mapeamento do Identity. Sem esta linha, as tabelas de usuários ficam sem chave
        // e aparece o erro "The entity type 'IdentityPasskeyData' requires a primary key".
        base.OnModelCreating(builder);

        // Depois, as nossas configurações (pasta Configuracoes).
        builder.ApplyConfigurationsFromAssembly(typeof(ChamadosDbContext).Assembly);
    }

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        // O SQLite não tem um tipo próprio para data com fuso horário.
        // Sem isto, o EF guardaria as datas como texto, e o banco não conseguiria ordenar nem comparar.
        // Guardando como número, o ORDER BY por data funciona. (Perde só frações menores que 1 milissegundo.)
        configurationBuilder.Properties<DateTimeOffset>().HaveConversion<DateTimeOffsetToBinaryConverter>();
        configurationBuilder.Properties<DateTimeOffset?>().HaveConversion<DateTimeOffsetToBinaryConverter>();
    }
}
