// Modo claro e escuro do sistema.
// A escolha fica salva no localStorage. Sem escolha salva, segue o tema do sistema operacional.
// O tema é aplicado como atributo no <html>: <html data-tema="escuro">. O CSS usa esse atributo.
(function () {
    const CHAVE = "chamados.tema";

    function lerSalvo() {
        try { return localStorage.getItem(CHAVE); } catch { return null; }
    }

    function salvar(valor) {
        // Se o navegador bloquear (aba anônima), o tema funciona, só não fica lembrado.
        try { localStorage.setItem(CHAVE, valor); } catch { }
    }

    const sistemaEscuro = window.matchMedia("(prefers-color-scheme: dark)").matches;
    let tema = lerSalvo() ?? (sistemaEscuro ? "escuro" : "claro");
    const raiz = document.documentElement;

    function aplicar() {
        if (raiz.dataset.tema !== tema) {
            raiz.dataset.tema = tema;
        }
    }

    aplicar();

    // Ao navegar, o Blazor pode atualizar os atributos do <html>.
    // O observador percebe a mudança e aplica o tema de novo.
    new MutationObserver(aplicar).observe(raiz, { attributes: true, attributeFilter: ["data-tema"] });

    // O clique é ouvido no documento inteiro (delegação de evento).
    // Assim funciona mesmo quando o Blazor redesenha o cabeçalho e o botão é recriado.
    document.addEventListener("click", function (evento) {
        if (!evento.target.closest("#alternar-tema")) {
            return;
        }
        tema = tema === "escuro" ? "claro" : "escuro";
        salvar(tema);
        aplicar();
    });
})();
