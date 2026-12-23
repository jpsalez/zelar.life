# 00 — Fundação (vale para todas as telas)

> O que cada tela tem e faz está em `docs/planejamento-telas.md`. As specs desta pasta dizem como construir. Paleta e regras de código: `CLAUDE.md`.
>
> **23/12/2026:** `docs/contrato-de-regras.md` (versão 1) prevalece sobre esta pasta e o planejamento. Nas cores, vale a paleta W1 do `CLAUDE.md`, também onde o protótipo for diferente.

## Intenção

Fonte da verdade visual: `prototipos/a/index.html` (direção A, escolhida em 20/12/2026; capturas em `prototipos/a/capturas/`). Em caso de dúvida, vale o protótipo.

Quem usa é familiar ou cuidador de idoso, muitas vezes leigo, no celular, com uma mão ocupada e às vezes com pressa. A tela é boa quando a pessoa entende o que fazer em 5 segundos e termina a tarefa principal com um ou dois toques. No computador a tela é sofisticada e simples de manusear: calma, muito respiro, poucos elementos, acabamento de produto premium. Nenhum tamanho de tela é versão de segunda linha.

## Usabilidade

- **Uma ação principal por tela**, sempre visível, no alcance do polegar no celular (parte de baixo).
- **Alvos de toque** com no mínimo `var(--touch)` (52px) nas ações principais e 44px nas demais; 8px entre alvos vizinhos.
- **Texto:** base de 17px; nada abaixo de 12px, e só em rótulos de caixa alta (corpo e apoio: 15px ou mais). Texto de apoio usa `--ink-soft`, nunca `--gray` sobre branco.
- **Linguagem do dia a dia:** "remédio", "atrasado", "Sem ninguém agora". Sem termo técnico e sem sigla.
- **Ícone sempre com texto**, menos na navegação já conhecida (com `aria-label`).
- **Desfazer em vez de confirmar** nas ações simples do dia (exclusão lógica, com prazo conferido no servidor); confirmação só no que é difícil de reverter (plano, escala, acessos, exclusão).
- **Nada depende de hover.** O que aparece no hover também aparece no toque e no foco.
- **Teclado e leitor de tela:** HTML semântico, ordem de foco natural, foco visível, estado nunca só por cor (cor + ícone + texto).
- **Estado vazio** é uma frase e, se couber, uma ação. Sem ilustração e sem caixa tracejada.

## Casca e tamanhos de tela

Mobile first: o CSS base é o do celular. Pontos de quebra, os únicos: **600**, **1000** e **1280px**.

| Faixa | Largura | Estrutura |
|---|---|---|
| Celular | até 599px | Uma coluna, margem de 1.25rem. Casca móvel (abaixo). Cartão azul-escuro "próxima tarefa" fixo acima da hotbar. Detalhe em folha de baixo. |
| Tablet | 600–999px | Igual ao celular, com tudo em coluna de 40rem centralizada (margem `max(1.5rem, (100% - 40rem) / 2)`); folha de baixo com 32rem. |
| Computador | 1000–1279px | Três zonas em grade: menu só de ícones **4.5rem** \| centro \| contexto **20rem**. |
| Computador largo | 1280px ou mais | Menu com texto **16rem** \| centro \| contexto **22rem**. |

Zonas do computador (tela de `100dvh`, o centro rola sozinho):

