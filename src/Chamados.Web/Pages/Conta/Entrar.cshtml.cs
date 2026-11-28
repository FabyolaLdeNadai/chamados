using System.ComponentModel.DataAnnotations;
using Chamados.Web.Diagnostico;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace Chamados.Web.Pages.Conta;

/// <summary>
/// Login com o ASP.NET Core Identity.
/// A senha digitada é comparada com o hash guardado no banco (a senha em si nunca é guardada).
/// Depois de 5 erros seguidos, a conta fica bloqueada por 5 minutos (configurado no Program.cs).
/// </summary>
[AllowAnonymous]
public sealed class EntrarModel(SignInManager<IdentityUser> entrada, UserManager<IdentityUser> usuarios,
    ILogger<EntrarModel> logger) : PageModel
{
    [BindProperty]
    public EntradaInput Entrada { get; set; } = new();

    /// <summary>Página que a pessoa tentou abrir antes de ser mandada para o login.</summary>
    [BindProperty(SupportsGet = true)]
    public string? ReturnUrl { get; set; }

    public void OnGet()
    {
    }

    public async Task<IActionResult> OnPostAsync()
    {
        if (!ModelState.IsValid)
        {
            return Page();
        }

        // lockoutOnFailure: true faz cada erro contar para o bloqueio da conta.
        var resultado = await entrada.PasswordSignInAsync(
            Entrada.Email, Entrada.Senha, isPersistent: false, lockoutOnFailure: true);

        // No log vai o Id do usuário, nunca o e-mail digitado (dado pessoal).
        var usuarioId = (await usuarios.FindByEmailAsync(Entrada.Email))?.Id ?? "desconhecido";

        if (resultado.Succeeded)
        {
            Registro.LoginAceito(logger, usuarioId);

            // Só aceita endereços deste próprio site. Sem essa verificação, um link com
            // ?ReturnUrl=https://site-falso levaria a pessoa, já logada, para fora
            // (falha conhecida como "redirecionamento aberto").
            return LocalRedirect(Url.IsLocalUrl(ReturnUrl) ? ReturnUrl! : "/");
        }

        if (resultado.IsLockedOut)
        {
            Registro.ContaBloqueada(logger, usuarioId);
            ModelState.AddModelError(string.Empty,
                "Conta bloqueada temporariamente por tentativas seguidas. Tente de novo em alguns minutos.");
            return Page();
        }

        Registro.LoginRecusado(logger, usuarioId);

        // A mesma mensagem para e-mail que não existe e para senha errada.
        // Assim a tela não revela quais e-mails têm conta no sistema.
        ModelState.AddModelError(string.Empty, "E-mail ou senha incorretos.");
        return Page();
    }

    /// <summary>Dados digitados no formulário de login.</summary>
    public sealed class EntradaInput
    {
        [Required(ErrorMessage = "Informe o e-mail.")]
        [EmailAddress(ErrorMessage = "Informe um e-mail válido.")]
        [Display(Name = "E-mail")]
        public string Email { get; set; } = string.Empty;

        [Required(ErrorMessage = "Informe a senha.")]
        [DataType(DataType.Password)]
        public string Senha { get; set; } = string.Empty;
    }
}
