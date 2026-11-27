using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text.Json.Serialization;
using Chamados.Domain;
using Chamados.Infra;
using Chamados.Web;
using Chamados.Web.Api;
using Chamados.Web.Components;
using Chamados.Web.Configuracao;
using Chamados.Web.Estado;
using Microsoft.Extensions.Options;

var builder = WebApplication.CreateBuilder(args);

// ============ 1. Serviços: tudo que a aplicação vai usar ============

// Lê a seção "Simulacao" do appsettings e confere os valores logo na inicialização.
// Se algum valor estiver fora da faixa, a aplicação nem sobe.
builder.Services.AddOptions<SimulacaoOptions>()
    .BindConfiguration(SimulacaoOptions.Secao)
    .ValidateDataAnnotations()
    .ValidateOnStart();

// Relógio do sistema. Fica como serviço para os testes poderem usar um relógio falso.
builder.Services.AddSingleton(TimeProvider.System);

// Banco de dados: EF Core com SQLite.
// O endereço do banco (string de conexão) vem do appsettings.json, nunca escrito direto no código.
// Em produção, ele viria de uma variável de ambiente ou de um cofre de segredos.
var stringDeConexao = builder.Configuration.GetConnectionString("Chamados")
    ?? throw new InvalidOperationException("Configure ConnectionStrings:Chamados.");
builder.Services.AddPersistenciaChamados(stringDeConexao);

// O repositório que o resto da aplicação usa é o do banco.
// Se a simulação estiver ligada (atraso ou falhas, só em desenvolvimento),
// ele é "embrulhado" pelo RepositorioSimulado, que acrescenta isso por fora.
builder.Services.AddSingleton<IChamadoRepositorio>(sp =>
{
    IChamadoRepositorio repositorio = sp.GetRequiredService<RepositorioChamadosEf>();

    var simulacao = sp.GetRequiredService<IOptions<SimulacaoOptions>>().Value;
    return simulacao.LatenciaMs > 0 || simulacao.FalhaNaListagemACada > 0
        ? new RepositorioSimulado(repositorio, sp.GetRequiredService<TimeProvider>(), simulacao)
        : repositorio;
});

// Regras de negócio. Scoped = uma instância por requisição (ou por aba, no Blazor).
builder.Services.AddScoped<ChamadoServico>();

// Totais da fila compartilhados entre os componentes Blazor da mesma aba.
builder.Services.AddScoped<EstadoFila>();

// Razor Pages, com as mensagens de erro de conversão em português.
// Esses erros acontecem antes das validações normais (ex.: "abc" num campo de número).
builder.Services.AddRazorPages()
    .AddMvcOptions(options =>
    {
        var mensagens = options.ModelBindingMessageProvider;
        mensagens.SetAttemptedValueIsInvalidAccessor((valor, campo) => $"O valor '{valor}' não é válido para {campo}.");
        mensagens.SetValueIsInvalidAccessor(valor => $"O valor '{valor}' não é válido.");
        mensagens.SetValueMustNotBeNullAccessor(_ => "Preencha este campo.");
    });

// Erros da API no formato padrão Problem Details (JSON com título, status e detalhe).
builder.Services.AddProblemDetails();

// Blazor: componentes que rodam no servidor e conversam com o navegador por uma conexão aberta.
builder.Services.AddRazorComponents()
    .AddInteractiveServerComponents();

// Na API, os enums vão como texto ("Alta") em vez de número (3).
builder.Services.ConfigureHttpJsonOptions(options =>
    options.SerializerOptions.Converters.Add(new JsonStringEnumConverter()));

// API: valida sozinha os dados recebidos (pelos atributos [Required], [StringLength]...)
// e gera a documentação da API em /openapi/v1.json.
builder.Services.AddValidation();
builder.Services.AddOpenApi();

// Cliente para a própria API, usado pela página /indicadores.
// O endereço da API vem da configuração (Api:UrlBase).
builder.Services.AddHttpClient<ChamadosApiCliente>(cliente =>
    cliente.BaseAddress = new Uri(builder.Configuration["Api:UrlBase"]
        ?? throw new InvalidOperationException("Configure Api:UrlBase.")));

var app = builder.Build();

// Em desenvolvimento: cria ou atualiza o banco (aplica as migrations) e,
// se ele estiver vazio, coloca alguns chamados de exemplo.
// Em produção, as migrations seriam aplicadas por um script revisado, não ao iniciar a aplicação.
if (app.Environment.IsDevelopment())
{
    await app.Services.AplicarMigrationsAsync();
    await SementeDados.PopularAsync(app.Services);
}

// ============ 2. Pipeline: por onde cada requisição passa, nesta ordem ============

// Mede quanto tempo cada requisição levou e registra no log.
// Registra só método, caminho e status. Nada da query string nem do corpo, que podem ter dados pessoais.
app.Use(async (contexto, proximo) =>
{
    var inicio = Stopwatch.GetTimestamp();
    await proximo(contexto);
    app.Logger.LogInformation("{Metodo} {Caminho} respondeu {Status} em {Duracao:F1} ms",
        contexto.Request.Method, contexto.Request.Path, contexto.Response.StatusCode,
        Stopwatch.GetElapsedTime(inicio).TotalMilliseconds);
});

// Fora do desenvolvimento: página de erro genérica (sem detalhes técnicos) e HSTS (força HTTPS).
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Erro");
    app.UseHsts();
}

// Erros como 404 e 400 mostram a página /Erro/{código} do site.
// Só fora de /api: a API continua respondendo em JSON.
app.UseWhen(
    contexto => !contexto.Request.Path.StartsWithSegments("/api"),
    ramo => ramo.UseStatusCodePagesWithReExecute("/Erro/{0}"));

// Datas e números em português, também nas páginas Blazor.
app.UseRequestLocalization("pt-BR");

app.UseHttpsRedirection();
app.UseRouting();

// Confere o token de segurança dos formulários (proteção contra envio forjado).
// Precisa vir depois do UseRouting.
app.UseAntiforgery();

// ============ 3. Endpoints: quem responde a cada endereço ============

// Arquivos do wwwroot (CSS, JS) e páginas Razor.
app.MapStaticAssets();
app.MapRazorPages().WithStaticAssets();

// API em /api/chamados.
app.MapApiChamados();

// Páginas Blazor: todo componente com @page, a partir do App.razor.
app.MapRazorComponents<App>()
    .AddInteractiveServerRenderMode();

app.MapGet("/api/status", () => Enum.GetNames<StatusChamado>());

// Só em desenvolvimento:
// - a documentação da API (publicar isso em produção tem que ser uma decisão consciente);
// - as informações do ambiente (mostrar a versão do .NET ajudaria um atacante a procurar falhas conhecidas).
if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();

    app.MapGet("/api/ambiente", (IHostEnvironment env) => new
    {
        env.EnvironmentName,
        Runtime = RuntimeInformation.FrameworkDescription
    });
}

app.Run();
