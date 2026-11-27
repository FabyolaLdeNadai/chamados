# Chamados

Sistema de chamados (pedidos de manutenção e suporte) feito em .NET 10, durante o curso de desenvolvimento web com .NET do professor Luciano.

Dá para abrir um chamado, acompanhar o atendimento e encerrar, tanto por páginas web quanto por uma API.
Os dados ficam guardados num banco SQLite (arquivo `chamados.db`), então nada se perde ao reiniciar.

## Como rodar

Precisa do .NET SDK 10 instalado (a versão exata está no `global.json`).

```bash
dotnet build
dotnet run --project src/Chamados.Web
```

Depois abra `http://localhost:5249`.

Na primeira execução, o banco `src/Chamados.Web/chamados.db` é criado sozinho (pelas migrations) e recebe 12 chamados de exemplo.
O arquivo do banco não vai para o Git: cada máquina cria o seu. Para começar do zero, é só apagar o arquivo.

Para testar como a tela lida com erros, rode com o perfil que faz a listagem falhar de vez em quando:

```bash
dotnet run --project src/Chamados.Web --launch-profile http-falha
```

## Como testar

```bash
dotnet test
```

São 51 testes automáticos:

- 43 das regras do domínio (repositório em memória);
- 8 de integração com o banco (SQLite em memória, com as mesmas migrations da aplicação).

## Banco de dados e migrations

Toda mudança na estrutura do banco vira uma migration (pasta `src/Chamados.Infra/Migrations`).
Para criar uma nova, instale a ferramenta uma vez e rode o comando na raiz do projeto:

```bash
dotnet tool install --global dotnet-ef --version 10.0.15
dotnet ef migrations add NomeDaMudanca --project src/Chamados.Infra --startup-project src/Chamados.Web
```

Em desenvolvimento, as migrations pendentes são aplicadas sozinhas quando a aplicação inicia.

## Como o projeto está organizado

| Projeto | O que tem | Depende de |
| --- | --- | --- |
| `src/Chamados.Domain` | O chamado, as regras (o que pode e o que não pode) e o serviço com os casos de uso | nada |
| `src/Chamados.Infra` | O banco de dados: DbContext, mapeamento, repositório com EF Core e migrations | Domain |
| `src/Chamados.Web` | As telas (Razor Pages e Blazor), a API e a configuração | Domain e Infra |
| `tests/Chamados.Domain.Tests` | Testes das regras do domínio (xUnit) | Domain |
| `tests/Chamados.Infra.Tests` | Testes do repositório com banco (xUnit + SQLite em memória) | Infra |

O Domain não depende de nenhum outro projeto (nem do EF Core). Assim as regras não mudam quando a tela ou o banco de dados mudam.

## Telas

| Endereço | O que faz |
| --- | --- |
| `/` | Painel com o total de chamados por status |
| `/Chamados` | Lista com filtros, ordenação e páginas |
| `/Chamados/Novo` | Formulário para abrir um chamado |
| `/Chamados/Detalhes/{id}` | Dados do chamado, histórico e botões para iniciar, resolver ou cancelar |
| `/Chamados/Editar/{id}` | Edição, com aviso se outra pessoa alterou o chamado antes |
| `/atendimento` | Fila interativa em Blazor (detalhes abaixo) |
| `/indicadores` | Totais e tempo médio, lidos pela API (como outro aplicativo leria) |
| `/modos` | Exemplo de componente estático e interativo lado a lado |

### Fila de atendimento (`/atendimento`)

Tudo funciona sem recarregar a página:

- **Abertos**, separados em blocos por criticidade (Crítica, Alta, Média e Baixa)
- **Em atendimento**, todos juntos
- **Concluídos** (resolvidos e cancelados), só para consulta e começando fechado
- Cada seção pode ser escondida clicando no título
- Busca por texto e filtro por criticidade
- Abrir e editar chamados num formulário dentro da própria fila
- O último responsável digitado fica salvo no navegador e aparece como sugestão
- O resumo do cabeçalho ("7 abertos · 2 em atendimento") se atualiza sozinho
- Funciona só com o teclado (Tab, Enter e Esc) e no celular

## API

