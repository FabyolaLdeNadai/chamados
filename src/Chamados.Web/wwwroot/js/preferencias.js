// Funções que o C# chama para guardar dados no navegador (localStorage).
// Só o que tem "export" pode ser chamado de fora.
// Não guarde senha ou token aqui: qualquer script da página consegue ler o localStorage.

// Devolve o valor salvo, ou null se não tiver nada.
export function ler(chave) {
  try {
    return localStorage.getItem(chave);
  } catch {
    // Em aba anônima o navegador pode bloquear o acesso. Nesse caso, seguimos sem o valor.
    return null;
  }
}

// Salva o valor. Se o navegador bloquear, o sistema continua funcionando, só não lembra.
export function gravar(chave, valor) {
  try {
    localStorage.setItem(chave, valor);
  } catch {
  }
}
