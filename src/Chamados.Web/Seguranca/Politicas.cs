using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;

namespace Chamados.Web.Seguranca;

// Todas as regras de acesso do sistema ficam neste arquivo.
// Páginas, componentes e endpoints só citam a política pelo nome (ex.: Politicas.Atender).
// Quem decide o que cada política exige é este arquivo. Para mudar uma regra, muda só aqui.
public static class Politicas
{
    // Nomes das políticas.
    public const string Atender = "Atender";
    public const string VerIndicadores = "VerIndicadores";
    public const string Api = "Api";

    // O papel (role) e a claim que as políticas usam.
    public const string PapelAtendente = "Atendente";
    public const string ClaimCargo = "cargo";
    public const string CargoCoordenacao = "Coordenacao";

    // Formas de login que a API aceita: o cookie do navegador e o token (para outros programas, como o app do Módulo 10).
    public static readonly string[] EsquemasDaApi = [IdentityConstants.ApplicationScheme, IdentityConstants.BearerScheme];

    public static AuthorizationBuilder AddPoliticasChamados(this IServiceCollection services)
        => services.AddAuthorizationBuilder()
            // Política padrão (fallback): vale para tudo que não declarou regra própria.
            // Resultado: TUDO exige login. Uma página nova, esquecida, já nasce protegida.
            // O que for público precisa dizer isso de propósito, com [AllowAnonymous].
            .SetFallbackPolicy(new AuthorizationPolicyBuilder()
                .RequireAuthenticatedUser()
                .Build())
            // Por papel: só quem está no papel Atendente.
            .AddPolicy(Atender, politica => politica.RequireRole(PapelAtendente))
            // Por claim: só quem tem a informação "cargo = Coordenacao".
            .AddPolicy(VerIndicadores, politica => politica.RequireClaim(ClaimCargo, CargoCoordenacao))
            // A API aceita cookie ou token. Sem nenhum dos dois, responde 401 (em vez de mandar para a tela de login).
            .AddPolicy(Api, politica => politica
                .AddAuthenticationSchemes(EsquemasDaApi)
                .RequireAuthenticatedUser());
}
