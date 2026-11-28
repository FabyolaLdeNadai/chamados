using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text.Json.Serialization;
using Chamados.Domain;
using Chamados.Infra;
using Chamados.Web;
using Chamados.Web.Api;
using Chamados.Web.Components;
using Chamados.Web.Configuracao;
using Chamados.Web.Diagnostico;
using Chamados.Web.Estado;
using Chamados.Web.Seguranca;
using Microsoft.AspNetCore.Identity;
using Microsoft.Data.Sqlite;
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

// O arquivo do banco é criptografado (AES-256, SQLite3 Multiple Ciphers).
// A chave vem da configuração (Segredos do Usuário em desenvolvimento; cofre ou variável de ambiente em produção).
// Sem a chave, a aplicação não sobe: nunca existe um banco "sem querer" sem criptografia.
var chaveDoBanco = builder.Configuration["Banco:Chave"];
if (string.IsNullOrWhiteSpace(chaveDoBanco))
{
    throw new InvalidOperationException(
        "Defina a chave de criptografia do banco nos Segredos do Usuário: chave Banco:Chave. " +
        "Pela CLI: dotnet user-secrets set \"Banco:Chave\" \"<chave>\" --project src/Chamados.Web");
}

// SqliteConnectionStringBuilder monta o texto da conexão com segurança (sem colar texto à mão).
// A propriedade Password vira a chave que abre o arquivo criptografado.
var conexaoCriptografada = new SqliteConnectionStringBuilder(stringDeConexao) { Password = chaveDoBanco }.ToString();
builder.Services.AddPersistenciaChamados(conexaoCriptografada);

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

// ============ Segurança: login e regras de acesso ============

// ASP.NET Core Identity: usuários, senhas (só o hash), papéis e claims,
// guardados pelo EF Core nas tabelas AspNet... do mesmo banco. Também liga o login por cookie.
builder.Services.AddIdentity<IdentityUser, IdentityRole>(opcoes =>
    {
        opcoes.Password.RequiredLength = 10;                          // senha com pelo menos 10 caracteres
        opcoes.Lockout.MaxFailedAccessAttempts = 5;                   // 5 erros seguidos...
        opcoes.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(5); // ...bloqueiam a conta por 5 minutos
        opcoes.User.RequireUniqueEmail = true;
    })
    .AddEntityFrameworkStores<ChamadosDbContext>()
    .AddDefaultTokenProviders();

// Cookie de login do navegador.
builder.Services.ConfigureApplicationCookie(opcoes =>
{
    opcoes.Cookie.Name = EncaminharCookieHandler.NomeDoCookie;
    opcoes.Cookie.HttpOnly = true;                      // o JavaScript da página não consegue ler o cookie
    opcoes.Cookie.SameSite = SameSiteMode.Lax;          // o cookie não vai junto em POST vindo de outro site (CSRF)
    opcoes.LoginPath = "/Conta/Entrar";                 // sem login: vai para cá
    opcoes.LogoutPath = "/Conta/Sair";
    opcoes.AccessDeniedPath = "/Conta/AcessoNegado";    // logado, mas sem permissão: vai para cá
    opcoes.ExpireTimeSpan = TimeSpan.FromHours(8);      // um turno de trabalho
    opcoes.SlidingExpiration = true;                    // enquanto a pessoa usa, o prazo vai sendo renovado
});

// Token para programas que não são navegador (o arquivo .http hoje, o app de celular no Módulo 10).
// Vale 1 hora e é protegido pela Data Protection do ASP.NET Core, como o cookie.
builder.Services.AddAuthentication()
    .AddBearerToken(IdentityConstants.BearerScheme, opcoes => opcoes.BearerTokenExpiration = TimeSpan.FromHours(1));

// Regras de acesso (Seguranca/Politicas.cs). A política padrão faz tudo exigir login.
builder.Services.AddPoliticasChamados();

// Blazor: o usuário logado chega aos componentes (AuthorizeView, [Authorize]) automaticamente.
builder.Services.AddCascadingAuthenticationState();