| Endereço | O que faz |
| --- | --- |
| `GET /api/chamados` | Lista, com filtros `status`, `prioridadeMinima`, `texto` e `ordem` |
| `GET /api/chamados/{id}` | Um chamado, com o histórico (404 se não existir) |
| `GET /api/chamados/estatisticas` | Totais por status e tempo médio de resolução |
| `POST /api/chamados` | Abre um chamado (dados inválidos: 400 com os erros por campo) |
| `PUT /api/chamados/{id}` | Edita (se a versão estiver desatualizada, responde 409) |
| `POST /api/chamados/{id}/atendimento` | Inicia o atendimento |
| `POST /api/chamados/{id}/resolucao` | Resolve |
| `POST /api/chamados/{id}/cancelamento` | Cancela |

Os erros da API voltam no formato Problem Details (JSON com título, status e detalhe): 400, 404 ou 409.

O arquivo `src/Chamados.Web/Chamados.Web.http` tem exemplos prontos de cada chamada.
Em desenvolvimento, a documentação da API (OpenAPI) fica em `/openapi/v1.json`.

## O que cada módulo acrescentou

1. **Estrutura:** solução com os projetos Domain, Web e Testes.
2. **Domínio:** ciclo de vida do chamado (aberto → em atendimento → resolvido ou cancelado), serviço assíncrono e injeção de dependência.
3. **Razor Pages:** painel, lista, detalhes e formulário com validação. A API passou para `/api`.
4. **Razor Pages a fundo:** edição com controle de concorrência, lista com páginas, Tag Helper, View Component e páginas de erro.
5. **Blazor:** fila de atendimento interativa, componentes que conversam entre si (parâmetros e EventCallback).
6. **Formulários e estado:** formulário Blazor com validação, validação personalizada, estado compartilhado entre componentes, JavaScript chamado pelo C#, tratamento de falhas e acessibilidade.
7. **Banco de dados e API:** SQLite com Entity Framework Core, duas migrations, consultas que viram SQL (filtro, ordenação e páginas no banco), concorrência conferida pelo banco, API com DTO, validação automática e documentação OpenAPI, página que consome a API e testes de integração.

## Decisões

- **.NET 10:** é versão de suporte longo (LTS), com suporte até novembro de 2028.
- **Repositório como interface (`IChamadoRepositorio`):** o serviço não sabe onde os dados ficam. A aplicação usa o banco (`RepositorioChamadosEf`) e os testes do domínio usam a memória (`RepositorioChamadosEmMemoria`), sem mudar o serviço.
- **Banco num projeto separado (Infra):** o EF Core fica só na Infra. O mapeamento é feito por código (Fluent API), sem atributos do EF dentro do domínio.
- **O banco faz o trabalho pesado:** filtro, ordenação, páginas e contagens viram `WHERE`, `ORDER BY`, `LIMIT` e `GROUP BY` no SQL. A lista traz só as colunas que a tela usa.
- **Um DbContext por operação:** o repositório cria e descarta o contexto em cada método, porque no Blazor a mesma aba pode fazer duas consultas ao mesmo tempo.
- **Texto da busca sempre como parâmetro:** nunca é colado no SQL (proteção contra SQL Injection), e `%` e `_` digitados valem como texto.
- **Relógio injetado (`TimeProvider`):** em vez de pegar a hora direto, o serviço recebe um relógio. Nos testes usamos um relógio fixo, para as datas serem previsíveis.
- **Validação em dois lugares:** a tela avisa na hora (mais rápido para o usuário) e o domínio confere de novo (é ele que garante a regra).
- **Controle de concorrência por versão:** cada alteração aumenta a versão do chamado. Se duas pessoas editam ao mesmo tempo, a segunda recebe um aviso em vez de apagar a mudança da primeira. Além do serviço, o próprio banco confere a versão no `UPDATE ... WHERE "Versao" = ...`.
- **A API devolve DTOs, não a entidade:** o formato do JSON fica estável mesmo que a classe `Chamado` mude.
- **Razor Pages e Blazor juntos:** os formulários de cadastro ficam em Razor Pages; a fila, que muda o tempo todo, fica em Blazor. Os dois usam o mesmo serviço e o mesmo CSS.
- **Interatividade só onde precisa:** só a fila e o resumo do cabeçalho mantêm conexão aberta com o servidor. O resto das páginas é estático.
- **Componente pede, página executa:** o cartão do chamado não chama o serviço. Ele avisa a página, e a página faz a ação e trata os erros.
- **Erros não derrubam a tela:** erros previstos viram um aviso com "Tentar de novo"; erros inesperados na fila ficam presos num `ErrorBoundary`, e o resto da página continua funcionando.
- **Nada sensível no navegador:** o `localStorage` guarda só o nome do último responsável. Senha ou token nunca ficariam lá, porque qualquer script da página consegue ler.
