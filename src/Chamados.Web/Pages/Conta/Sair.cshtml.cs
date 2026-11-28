using System.Security.Claims;
using Chamados.Web.Diagnostico;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace Chamados.Web.Pages.Conta;

/// <summary>
/// O logout só acontece por POST, e o formulário leva um token antifalsificação.
/// Por isso um link ou uma imagem em outro site não consegue deslogar ninguém (proteção contra CSRF).
/// </summary>
public sealed class SairModel(SignInManager<IdentityUser> entrada, ILogger<SairModel> logger) : PageModel
{
    public void OnGet()
    {
    }

    public async Task<IActionResult> OnPostAsync()
    {
        var usuarioId = User.FindFirstValue(ClaimTypes.NameIdentifier) ?? "desconhecido";

        // Apaga o cookie de autenticação deste navegador.
        await entrada.SignOutAsync();
        Registro.Logout(logger, usuarioId);
        return RedirectToPage("/Conta/Entrar");
    }
}
