using System.Security.Claims;
using Microsoft.AspNetCore.Identity;

namespace Chamados.Web.Seguranca;

// Cria os usuários de exemplo, só em desenvolvimento.
// A senha NÃO está aqui: vem da configuração, na chave Semente:SenhaInicial
// (Segredos do Usuário no seu computador; nos testes, uma senha gerada na hora).
public static class SementeUsuarios
{
    public const string ChaveSenha = "Semente:SenhaInicial";

    // Os três usuários e o que cada um tem.
    public static readonly (string Email, string? Papel, string? Cargo)[] Usuarios =
    [
        ("ana@chamados.local", Politicas.PapelAtendente, null),        // papel Atendente: atende chamados
        ("bruno@chamados.local", null, null),                           // nada: só abre e acompanha
        ("carla@chamados.local", null, Politicas.CargoCoordenacao),    // claim cargo: vê os indicadores
        ("admin@chamados.local", Politicas.PapelAtendente, Politicas.CargoCoordenacao), // papel e cargo juntos: acesso a tudo
    ];

    public static async Task PopularAsync(IServiceProvider services, IConfiguration configuracao)
    {
        var senha = configuracao[ChaveSenha];
        if (string.IsNullOrWhiteSpace(senha))
        {
            // Sem a senha, a aplicação nem sobe, e a mensagem explica como resolver.
            // Nunca usar uma senha "padrão" escrita no código no lugar.
            throw new InvalidOperationException(
                $"Defina a senha dos usuários de exemplo nos Segredos do Usuário: chave {ChaveSenha}. " +
                $"Pela CLI: dotnet user-secrets set \"{ChaveSenha}\" \"<senha>\" --project src/Chamados.Web");
        }

        // UserManager e RoleManager são Scoped. Aqui não tem requisição, então criamos um escopo.
        await using var escopo = services.CreateAsyncScope();
        var usuarios = escopo.ServiceProvider.GetRequiredService<UserManager<IdentityUser>>();
        var papeis = escopo.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>();

        if (!await papeis.RoleExistsAsync(Politicas.PapelAtendente))
        {
            Garantir(await papeis.CreateAsync(new IdentityRole(Politicas.PapelAtendente)));
        }

        foreach (var (email, papel, cargo) in Usuarios)
        {
            // Se o usuário já existe (banco de uma execução anterior), pula.
            if (await usuarios.FindByEmailAsync(email) is not null)
            {
                continue;
            }

            var usuario = new IdentityUser { UserName = email, Email = email, EmailConfirmed = true };

            // CreateAsync guarda só o hash da senha (PBKDF2 com sal), nunca a senha em si.
            Garantir(await usuarios.CreateAsync(usuario, senha));

            if (papel is not null)
            {
                Garantir(await usuarios.AddToRoleAsync(usuario, papel));
            }

            if (cargo is not null)
            {
                Garantir(await usuarios.AddClaimAsync(usuario, new Claim(Politicas.ClaimCargo, cargo)));
            }
        }
    }

    // Se algo deu errado (ex.: a senha não atende às regras), para tudo com uma mensagem clara.
    private static void Garantir(IdentityResult resultado)
    {
        if (!resultado.Succeeded)
        {
            throw new InvalidOperationException(
                "Não foi possível criar os usuários de exemplo: " +
                string.Join(" ", resultado.Errors.Select(e => e.Description)));
        }
    }
}
