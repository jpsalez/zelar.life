# Zelar AI

Assistente de IA para o cuidado de idosos. Back-end C# (ASP.NET Core + EF Core), front-end React (Vite + TypeScript), IA com Claude via SDK oficial C#.

- Descrição do sistema: `docs/descricao-do-sistema.html` (gera o PDF em `docs/`)
- Telas, permissões e decisões: `docs/planejamento-telas.md`

## Como trabalhamos

- O usuário é desenvolvedor e conduz. Planejar e combinar antes; só escrever código quando ele pedir.
- O front-end é vibecodado pelo usuário: seguir as telas e decisões do planejamento, sem inventar funcionalidades.
- Toda mudança de código é revisada pelo agente `code-quality` antes de ser entregue.

## Paleta (vale para todas as telas)

Paleta W1: neutros quentes (70 a 90%: linho `--linen` #F7F4EF de fundo, `--white` #FDFBF8 de cartão, `--rule` #E6E0D8, `--field-border` #CFC6BC), azul-mirtilo (`--ink` #2F3A55: menu lateral, botão principal, títulos; `--blue` #44506F: item ativo e foco) e argila só para a linha "Agora" da Escala (`--clay`, `--clay-text`) e pequenos toques (`--peach` #EDBFAB: botão "Fiz", sinal de feito, luz da logo). Texto de apoio `--ink-soft` #5A5E70 e `--gray` #6C6F7B. Vermelho só para emergência; verde (`--done`) e âmbar (`--warning`) só para estados. Contraste de texto mínimo 4,5:1.

Cada cor tem um papel só (a referência visual são as imagens em `prototipos/telas/` e o arquivo "New File 3" do Penpot):
- **Linho** é o fundo das telas, folhas e diálogos; **cartão** (#FDFBF8) é de campos, cartões e menus flutuantes; **rosado** (#F1E7E3) é de respostas rápidas, trilho do seletor, linha selecionada, rosto com iniciais e avisos informativos.
- **Azul-escuro** é botão principal, cartão "Agora", seleção (aba, dia) e turno em andamento.
- **Botões:** só a ação principal tem fundo (cantos de 14 px). No celular, as secundárias são só texto em peso 600, sem borda nem sublinhado, com 44 px de toque e alinhadas à margem direita em linhas e cabeçalhos. No computador (1000 px ou mais) toda ação tem contorno de botão, porque texto solto parece link: classes `.button-secondary` e `.text-action` (`global.css`). Fechar e ligar são só ícone. Emergência é ícone e texto vermelhos, sem caixa.
- **Pêssego** é o botão "Fiz" (texto azul-escuro) e o sinal do que acabou de ser feito.
- Blocos de um mesmo assunto ficam em cartões (`.card`: borda de 1 px, raio de 20 px).
- **Computador:** a tela usa a largura e a altura da janela. Telas de lista (Avisos, Plano, Reposição, Relatório, Família, Tarefas e Passagem) usam `Workspace.module.css`: lista à esquerda e o item aberto à direita, numa superfície só, com rolagem própria. Abas ficam na linha do título. Tarefas, Avisos e Passagem seguem a mesma lógica: à esquerda uma lista só, em partes com nome (`.group`), e à direita o que está aberto, com as ações e o formulário ali mesmo, sem gaveta nem diálogo. Tarefas: Atrasadas, Agora, Mais tarde, Se precisar e Feitas; sem escolha, abre o que é para agora. Avisos: Para resolver e, embaixo, os dias anteriores. Passagem: um documento de ordem fixa (recado, como foi o dia, pendências, mudanças, próximos), assunto à esquerda e texto à direita. Botão diz o que faz ou a tela que abre ("Abrir Tarefas", "Novo turno"), e a mesma ação não aparece duas vezes na tela. A Ficha preenche de 2 a 3 colunas. Conferir em 1000, 1440 e 1920 px.
- Escala no estilo do Google Agenda: visões Dia, Semana e Mês, grade de horas com rolagem própria; a Semana abre em hoje. Clicar abre "Quem fica?": num vago marca ele todo, num espaço livre marca 1 hora, e arrastar com o mouse marca outro período; o que o clique vai marcar aparece antes, sob o mouse. O que já passou fica apagado e explica que passou. Horário vago é branco translúcido com contorno tracejado na grade e cartão branco com contorno azul-escuro na lista; turno coberto é rosado médio (#EBD9D2).
- Topo: paciente (toque troca) à esquerda e Emergência à direita. Barra do celular: Assistente, Tarefas, Escala, Avisos e Mais; "Mais" abre o menu animado atrás da tela, que o usuário quer manter. O Assistente é a tela inicial, com cara de ChatGPT: saudação no centro, campo grande, sugestões e resposta em texto corrido, sem balão. O campo dele também fica acima da barra em Tarefas, Escala e Avisos.
- Confirmação: edição simples só mostra o valor novo; dose e tarefa mudam no próprio cartão, com "Desfazer"; mudança que avisa alguém mostra um aviso curto. Tela própria só para turno encerrado, convite pronto, relatório pronto e emergência enviada. Só afirmar o que aconteceu de verdade.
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
