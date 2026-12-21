# Zelar AI

Assistente de IA para o cuidado de idosos. Back-end C# (ASP.NET Core + EF Core), front-end React (Vite + TypeScript), IA com Claude via SDK oficial C#.

- Descrição do sistema: `docs/descricao-do-sistema.html` (gera o PDF em `docs/`)
- Telas, permissões e decisões: `docs/planejamento-telas.md`

## Como trabalhamos

- O usuário é desenvolvedor e conduz. Planejar e combinar antes; só escrever código quando ele pedir.
- O front-end é vibecodado pelo usuário: seguir as telas e decisões do planejamento, sem inventar funcionalidades.
- Toda mudança de código é revisada pelo agente `code-quality` antes de ser entregue.

## Paleta (vale para todas as telas)

Fundo branco, com as cores nesta proporção aproximada: **30% preto** (`--ink` #1D1D1F: painéis, menu lateral, botões principais, títulos), **20% cinza** (`--gray` #AAAAAA, `--mist` #F5F5F7, `--ink-soft` #6E6E73: textos de apoio, bordas, superfícies) e **10% azul** (`--blue` #007AFF: só destaques, como foco, microfone, números e item ativo). Vermelho só para emergência; verde e âmbar só para estados (feito, atrasado).

## Regras de código (valem para todo código do projeto)

**Enxuto acima de tudo**
- Escrever o menor código que resolve o problema de forma clara. Nada de abstrações, camadas ou configurações "para o futuro".
- Sem código morto, código comentado, `console.log` esquecido ou imports sem uso.
- Reutilizar o que já existe antes de criar algo novo. Não duplicar lógica.
- Nova dependência só quando poupa código de verdade, e combinando antes.

**Limpo e legível**
- Nomes claros e completos, sem abreviações obscuras. Identificadores em inglês; textos da interface em português (pt-BR).
- Funções e componentes pequenos, com uma responsabilidade só.
- Preferir retorno antecipado a `if` aninhado; evitar mais de 2 ou 3 níveis de aninhamento.
- Comentário só para explicar o *porquê* de algo não óbvio, nunca o *quê*.

**Bem indentado e formatado**
- TypeScript, TSX, CSS e JSON: 2 espaços. C#: 4 espaços. Sem tabs, sem espaços no fim da linha, arquivo terminando com nova linha.
- Rodar o formatador e o linter antes de entregar. Front: `npm run format` e `npm run lint` (Biome para formatar, oxlint para lint). Back: `dotnet format`. O `.editorconfig` da raiz define a indentação.

**Por linguagem**
- TypeScript em modo `strict`, sem `any`. Tipar as fronteiras (props, respostas da API).
- React: um componente por arquivo, estado mínimo, derivar em vez de duplicar estado.
- C#: `nullable` habilitado, `async`/`await` de ponta a ponta, `record` para DTOs.

**Antes de concluir qualquer tarefa:** reler o diff e cortar o que sobrou.
