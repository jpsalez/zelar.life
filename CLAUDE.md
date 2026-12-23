# Zelar AI

Assistente de IA para o cuidado de idosos. Back-end C# (ASP.NET Core + EF Core), front-end React (Vite + TypeScript), IA com Claude via SDK oficial C#.

- Descrição do sistema: `docs/descricao-do-sistema.html` (gera o PDF em `docs/`)
- Telas, permissões e decisões: `docs/planejamento-telas.md`

## Como trabalhamos

- O usuário é desenvolvedor e conduz. Planejar e combinar antes; só escrever código quando ele pedir.
- O front-end é vibecodado pelo usuário: seguir as telas e decisões do planejamento, sem inventar funcionalidades.
- Toda mudança de código é revisada pelo agente `code-quality` antes de ser entregue.

## Paleta (vale para todas as telas)

Paleta W1: neutros quentes (70 a 90%: linho `--linen` #F7F4EF de fundo, `--white` #FDFBF8 de cartão, `--rule` #E6E0D8, `--field-border` #CFC6BC), azul-mirtilo (`--ink` #2F3A55: menu lateral, botão principal, títulos; `--blue` #44506F: item ativo e foco) e argila só para o "Agora" (`--clay`, `--clay-text`) e pequenos toques (`--peach` #EDBFAB: botão "Fiz", luz da logo). Texto de apoio `--ink-soft` #5A5E70 e `--gray` #6C6F7B. Vermelho só para emergência; verde (`--done`) e âmbar (`--warning`) só para estados. Contraste de texto mínimo 4,5:1.

Cada cor tem um papel só (a referência visual é a página "Design system" do Penpot, quadro "Regras de uso"):
- **Linho** é o fundo das telas, folhas e diálogos; **cartão** (#FDFBF8) é de campos, cartões e menus flutuantes; **rosado** (#F1E7E3) é de painel de contexto, chips, trilho do seletor, botões de ícone e avisos informativos.
- **Azul-escuro** é botão principal, seleção (chip, aba, dia) e turno em andamento. Botão secundário é contorno azul-escuro de 2px; terciário é texto sublinhado.
- **Argila** é só o "Agora"; **pêssego** é só o botão "Fiz" (texto azul-escuro). Microfone e foco usam o mirtilo.
- Horário vago na Escala é cartão branco com contorno azul-escuro; turno coberto é rosado médio (#EBD9D2).
- Topo do celular: só o nome do paciente; menu e emergência ficam na hotbar. Folhas fecham com botão de ícone rosado.
- Estado nunca depende só da cor: sempre ícone e texto.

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
