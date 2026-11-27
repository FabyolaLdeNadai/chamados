using Chamados.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Chamados.Infra.Configuracoes;

// Diz ao EF Core como o Chamado vira tabela: nome, chave, tamanho das colunas, índices...
// Isso fica aqui na Infra (e não no Chamado) para o domínio continuar sem saber que existe banco.
// Esse jeito de configurar por código se chama Fluent API.
public sealed class ChamadoConfiguracao : IEntityTypeConfiguration<Chamado>
{
    public void Configure(EntityTypeBuilder<Chamado> builder)
    {
        builder.ToTable("Chamados");
        builder.HasKey(c => c.Id);

        // O Id é criado no próprio Chamado (Guid.NewGuid()), não pelo banco.
        builder.Property(c => c.Id).ValueGeneratedNever();

        // Usa os mesmos limites do domínio. NOCASE: compara e ordena sem diferenciar maiúscula de minúscula.
        builder.Property(c => c.Titulo)
            .HasMaxLength(Chamado.TamanhoMaximoTitulo)
            .IsRequired()
            .UseCollation("NOCASE");

        builder.Property(c => c.Descricao).HasMaxLength(Chamado.TamanhoMaximoDescricao);

        // Propriedades sem "set" não viram coluna sozinhas: é preciso pedir.
        builder.Property(c => c.CriadoEm);
        builder.Property(c => c.Responsavel).HasMaxLength(120);
        builder.Property(c => c.Solucao).HasMaxLength(Chamado.TamanhoMaximoDescricao);

        // Status guardado como texto ("EmAtendimento") para ficar fácil de ler no banco.
        builder.Property(c => c.Status).HasConversion<string>().HasMaxLength(20);

        // Prioridade continua número, para o filtro "prioridade mínima" poder usar >=.
        builder.Property(c => c.Prioridade);

        // Controle de concorrência: todo UPDATE vai levar "WHERE Versao = <versão lida>".
        // Se outra pessoa gravou antes, nenhuma linha é alterada e o EF avisa com um erro.
        builder.Property(c => c.Versao).IsConcurrencyToken();

        // Índice deixa a busca por status mais rápida (usada na lista e na fila).
        builder.HasIndex(c => c.Status);
        // Índice de prioridade: deixa mais rápido o filtro "prioridade mínima".
        // Foi criado depois, numa segunda migration (IndicePrioridade): o banco evolui por migrations.
        builder.HasIndex(c => c.Prioridade);

        // Propriedades calculadas (não guardadas) ficam de fora do banco.
        builder.Ignore(c => c.EstaEncerrado);
        builder.Ignore(c => c.TempoAteEncerramento);

        // O histórico faz parte do chamado: fica numa tabela própria, ligada pelo ChamadoId,
        // e é sempre lido e gravado junto com o chamado. No EF isso se chama entidade "owned".
        builder.OwnsMany(c => c.Historico, historico =>
        {
            historico.ToTable("HistoricoChamados");
            historico.WithOwner().HasForeignKey("ChamadoId");
            historico.Property<int>("Id");
            historico.HasKey("Id");
            historico.Property(r => r.De).HasConversion<string>().HasMaxLength(20);
            historico.Property(r => r.Para).HasConversion<string>().HasMaxLength(20);
            historico.Property(r => r.Observacao).HasMaxLength(Chamado.TamanhoMaximoDescricao);
        });

        // O EF grava direto na lista privada _historico, porque a propriedade pública é só para leitura.
        builder.Navigation(c => c.Historico).UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}
