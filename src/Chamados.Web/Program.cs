using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text.Json.Serialization;
using Chamados.Domain;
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

// Repositório: onde os chamados ficam guardados (por enquanto, na memória).
// Singleton = uma instância só para a aplicação inteira, senão cada requisição teria uma lista vazia.
builder.Services.AddSingleton<IChamadoRepositorio>(sp =>
{
    var simulacao = sp.GetRequiredService<IOptions<SimulacaoOptions>>().Value;
    IChamadoRepositorio repositorio = new RepositorioChamadosEmMemoria(
        sp.GetRequiredService<TimeProvider>(),
        TimeSpan.FromMilliseconds(simulacao.LatenciaMs));

    // Se a simulação de falha estiver ligada, "embrulha" o repositório real num que falha de vez em quando.
    return simulacao.FalhaNaListagemACada > 0
        ? new RepositorioComFalhaSimulada(repositorio, simulacao.FalhaNaListagemACada)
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

var app = builder.Build();

// Em desenvolvimento, cria alguns chamados de exemplo para a tela não começar vazia.
if (app.Environment.IsDevelopment())
{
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

// Informações do ambiente só em desenvolvimento.
// Em produção, mostrar a versão do .NET ajudaria um atacante a procurar falhas conhecidas.
if (app.Environment.IsDevelopment())
{
    app.MapGet("/api/ambiente", (IHostEnvironment env) => new
    {
        env.EnvironmentName,
        Runtime = RuntimeInformation.FrameworkDescription
    });
}

app.Run();