// Razor Pages, com as mensagens de erro de conversão em português.
// Esses erros acontecem antes das validações normais (ex.: "abc" num campo de número).
builder.Services.AddRazorPages(opcoes =>
    {
        // Exceções à regra "tudo exige login": as páginas de conta (login) e a página de erro são abertas.
        opcoes.Conventions.AllowAnonymousToFolder("/Conta");
        opcoes.Conventions.AllowAnonymousToPage("/Erro");
        // A página Editar inteira só para atendentes.
        opcoes.Conventions.AuthorizePage("/Chamados/Editar", Politicas.Atender);
    })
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
// Como agora a API exige login, o EncaminharCookieHandler leva junto o cookie do usuário.
builder.Services.AddHttpContextAccessor();
builder.Services.AddTransient<EncaminharCookieHandler>();
builder.Services.AddHttpClient<ChamadosApiCliente>(cliente =>
        cliente.BaseAddress = new Uri(builder.Configuration["Api:UrlBase"]
            ?? throw new InvalidOperationException("Configure Api:UrlBase.")))
    .AddHttpMessageHandler<EncaminharCookieHandler>();

var app = builder.Build();

// Em desenvolvimento: cria ou atualiza o banco (aplica as migrations),
// coloca os chamados de exemplo (se o banco estiver vazio) e cria os usuários de exemplo.
// Em produção, as migrations seriam aplicadas por um script revisado, não ao iniciar a aplicação.
if (app.Environment.IsDevelopment())
{
    await app.Services.AplicarMigrationsAsync();
    await SementeDados.PopularAsync(app.Services);
    await SementeUsuarios.PopularAsync(app.Services, app.Configuration);
}

// ============ 2. Pipeline: por onde cada requisição passa, nesta ordem ============

// Mede quanto tempo cada requisição levou e registra no log.
// Registra só método, caminho e status. Nada da query string nem do corpo, que podem ter dados pessoais.
app.Use(async (contexto, proximo) =>
{
    var inicio = Stopwatch.GetTimestamp();
    await proximo(contexto);
    // Valores simples nos argumentos (regra CA1873): o método gerado confere o nível antes de formatar.
    var duracao = Stopwatch.GetElapsedTime(inicio);
    Registro.RequisicaoConcluida(app.Logger, contexto.Request.Method, contexto.Request.Path.Value ?? "/",
        contexto.Response.StatusCode, duracao.TotalMilliseconds);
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

// Quem é o usuário (cookie ou token) e o que ele pode fazer.
// Vem depois do UseRouting porque a autorização precisa saber qual endpoint foi escolhido e quais regras ele tem.
app.UseAuthentication();
app.UseAuthorization();

// Confere o token de segurança dos formulários (proteção contra envio forjado).
// Precisa vir depois do UseRouting.
app.UseAntiforgery();

// ============ 3. Endpoints: quem responde a cada endereço ============

// Arquivos do wwwroot (CSS, JS) e páginas Razor.
// Os arquivos estáticos são públicos: senão a própria tela de login apareceria sem estilo.
app.MapStaticAssets().AllowAnonymous();
app.MapRazorPages().WithStaticAssets();

// API em /api/chamados.
app.MapApiChamados();

// Páginas Blazor: todo componente com @page, a partir do App.razor.
app.MapRazorComponents<App>()
    .AddInteractiveServerRenderMode();

app.MapGet("/api/status", () => Enum.GetNames<StatusChamado>())
    .RequireAuthorization(Politicas.Api);

// Só em desenvolvimento:
// - a documentação da API (publicar isso em produção tem que ser uma decisão consciente);
// - as informações do ambiente (mostrar a versão do .NET ajudaria um atacante a procurar falhas conhecidas).
if (app.Environment.IsDevelopment())
{
    app.MapOpenApi().RequireAuthorization(Politicas.Api);

    app.MapGet("/api/ambiente", (IHostEnvironment env) => new
    {
        env.EnvironmentName,
        Runtime = RuntimeInformation.FrameworkDescription
    }).RequireAuthorization(Politicas.Api);
}

app.Run();