- **Menu (azul-mirtilo `--ink`):** logotipo "Zelar." (luz em pêssego), itens de 3rem de altura com ícone de 1.5rem e texto claro, item ativo em `--blue`, contagem clara (na faixa estreita vira um ponto), usuário e turno no pé.
- **Zona central (linho `--linen`):** cabeçalho da tela (título 2.5rem, data, ação), conteúdo em coluna de **no máximo 44rem**, centralizada, padding lateral `clamp(2rem, 4vw, 4rem)`.
- **Contexto do paciente (rosado #F1E7E3):** nome e idade, quem cuida agora, alertas do dia e, no pé, o cartão azul-escuro da próxima tarefa. Padding 2.5rem 1.5rem (2.5rem 2rem a partir de 1280px). No celular o contexto vira o topo (só o nome; alertas do dia logo abaixo) e a próxima tarefa vira o cartão fixo acima da hotbar.

### Casca móvel (menos de 1000px)

- **Topo:** só o nome do paciente. Sem seletor de paciente, sem "Iniciar turno" e sem botão de menu. Em "Escolher paciente" o topo não aparece.
- **Hotbar** (barra fixa de baixo): Tarefas, Assistente, **Menu** (no meio), Escala e **Emergência**.
- **Menu:** a tela se desloca e mostra o menu azul-mirtilo atrás dela, com "Trocar paciente" no topo.
- **Turno:** começa em "Escolher paciente" (`/pacientes`, spec 09), com "Vou cuidar agora".

As demais specs seguem esta casca e não a repetem. No computador, o seletor de paciente e o turno ficam na barra de cima.

Regras:

- Entre os pontos de quebra o layout é fluido; nenhuma rolagem horizontal em 320px. Altura com `100dvh`; respeitar `env(safe-area-inset-bottom)`.
- Campos com 16px ou mais. Alvos: 3.25rem (`--touch`) na ação principal, 2.75rem nos demais (círculos, abas, setas).
- Conferir cada tela em 320, 375, 768, 1024, 1440 e 1920px.

## Linguagem visual

- **Fonte:** Manrope 400, 500, 600 e 700; números tabulares em todo o app; `-webkit-font-smoothing: antialiased`.
- **Escala tipográfica:**

| Uso | Tamanho | Peso | Letter-spacing | Entrelinha |
|---|---|---|---|---|
| Título da tela (só computador) | 2.5rem | 600 | -0.04em | 1.05 |
| Título de detalhe (gaveta/folha) | 1.75rem | 600 | -0.035em | 1.1 |
| Nome do paciente (contexto) | 1.75rem (1.25rem no celular) | 600 | -0.035em (-0.02em) | 1.2 |
| Título da próxima tarefa (computador) | 1.5rem | 600 | -0.03em | 1.15 |
| Resumo do dia | 1.375rem | 500 | -0.02em | 1.35 |
| Título da próxima tarefa (celular) | 1.125rem | 600 | -0.01em | 1.5 |
| Corpo, linha de item | 1.0625rem (17px) | 600 no título, 400 no apoio | 0 | 1.5 (apoio 1.35) |
| Apoio | 1rem, 0.9375rem | 400 a 500 | 0 | 1.35 |
| Rótulo de seção | 0.8125rem (0.75rem no cartão do celular) | 600 | 0.06em, caixa alta | 1.5 |

- **Espaçamento:** passos de 0.25, 0.5, 0.75, 1, 1.25, 1.5, 2 e 2.5rem. Margem lateral do centro: 1.25rem no celular. Linha de item com altura mínima de 4.25rem e padding vertical de 0.75rem.
- **Raios:** 999px (botões, abas, avisos), 50% (círculos), 1.5rem (cartão e folha), 1.25rem (cartão do contexto), 1rem (bloco "se necessário"), 0.75rem (itens do menu e linhas).
- **Cor:** os papéis são os do `CLAUDE.md`. Linho (`--linen`) no fundo de telas, folhas e diálogos; cartão (#FDFBF8) em campos, cartões e menus flutuantes; rosado (#F1E7E3) em contexto, chips, trilho do seletor, botões de ícone e avisos informativos. Azul-escuro `--ink` em menu, títulos, botão principal, seleção e turno em andamento; `--blue` em item ativo, foco e microfone. Argila (`--clay`, `--clay-text`) só no "Agora"; pêssego (`--peach`) só no botão "Fiz" e na luz da logo. `--ink-soft` em apoio; `--gray` em círculos vazios e eventos; `--rule` em divisórias. Âmbar `--warning` só em atraso (no escuro: `--warning-on-ink`). Verde `--done` só no "feito". Vermelho só em emergência.
- **Movimento:** curva `cubic-bezier(0.22, 1, 0.36, 1)`; 0.15s no toque (`scale(0.97)`), 0.2 a 0.3s em cores, 0.35 a 0.4s em gaveta e folha. `prefers-reduced-motion` desliga tudo. Hover só em `@media (hover: hover)`.
- **Ícones:** traço de 1.6, 1.5rem, cantos arredondados.

## Navegação das telas novas (23/12/2026)

No celular e no tablet (menos de 1000px), depois do login ou do cadastro o app abre em "Escolher paciente" (`/pacientes`); no computador, no Assistente. Recarga e link direto ficam na própria rota.

"Ficha" (`/ficha`) e "Família e cuidadores" (`/familia`) são **duas telas, sem abas**, cada uma com o seu item de menu; "Privacidade e dados" (`/ficha/dados`) abre por um link no fim da Ficha, só para o responsável (spec 09). "Escolher paciente" (`/pacientes`) é outra tela.

Itens do menu agora: Assistente, Tarefas, Plano, Escala, Ficha e Família e cuidadores, mais "Trocar paciente". Depois do back-end entram Caixa de entrada, Passagem de turno, Relatório e Reposição (`/reposicao`). Consultas, tarefas avulsas, Mural, Documentos e "Aconteceu algo" não existem.

A caixa de saída (`/envios`, spec 15) não é item do menu: abre pelo indicador e pelo menu da conta. Quem acumula papéis vê a soma do que cada papel permite.

## Notificação push (23/12/2026)

- Os avisos funcionam sem IA e chegam na Caixa de entrada (spec 05) e como push, mesmo com o app fechado. Quem recebe e quando: seção 6 do contrato.
- Emergência e itens pendentes não podem ser silenciados.
- Tocar no push abre a tela do item. Um assunto resolvido sai sozinho; 3 ou mais iguais viram um.
- O pedido de permissão é o cartão "Ativar sons e notificações" (spec 10).
- Lembretes de dose também são agendados no próprio aparelho (app Android, spec 15).

## Sem internet e envio (23/12/2026)

Offline é promessa só do app Android; as regras completas são da spec 15. O que toda tela mostra:

- **Indicador no topo:** ícone e "Sem internet. Atualizado às 14:10. O plano pode estar desatualizado." Com internet, some.
- **Item criado no aparelho:** ícone e "aguardando envio"; depois, "enviado". Recusado pelo servidor, continua na lista com o motivo.
- **Ação que exige internet** (entrar pela primeira vez, assistente, mudar plano, escala ou acessos, relatório, convites, avisar outras pessoas): a tela diz "Precisa de internet."

## Padrões a repetir

- **Cabeçalho de tela:** título (2.5rem, só no computador), data em `--ink-soft`, à direita a ação ou o seletor de dia (setas redondas de 2.75rem). Fixo no topo da zona central. No celular o título é o do menu e o nome da tela aparece nas abas ou na barra.
- **Régua / linha do tempo:** grade `3rem | 1.5rem | 1fr | auto` (3.5rem, 1.75rem a partir de 1280px). Hora à direita em 600; trilho de 1px `--rule` com ponto de 0.75rem: vazado azul-escuro (a fazer), cheio azul-escuro (feito), âmbar (atrasado), cinza de 0.5rem (evento, sem ação), argila com linha "Agora" (agora).
- **Linha de item:** título 600, apoio 400 em `--ink-soft`; feito em cinza 500; círculo de 2.75rem à direita; a linha toda abre o detalhe (fundo rosado no hover).
- **Rótulo de seção:** caixa alta, 0.8125rem, 600, 0.06em, `--ink-soft`.
- **Cartão escuro de ação principal:** fundo `--ink`, rótulo, título, hora e botão claro em pílula "Registrar". Um por tela, no pé do contexto (computador) ou fixo embaixo (celular, raio 1.5rem, 0.75rem da borda).
- **Painel de contexto:** o do paciente, igual em todas as telas do paciente; não muda ao trocar de tela.
- **Detalhe:** gaveta lateral de 26rem à direita no computador (padding 2rem, divisória à esquerda); folha de baixo no celular (até 88dvh, raio 1.5rem no topo). Título 1.75rem, texto, campo só com linha inferior, botões em pílula empilhados. Fecha com Esc, toque fora e botão.
- **Aviso com "Desfazer":** pílula de cartão com anel `--rule`, texto 600 e botão rosado, por 8 s; diz o que foi salvo ("Banho registrado. [Desfazer]") e não cobre o cartão da próxima tarefa: no celular fica acima dele; no computador, no pé da zona central.
- **Botões:** pílula de 3.25rem; cheio azul-escuro (principal), contorno azul-escuro de 2px (secundário), texto sublinhado (terciário), claro (sobre azul-escuro).

## Telas sem protótipo

No computador: **zona central** = o conteúdo da tela, uma coluna de até 44rem com cabeçalho de tela e, abaixo, régua, lista ou formulário. **Contexto** fica sempre o do paciente; só vira outro conteúdo (resumo, filtros) se a tela for sobre o paciente e precisar de um apoio fixo. **Divida o centro** em duas colunas só quando houver lista e edição lado a lado (Plano, Família e cuidadores): a lista à esquerda e o detalhe na gaveta, não um terceiro painel. Detalhe e formulário curto abrem na gaveta; formulário longo ocupa o centro. As telas Ficha e Família e cuidadores e a conta escondem o contexto e deixam o centro com 44rem. No celular: uma coluna, casca móvel, ação principal fixa acima da hotbar, detalhe em folha.

## Processo

- Toda tela nova tem a composição de computador **e** de celular conferida contra esta fundação antes de ser mostrada ao usuário.
- Escolhas de modelo (layout, padrão novo) são mostradas ao usuário em protótipo, nunca descritas só em texto.

## Dados

- As telas falam com o servidor só por `frontend/src/api/`, um arquivo por assunto (`plan.ts`, `records.ts`, `schedule.ts`, `inbox.ts`...). Hoje é simulado, em memória.
- Toda função é `async` e tem a assinatura que a API real terá: na integração só o corpo muda.
- Os dados simulados são um conjunto só e coerente: as Tarefas saem do Plano, o Relatório sai dos registros, a Caixa de entrada reflete a Escala. O que se registra numa tela aparece nas outras durante a sessão.
- Pacientes de exemplo: Dona Maria (Carla é responsável) e Seu José (Carla é cuidadora), para ver os papéis.
- Permissão vem dos papéis no paciente (responsável, cuidador, familiar; acumuláveis) e é conferida no servidor em cada operação e em cada ferramenta da IA. Responsável, familiar e cuidador podem iniciar turno quando forem cuidar, com "Vou cuidar agora" em "Escolher paciente", um paciente por vez; encerrar pede confirmação (contrato, seção 5). Estar fora do turno não impede registrar cuidado; o registro é marcado "fora do turno". O estado do turno hoje é local do `ShiftControl`: a primeira tela que precisar dele o sobe para o contexto do `AppLayout`.

## Como uma tela fica pronta

1. Faz o que a spec e a seção do planejamento dizem, sem funcionalidade a mais.
2. Trata vazio, carregando, erro e sem permissão.
3. Passa em `npm run format:check`, `npm run lint` e `npm run build`.
4. Foi vista rodando nas seis larguras, no computador e no celular conferidos contra esta fundação, sem rolagem horizontal, sem conteúdo cortado e sem salto ao carregar.
5. Dá para usar só com o teclado; o foco é visível e volta ao lugar ao fechar painéis.
6. Segue a paleta: vermelho só em emergência, verde e âmbar só em estados, argila só no "Agora" e pêssego só no "Fiz".
