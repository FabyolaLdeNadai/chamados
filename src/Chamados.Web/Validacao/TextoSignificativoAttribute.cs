using System.ComponentModel.DataAnnotations;
using System.Globalization;

namespace Chamados.Web.Validacao;

// Validação própria: exige um número mínimo de letras no texto.
// Recusa títulos como "!!!!!!" ou "123456", que têm o tamanho certo mas não dizem nada.
//
// Uso: [TextoSignificativo] exige 3 letras; [TextoSignificativo(5)] exige 5.
//
// Texto vazio passa nesta regra de propósito. Quem obriga a preencher é o [Required].
// Assim cada atributo cuida de uma regra só e a mesma mensagem não aparece duas vezes.
[AttributeUsage(AttributeTargets.Property | AttributeTargets.Field | AttributeTargets.Parameter)]
public sealed class TextoSignificativoAttribute(int minimoDeLetras = 3)
    : ValidationAttribute("{0} precisa ter pelo menos {1} letras.")
{
    public int MinimoDeLetras { get; } = minimoDeLetras;

    // Retorna true se o valor é válido.
    public override bool IsValid(object? value)
    {
        if (value is not string texto || string.IsNullOrWhiteSpace(texto))
        {
            return true;
        }

        // char.IsLetter também conta letras com acento: "Água" tem 4 letras.
        return texto.Count(char.IsLetter) >= MinimoDeLetras;
    }

    // Monta a mensagem de erro: {0} vira o nome do campo e {1} vira o mínimo de letras.
    // Exemplo: "Título precisa ter pelo menos 3 letras."
    public override string FormatErrorMessage(string name)
        => string.Format(CultureInfo.CurrentCulture, ErrorMessageString, name, MinimoDeLetras);
}