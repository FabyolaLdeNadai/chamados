using System.ComponentModel.DataAnnotations;

namespace Chamados.Web.Configuracao;

// Valores da seção "Simulacao" do appsettings.json, lidos como um objeto C#.
// Os atributos [Range] são conferidos quando a aplicação inicia (ValidateOnStart no Program.cs).
// Assim, um valor errado impede a aplicação de subir, em vez de causar um erro estranho depois.
public sealed class SimulacaoOptions
{
    // Nome da seção no appsettings.json.
    public const string Secao = "Simulacao";

    // Atraso de propósito na listagem, em milissegundos. Serve para ver o "carregando" na tela.
    [Range(0, 10_000, ErrorMessage = "Simulacao:LatenciaMs deve ficar entre {1} e {2}.")]
    public int LatenciaMs { get; set; }

    // Faz a listagem falhar a cada N vezes (0 = nunca). Serve para testar o tratamento de erro.
    [Range(0, 100, ErrorMessage = "Simulacao:FalhaNaListagemACada deve ficar entre {1} e {2}.")]
    public int FalhaNaListagemACada { get; set; }
}