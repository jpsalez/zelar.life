# 00 — Fundação (vale para todas as telas)

> O que cada tela tem e faz está em `docs/planejamento-telas.md`. As specs desta pasta dizem como construir. Paleta e regras de código: `CLAUDE.md`.

## Intenção

Quem usa é familiar ou cuidador de idoso, muitas vezes leigo, no celular, com uma mão ocupada e às vezes com pressa. A tela é boa quando a pessoa entende o que fazer em 5 segundos e termina a tarefa principal com um ou dois toques. O mesmo vale no tablet e no computador: nenhum tamanho de tela é versão de segunda linha.

## Usabilidade

- **Uma ação principal por tela**, sempre visível, no alcance do polegar no celular (parte de baixo).
- **Alvos de toque** com no mínimo `var(--touch)` (52px) nas ações principais e 44px nas demais; 8px entre alvos vizinhos.
- **Texto:** base de 17px; nada abaixo de 14px. Texto de apoio usa `--ink-soft`, nunca `--gray` sobre branco.
- **Linguagem do dia a dia:** "remédio", "atrasado", "Sem ninguém agora". Sem termo técnico e sem sigla.
- **Ícone sempre com texto**, menos na navegação já conhecida (com `aria-label`).
- **Desfazer em vez de confirmar** nas ações simples do dia; confirmação só no que é difícil de reverter (plano, escala, acessos, exclusão).
- **Nada depende de hover.** O que aparece no hover também aparece no toque e no foco.
- **Teclado e leitor de tela:** HTML semântico, ordem de foco natural, foco visível, estado nunca só por cor (cor + ícone + texto).
- **Estado vazio** é uma frase e, se couber, uma ação. Sem ilustração e sem caixa tracejada.

## Tamanhos de tela

Mobile first: o CSS base é o do celular e as larguras maiores só acrescentam. Os pontos de quebra já usados no projeto continuam os únicos:

| Faixa | Largura | Estrutura |
|---|---|---|
| Celular | 320–599px | Uma coluna, largura toda. Menu inferior. Detalhe e formulário abrem em painel que sobe do rodapé. |
| Tablet | 600–959px | Uma coluna centralizada com no máximo 40rem. Menu inferior. Painel vira diálogo centralizado. |
| Computador | 960px ou mais | Menu lateral. Onde a tela tem lista e detalhe, duas colunas (lista à esquerda, detalhe fixo à direita); onde não tem, coluna de leitura com no máximo 44rem. |
| Telas largas | 1440px ou mais | O conteúdo não estica: área útil com no máximo 72rem, centralizada. |

Regras:

- Entre os pontos de quebra o layout é fluido: `clamp()`, `minmax()`, `min()` e grades `auto-fit`, não larguras fixas.
- Nenhuma rolagem horizontal da página em 320px. Texto longo quebra; nomes longos cortam com reticências só onde há o nome completo em outro lugar.
- Altura com `100dvh`, não `100vh`. Respeitar `env(safe-area-inset-*)` no topo e no rodapé.
- Campos com fonte de 16px ou mais, para o iPhone não dar zoom.
- Com o teclado virtual aberto, o campo em foco e o botão de enviar continuam visíveis.
- Celular deitado e janela baixa (até 480px de altura): nada essencial fica preso atrás de barra fixa.
- Conferir cada tela em 320, 375, 768, 1024, 1440 e 1920px de largura.

## Peças compartilhadas

Criadas pela primeira tela que precisar, em `frontend/src/components/`, e reutilizadas pelas seguintes. Antes de criar outra, veja se uma destas resolve.

| Peça | O que é |
|---|---|
| `Sheet` | Painel de detalhe ou formulário sobre `<dialog>`: sobe do rodapé no celular, diálogo centralizado a partir de 600px. Fecha com Esc, toque fora e botão; devolve o foco a quem abriu. |
| `PageHeader` | Título da tela e, à direita, a ação da tela. |
| `Segmented` | Alternância de 2 a 5 opções (filtros, Semana/Mês, abas curtas). Rola na horizontal se não couber. |
| `DayNavigator` | "‹ Hoje, qua 17 dez ›", com setas e volta para hoje. |
| `ChoiceGroup` | Botões grandes de escolha única ([Dada] [Não dada] [Recusou]); é um grupo de rádio. |
| `StatusMessage` | Carregando, erro com "Tentar de novo" e vazio, num formato só. |

`TextField`, `PasswordField`, `FormError` e as classes `.button` e `.link` já existem.

## Dados

- As telas falam com o servidor só por `frontend/src/api/`, um arquivo por assunto (`plan.ts`, `records.ts`, `schedule.ts`, `inbox.ts`...). Hoje é simulado, em memória.
- Toda função é `async` e tem a assinatura que a API real terá: na integração só o corpo muda.
- Os dados simulados são um conjunto só e coerente: as Tarefas saem do Plano, o Diário sai dos registros, a Caixa de entrada reflete a Escala. O que se registra numa tela aparece nas outras durante a sessão.
- Pacientes de exemplo: Dona Maria (Carla é responsável) e Seu José (Carla é cuidadora), para ver os papéis.
- Permissão vem do papel no paciente (`patient.role`) e de estar ou não em turno. O estado do turno hoje é local do `ShiftControl`: a primeira tela que precisar dele o sobe para o contexto do `AppLayout`.

## Como uma tela fica pronta

1. Faz o que a spec e a seção do planejamento dizem, sem funcionalidade a mais.
2. Trata vazio, carregando, erro e sem permissão.
3. Passa em `npm run format:check`, `npm run lint` e `npm run build`.
4. Foi vista rodando nas seis larguras, sem rolagem horizontal, sem conteúdo cortado e sem salto ao carregar.
5. Dá para usar só com o teclado; o foco é visível e volta ao lugar ao fechar painéis.
6. Segue a paleta: vermelho só em emergência, verde e âmbar só em estados, azul só em destaque.
