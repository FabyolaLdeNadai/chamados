using Microsoft.AspNetCore.Identity;

namespace Chamados.Web.Seguranca;

// A página /indicadores chama a própria API de dentro do servidor (não do navegador).
// Essa chamada não leva o cookie de login sozinha, e a API responderia 401.
// Este handler é um "intermediário" do HttpClient: antes de enviar, copia o cookie de login
// da requisição atual para a chamada à API.
//
// Funciona em páginas estáticas, que têm uma requisição HTTP em andamento.
// Em componentes interativos (Blazor com conexão aberta) não há requisição; lá o certo é chamar o serviço direto.
public sealed class EncaminharCookieHandler(IHttpContextAccessor acessor) : DelegatingHandler
{
    // Nome do cookie de login (configurado no Program.cs).
    public const string NomeDoCookie = "Chamados.Auth";

    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        if (acessor.HttpContext?.Request.Cookies[NomeDoCookie] is { } valor)
        {
            // Copia só o cookie de login, e só para o endereço da própria API (Api:UrlBase).
            request.Headers.Add("Cookie", $"{NomeDoCookie}={valor}");
        }

        return base.SendAsync(request, cancellationToken);
    }
}
