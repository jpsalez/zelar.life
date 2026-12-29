# Zelar AI — Planejamento de telas

> Arquivo de trabalho para retomar o planejamento das telas do front-end.
> Última atualização: 17/12/2026.
> O documento principal do sistema é `docs/Zelar-AI_Descricao-do-Sistema.pdf` (fonte: `docs/descricao-do-sistema.html`).

---

## 0. Como estamos trabalhando (ler antes de continuar)

- **O front-end será vibecodado pelo usuário.** O Claude não escreve telas nem código do front sem pedido explícito. "Fazer juntos" significa: o usuário conduz, o Claude ajuda a planejar, revisar e executar apenas o que for pedido.
- **Planejamento das telas fica neste arquivo e na conversa**, não no documento principal (PDF). Só alterar o documento principal quando o usuário pedir.
- **Ordem combinada:** primeiro definir como será cada tela; depois escolher as skills; só então implementar.
- **Ponto onde paramos:** Assistente fechado, navegação aprovada, Alertas dentro da Caixa de entrada. Escala fechada (seção 6.1). Caixa de entrada fechada, com atrasos e sons (seção 6.2). Plano de cuidados fechado (seção 6.3). Agenda do dia + formulários fechados (seção 6.4). Hoje fechado (seção 6.5). Passagem de turno fechada (seção 6.6). Relatório fechado (seção 6.7). Início fechado (seção 6.8). Entrar e cadastro fechado (seção 6.9). **Todas as telas estão definidas (seções 6 a 6.11).** Skills escolhidas (seção 8). Front-end será recriado do zero (seção 9); regras de código em `CLAUDE.md`.

---

## 1. Contexto rápido do projeto

- **Desafio:** Sprint 08, Projeto Integrador (aplicação com IA publicada + repositório + PDF técnico). O usuário pediu para **não seguir o desafio ao pé da letra** (por exemplo, nada de inventar uma empresa/coordenador só para encaixar no enunciado).
- **Sistema:** Zelar AI, assistente de IA para o cuidado de idosos. Famílias e cuidadores (contratados ou parentes) organizam medicações, rotinas e turnos; os agentes registram o que acontece a partir da fala, lembram, respondem com base no plano de cuidados, fazem passagem de turno e alertam a família.
- **Stack decidida:** back-end C# (ASP.NET Core + EF Core); front-end React (Vite + TypeScript); IA: Claude via SDK oficial C# (NuGet `Anthropic`).
- **Sem empresa e sem coordenador.** O cliente é a própria família.

---

## 2. Decisões do usuário que afetam as telas

### 2.1 Papéis (uma conta por pessoa, papéis por paciente)
- A família às vezes também cuida, então **não pode haver logins separados por tipo**. Cada pessoa tem uma conta e recebe **papéis por paciente**; pode acumular papéis (ex.: filha = familiar responsável + cuidadora nos fins de semana).
- Papéis: **Cuidador**, **Familiar responsável**, **Familiar**. (Coordenador foi descartado.)
- Cada papel precisa ter as funcionalidades **bem definidas** (tabela na seção 3).
- O **turno** define em que papel a pessoa está agindo: ao tocar em "Iniciar turno", o que ela registra fica assinado como cuidadora.

### 2.2 Assistente
- **Todos os papéis podem usar o assistente e tirar dúvidas.**
- **Ninguém vê o chat de outra pessoa** (conversa privada).
- **Tudo pode ser feito pelo assistente**, por texto ou voz, para a pessoa leiga não precisar preencher formulário. Todos os agentes têm autonomia para registrar/executar, dentro das permissões do papel de quem pede.
- **O chat tem ícone de microfone.** Proposta do Claude: também um botão flutuante do assistente com microfone em todas as telas.
- Níveis de autonomia propostos pelo Claude (aceitos até agora):

| Ação | Como o agente age |
|---|---|
| Consultas | Responde direto, com a fonte |
| Registros do dia a dia | Salva direto e mostra cartão com "Editar" e "Desfazer" |
| Informação ambígua | Pergunta antes de salvar (botões de escolha) |
| Alterações no plano, na escala e nos acessos | Prepara tudo e só salva após confirmação com um toque |
| Emergência | Regra fixa no código (alerta + "Ligar 192") |

- Duas coisas saem da conversa privada, de propósito: os **registros** salvos (sem a conversa) e a **pergunta** encaminhada ao familiar responsável quando o plano não tem a resposta (o assistente pede permissão antes).

### 2.3 Plano de cuidados: medicações e rotinas
- Tem que haver **campos estruturados** para medicação e rotinas e **como definir horários** (medicação, banho, refeição etc.).
- "Medição" foi renomeada para **Sinais vitais**.

**Medicação:** nome, concentração, forma, quantidade por dose, via, **horários** (fixos ou "a cada X horas a partir de"), **dias** (todos, dias da semana, a cada X dias), condição (jejum, antes/depois da refeição), duração (contínuo ou período), tolerância de atraso, prescrito por, observações. Também medicação **"se necessário"** (motivo, intervalo mínimo, máximo por dia).

**Rotina:** tipo (refeição, banho, higiene, sinais vitais, exercício, hidratação, mudança de posição, troca de fralda, passeio, outro), nome, **horário fixo ou janela** (ex.: banho 09h–10h), **recorrência** (todos os dias, dias da semana, a cada X horas), instruções, tolerância de atraso. Sinais vitais também definem o que medir e a faixa normal.

**Plano também tem:** restrições e cuidados, protocolos ("o que fazer se..."), contatos. Toda alteração fica no histórico.

### 2.4 Registros (o que se anota)
| Tipo | Campos |
|---|---|
| Medicação | situação (dada, não dada, recusou), horário real, dose, motivo se não foi dada |
| Refeição | o que comeu, quanto aceitou (tudo, 3/4, metade, 1/4, recusou), líquidos em ml |
| Banho e higiene | tipo (chuveiro, leito, assento), situação, observações da pele |
| Sinais vitais | pressão, glicemia, temperatura, saturação, peso |
| Exercício | feito, duração, reação |
| Sono | horas dormidas, quantas vezes acordou |
| Ocorrência | descrição, gravidade, o que foi feito |
| Estado geral | animada, normal, abatida, confusa, agitada (adicionado na tela Hoje) |
| Observação de visita | texto livre, do familiar que visita (não conta como cuidado) |

O chat e o formulário preenchem os mesmos campos.

### 2.5 Escala e caixa de entrada
- Tem que ser possível **definir a escala de quem supervisiona o idoso em cada período, em formato de calendário, e agendar**.
- Tem que **notificar na caixa de entrada (inbox) de quem está escalado/prontificado**.
- Detalhes propostos pelo Claude: o familiar responsável monta e altera a escala; turnos podem se repetir; horários vagos ficam destacados e quem tem papel de cuidador pode se prontificar ("Me prontifico"); alerta se o turno não for iniciado em 30 minutos ou se houver período sem ninguém.
- Caixa de entrada pessoal: turno atribuído/alterado/cancelado, lembrete antes do turno, mudanças no plano, dúvidas e respostas, alertas.

### 2.6 Relatório
- **O familiar comum pode ver o relatório médico.**

---

## 3. Permissões por papel

| Funcionalidade | Cuidador | Familiar responsável | Familiar |
|---|:---:|:---:|:---:|
| Assistente (conversa privada) | sim | sim | sim |
| Caixa de entrada pessoal | sim | sim | sim |
| Ver a escala | sim | sim | sim |
| Montar e alterar a escala | | sim | |
| Assumir horário vago | sim | | |
| Iniciar e encerrar turno | sim | | |
| Registrar medicações, rotinas e ocorrências | em turno | | |
| Agenda do dia | sim | ver | ver |
| Passagem de turno | sim | ver | |
| Painel do dia e linha do tempo | sim | sim | sim |
| Receber alertas | no chat, em turno | sim | sim |
| Responder dúvidas encaminhadas | | sim | |
| Ver o plano de cuidados | sim | sim | sim |
| Editar medicações e rotinas | | sim | |
| Relatório para o médico | | sim | sim |
| Cadastrar paciente e dar consentimento | | sim | |
| Ver a equipe (nomes, papéis, ligar) | sim | sim | sim |
| Convidar pessoas e definir papéis | | sim | |
| Histórico de alterações do plano | | sim | |

**Decidido:** o familiar que só visita pode registrar pelo assistente uma **"Observação de visita"**. Ela aparece na linha do tempo, mas não conta como registro de cuidado.

---

## 4. Lista de telas

| # | Tela | Quem usa | O que tem |
|---|---|---|---|
| 0 | Apresentação (`/`) | Todos | O que o Zelar faz, com exemplo de conversa e telas reais; leva a criar conta ou entrar |
| 1 | Entrar e cadastro | Todos | Login com e-mail e senha; criar conta a partir de convite |
| 2 | Início | Todos | **É o próprio Assistente** (6.8): abre no chat, com cartões de atalho para as funcionalidades |
| 3 | **Assistente** | Todos | Chat privado, microfone em destaque, cartões de registro (Editar/Desfazer), cartões de alteração para confirmar, ações dos agentes, fonte, botões de escolha, emergência com "Ligar 192" |
| 4 | Agenda do dia | Cuidador; familiares veem | Medicações e rotinas por horário com situação (feito, pendente, atrasado); tocar abre o formulário preenchido |
| 5 | Formulários de registro | Cuidador em turno | Alternativa ao assistente; um formulário por tipo; edição de registro feito pelo agente |
| 6 | Passagem de turno | Cuidador; responsável vê | O que o turno anterior deixou, resumo do turno pela IA, pendências, observações, "Encerrar turno" |
| 7 | Hoje | Todos | Cartões de resumo do dia e linha do tempo |
| 8 | Alertas | Familiares | Ocorrências, padrões, emergências, dúvidas encaminhadas com campo de resposta (**proposta: virar filtro da Caixa de entrada**) |
| 9 | Plano de cuidados | Responsável edita; demais veem | Medicações e rotinas com formulários; restrições, protocolos, contatos; histórico |
| 10 | Relatório para o médico | Familiares | Período (7/30 dias), gráficos de pressão e glicemia, adesão, ocorrências, imprimir/PDF |
| 11 | Pessoas e acesso | Responsável | Convidar pessoas, definir e remover papéis |
| 12 | Paciente e consentimento | Responsável | Dados do idoso e consentimento LGPD |
| 13 | **Escala** | Responsável edita; cuidadores assumem vagos; todos veem | Calendário semana/mês, agendar, repetir, alterar, cancelar, vagos com "Me prontifico" |
| 14 | **Caixa de entrada** | Todos (cada um a sua) | Notificações pessoais, não lidas, atalho para a tela relacionada |

---

## 5. Navegação geral (aprovada)

**Atualizado (17/12/2026):** todos os papéis entram no **Assistente**, que é a tela inicial (6.8).

Celular: menu inferior com até 5 itens, conforme o papel, sempre começando pelo Assistente; botão flutuante do assistente com microfone nas demais telas.

Computador: **menu lateral** à esquerda com todas as telas que o papel pode ver (Caixa de entrada com o número de não lidas) e, no pé, a conta da pessoa.

| Papel | Menu inferior | Em "Mais" |
|---|---|---|
| Cuidador em turno | Assistente · Agenda · Escala · Caixa de entrada · Mais | Hoje, Passagem de turno, Plano |
| Familiar responsável | Assistente · Hoje · Escala · Caixa de entrada · Mais | Plano, Relatório, Pessoas e acesso, Paciente |
| Familiar | Assistente · Hoje · Escala · Caixa de entrada · Mais | Relatório, Plano |

Topo: nome do paciente (com seletor), papel atual e botão "Iniciar/Encerrar turno".

**Decidido:** Alertas vira um **filtro da Caixa de entrada** (são 13 telas). Onde o menu citava "Alertas", agora vale a Caixa de entrada.

---

## 6. Tela Assistente (fechada)

```
┌──────────────────────────────┐
│ ← Dona Maria ▾   🟢 Em turno │  topo: paciente e turno
├──────────────────────────────┤
│  🤖 Bom dia, Ana! Como posso │  boas-vindas
│     ajudar com a dona Maria? │
│  [O que aconteceu ontem?]    │  sugestões rápidas
│  [O que falta no turno?]     │  (somem após a 1ª mensagem)
│                              │
│        Dei a losartana às 8 ◀│  mensagem da pessoa
│                              │
│  🤖 Anotado!                 │
│  ┌────────────────────────┐  │  cartão de registro salvo
│  │ 💊 Losartana 50 mg     │  │
│  │    Dada às 08:00       │  │
│  │  [Editar]  [Desfazer]  │  │
│  └────────────────────────┘  │
│  Agente de registro ✓        │  ação do agente (discreta)
├──────────────────────────────┤
│ [ Escreva ou fale...  ] (🎤) │  campo + microfone grande
├──────────────────────────────┤
│ Assist. Agenda Escala 📥 ⋯  │  menu inferior
└──────────────────────────────┘
```

**Decisões do usuário (17/12/2026):**
1. Microfone: **tocar para começar e tocar para parar**.
2. Texto falado: **aparece no campo para revisar** antes de enviar.
3. Ações dos agentes: **linha discreta sempre visível**, com detalhes ao tocar.
4. Histórico: **uma conversa contínua por paciente**, com divisórias por dia.

**Estados (aprovados):**

| Estado | O que aparece |
|---|---|
| Primeira vez (vazio) | Boas-vindas com o nome e 3 sugestões conforme o papel |
| Gravando | Microfone vermelho pulsando, com tempo (0:12); tocar para parar |
| Transcrevendo / pensando | Três pontinhos com "Ouvindo…" / "Pensando…"; campo bloqueado |
| Cuidador fora de turno pede registro | Cartão "Você não está em turno. [Iniciar turno] [Só tirar dúvida]" |
| Sem permissão | Explica que só o responsável pode e oferece "Enviar sugestão" |
| Erro de rede/IA | Mensagem "Não enviada · Tentar de novo"; o texto não se perde |
| Microfone negado | Aviso curto de como liberar; o texto continua funcionando |
| Emergência | Faixa vermelha fixa no topo: [Ligar 192] [Avisar família] |

**Tela Assistente: fechada.**

---

## 6.1 Tela Escala (fechada)

**Objetivo:** mostrar quem cuida do idoso em cada período e destacar quando não tem ninguém. O responsável monta e altera, os cuidadores se prontificam para vagos e todos veem.

**Layout (celular):** visão **Semana** como padrão, com faixa de dias no topo (● coberto, ◐ tem vago) e a linha do tempo do dia escolhido embaixo. Visão **Mês** como alternativa: bolinha colorida por dia, e tocar abre o dia.

```
┌──────────────────────────────┐
│ ← Dona Maria ▾   🟢 Em turno │
├──────────────────────────────┤
│ Escala        [Semana│Mês]   │
│ ‹  15 – 21 dez  ›            │
│ S   T   Q   Q   S   S   D    │
│ 15  16 (17) 18  19  20  21   │
│ ●   ●   ◐   ●   ◐   ●   ●    │
├──────────────────────────────┤
│ Quarta, 17 de dezembro       │
│ 06h ┃ 🟦 Joana (cuidadora)   │
│     ┃    06:00 – 18:00       │
│     ┃    🟢 Em andamento     │
│ 18h ┃ ▨ Sem ninguém          │
│     ┃   18:00 – 22:00        │
│     ┃   [Me prontifico]      │
│ 22h ┃ 🟪 Carla (filha)       │
│     ┃    22:00 – 06:00 ↻     │
├──────────────────────────────┤
│                    (+ Turno) │  só responsável
│                         (🎤) │
└──────────────────────────────┘
```

**Criar/editar turno (painel inferior):** pessoa (só quem tem papel de cuidador), data, início e fim (pode atravessar a meia-noite); repetição (não repete, todo dia, dias da semana, revezamento como 12x36, a cada X dias), termina em uma data ou nunca; observação. Ao alterar ou cancelar um turno que se repete: **"Só este"** ou **"Este e os próximos"**.

**Situação do turno:** agendado, aguardando confirmação, em andamento, concluído, não iniciado (alerta após 30 min), cancelado.

**Decisões (aprovadas):**
1. **Cobertura necessária** é definida pelo responsável por paciente (padrão 24h). O período sem ninguém dentro dela é "vago".
2. **"Me prontifico"** precisa de aprovação do responsável (um toque na Caixa de entrada).
3. O cuidador **confirma** o turno recebido: [Confirmar] [Não posso]. "Não posso" faz o horário voltar a ser vago e avisa o responsável.
4. **Dois cuidadores no mesmo horário** é permitido, com aviso.

**Pelo assistente:** "Coloca a Joana segunda e quarta das 6 às 18" gera um cartão com os turnos, que só são salvos após Confirmar. Também responde consultas ("Quem fica com ela sábado à noite?").

**Estados:** vazia ("Nenhum turno ainda. [Criar primeiro turno]"), carregando, erro, conflito de horário (aviso sem bloquear).

---

## 6.2 Tela Caixa de entrada (fechada)

**Objetivo:** reunir tudo o que a pessoa precisa saber ou decidir, já com o botão para agir. Uma caixa **por pessoa** (não por paciente), com etiqueta e filtro por paciente.

```
┌──────────────────────────────┐
│ Caixa de entrada   [✓ Lidas] │
│ [Todas][Pendentes 2][Alertas]│
│ [Não lidas]   Paciente: Todos▾│
├──────────────────────────────┤
│ 🔴 EMERGÊNCIA · Dona Maria   │  fixada até "Resolvida"
│ Queda registrada às 14:10    │
│ [Ligar 192]  [Ver]           │
├──────────────────────────────┤
│ Hoje                         │
│ ● 🙋 Joana se prontificou    │
│   Qua 18:00–22:00 · 10 min   │
│   [Aprovar]  [Recusar]       │
│ ● ❓ Dúvida da Joana          │
│   "Pode dar dipirona agora?" │
│   [Responder...........] ➤   │
│ ○ ⚠️ Recusou almoço 3 dias    │
│   seguidos · 2 h             │
│ Ontem                        │
│ ○ 📋 Plano alterado: Losartana│
│   passou para 2x ao dia      │
└──────────────────────────────┘
```

**Funcionamento:** filtros Todas, Não lidas, **Pendentes** (exigem ação e só saem quando resolvidas), **Alertas** (substitui a antiga tela de Alertas). Emergência fixada no topo até "Resolvida". Tocar abre a tela relacionada. Número de não lidas no ícone do menu. Agrupado por dia.

**Tipos de notificação:**

| Tipo | Quem recebe | Ação na notificação |
|---|---|---|
| Turno atribuído | Cuidador | Confirmar / Não posso |
| Turno alterado ou cancelado | Cuidador do turno | — |
| Lembrete 1 h antes do turno | Cuidador | Iniciar turno (na hora) |
| Prontificação pedida | Responsável | Aprovar / Recusar |
| Prontificação aprovada ou recusada | Cuidador | — |
| "Não posso" / horário ficou vago | Responsável e cuidadores | Me prontifico (cuidadores) |
| Dúvida encaminhada | Responsável | Responder |
| Resposta da dúvida | Quem perguntou | — |
| Plano alterado | Todos do paciente | Ver mudança |
| Ocorrência / padrão / emergência | Familiares e quem está em turno | Ver, Ligar 192 |
| Convite ou papel alterado | A própria pessoa | Aceitar |
| **Atrasos** | ver regras abaixo | — |

**Decisões (aprovadas):**
1. Tudo dentro do app; **emergência e pendentes** também por notificação do navegador (push).
2. Dá para silenciar por tipo, mas **emergência e pendentes não podem ser silenciados**.
3. Lembrete do turno **1 h antes**.
4. Lidos somem após **30 dias**; pendentes nunca somem sozinhos.
5. **Pedido do usuário:** tudo o que passar do horário deve gerar notificação (regras na seção seguinte).

**Pelo assistente:** "Tenho algo pendente?", "Aprova a Joana", "Responde que pode dar a dipirona".

**Estados:** vazia ("Tudo em dia ✓"), filtro sem resultado, carregando, erro.

### Regras de atraso (aprovadas)

Funcionam em dois níveis: primeiro avisam quem pode resolver e, se nada mudar, o **responsável**. Os familiares comuns não recebem o aviso de atraso; eles veem o atraso na tela Hoje. O segundo aviso vem **30 min** depois, para todos os tipos.

| O que atrasou | Quando avisa | 1º aviso | Se continuar (+30 min) |
|---|---|---|---|
| Medicação | Passou da tolerância de atraso | Cuidador em turno | Responsável |
| Rotina | Fim da janela ou passou da tolerância | Cuidador em turno | Responsável |
| Sinais vitais | Passou da tolerância | Cuidador em turno | Responsável |
| Turno não iniciado | 30 min após o início | Cuidador escalado | Responsável (com "Ligar") |
| Turno não encerrado | 30 min após o fim | Cuidador do turno | Responsável |
| Turno sem confirmação | 24 h antes | Cuidador | Responsável (12 h antes) |
| Prontificação sem aprovação | 2 h antes do início | Responsável (reforço) | — |
| Dúvida sem resposta | 30 min | Responsável (reforço) | Quem perguntou: "Ainda sem resposta" |

- Se não tem ninguém em turno, o atraso vai direto para o responsável.
- Quando o item é registrado, a notificação se resolve sozinha e vira "Feito com atraso (08:40)".
- Vários atrasos ao mesmo tempo viram um aviso só ("3 itens atrasados").
- Medicação "se necessário" nunca gera atraso.
- O cuidador em turno também recebe o aviso no Assistente, com o atalho "Registrar agora".
- Os atrasos contam como pendentes: vão por push e não podem ser silenciados.

### Sons (aprovados; pedido do usuário)

Limitação: o som personalizado só toca com o app aberto (mesmo em aba de fundo). Com o app fechado, vale o som padrão da notificação push. O navegador exige que a pessoa toque em algo antes de liberar o som, por isso o primeiro acesso mostra o cartão **"Ativar sons e notificações"** com um teste de cada som. Se os sons estiverem desativados, aparece um aviso fixo no topo.

| Nível | Quando | Som | Comportamento |
|---|---|---|---|
| **Passando mal** (nível único) | Queda, falta de ar, dor no peito, desmaio, sinal vital em faixa crítica | Som próprio, forte, mais vibração longa | Repete até alguém tocar em **"Estou vendo"**; não pode ser silenciado; tela cheia vermelha com [Ligar 192] [Estou indo] |
| Atenção | Atrasos, pendentes, ocorrência sem gravidade | Dois toques curtos | Toca uma vez |
| Informativo | Plano alterado, resposta de dúvida, turno alterado | Toque suave (ou nenhum) | Toca uma vez |

- **Quem ouve "passando mal":** todos os familiares do paciente e quem estiver em turno. Quando alguém assume, o som para para todos e os outros veem "Carla está indo · 14:12".
- **Dispara** por regra fixa no código: sintomas graves relatados ao Assistente, sinal vital em faixa crítica ou o **botão "Emergência"**, sempre visível para o cuidador em turno.

---

## 6.3 Tela Plano de cuidados (fechada)

**Objetivo:** ser a fonte da verdade do cuidado. Dele saem a Agenda do dia, os atrasos, os alertas e as respostas do Assistente. O responsável edita e os demais veem. Os campos estão na seção 2.3.

**Abas:** Medicações · Rotinas · Cuidados · Contatos · Histórico.

```
┌──────────────────────────────┐
│ ← Dona Maria ▾               │
│ Plano de cuidados            │
│[Medicações][Rotinas][Cuidados]│
│[Contatos][Histórico]         │
├──────────────────────────────┤
│ 💊 Losartana 50 mg           │
│    1 comprimido · oral       │
│    08:00 · 20:00 · todo dia  │
│    Contínuo                  │
│ 💊 Metformina 850 mg         │
│    08:00 · 12:00 · 20:00     │
│    Após a refeição           │
│ ─── Se necessário ────────── │
│ 💊 Dipirona 500 mg           │
│    Se dor ou febre · mín. 6 h│
│    · máx. 4 por dia          │
│ ─── Suspensas (1) ▸ ──────── │
├──────────────────────────────┤
│ (+ Medicação) (📷 Receita)   │  só responsável
└──────────────────────────────┘
```

- **Medicações:** contínuas, "se necessário" e suspensas (recolhidas).
- **Rotinas:** agrupadas por tipo. Os **sinais vitais** ficam aqui, com o que medir, a faixa normal e a **faixa crítica**.
- **Cuidados:** restrições (alergias, dieta, mobilidade) e protocolos "o que fazer se..." (usados pelo Assistente).
- **Contatos:** médicos, emergência, plano de saúde, farmácia, com botão de ligar.
- **Histórico:** quem, o quê, quando, antes/depois e motivo.

**Formulário de medicação** (tela cheia, em blocos): 1) O quê; 2) Quando, com o seletor *Horários fixos* / *A cada X horas a partir de* / *Se necessário*, mais os dias, a condição e a tolerância; 3) Por quanto tempo; 4) Outros. No rodapé, uma prévia em texto: *"1 comprimido às 08:00 e 20:00, todos os dias, após a refeição"*.

**Formulário de rotina:** tipo (ícones grandes), nome, horário fixo ou janela, recorrência, instruções e tolerância.

**Pelo Assistente:** a alteração gera um cartão com o antes e o depois, salvo após Confirmar e registrado no Histórico. Quem não é responsável gera uma **"Sugestão de alteração"** na Caixa de entrada do responsável.

**Estados:** vazio ("Comece pelas medicações. [Adicionar] [📷 Foto da receita]"), carregando, erro, conflito (doses muito próximas: aviso sem bloquear).

**Decisões (aprovadas):**
1. **Foto da receita:** a IA (Claude com imagem) lê e preenche, e o responsável revisa antes de salvar.
2. Campo **"Vale a partir de"** (padrão: agora) em toda alteração.
3. **Suspender** (com motivo) no lugar de excluir; "Excluir" só nas primeiras 24 h, para cadastro errado.
4. **Faixa crítica** com valores padrão (pressão ≥ 180/110, glicemia < 54 ou > 300, saturação < 90%) que o responsável ajusta, com o aviso "confirme com o médico".
5. **Estoque de remédio: fica para depois** (fora do escopo agora).

---

## 6.4 Tela Agenda do dia + formulários de registro (fechada)

**Objetivo:** mostrar ao cuidador o que precisa ser feito hoje e deixar o registro a um toque. O cuidador em turno registra; o cuidador fora de turno e os familiares só veem.

```
┌──────────────────────────────┐
│ ← Dona Maria ▾   🟢 Em turno │
├──────────────────────────────┤
│ ‹  Hoje, qua 17 dez  ›       │
│ ▓▓▓▓▓▓▓░░░░░  8 de 14 feitos │
│ [Tudo][Medicações][Rotinas]  │
├──────────────────────────────┤
│ 08:00 ✅ Losartana 50 mg     │
│       Dada 08:05 · Joana     │
│ 08:00 ✅ Café da manhã       │
│       Aceitou 3/4 · 200 ml   │
│ 09–10h🔴 Banho  ATRASADO     │
│       [✓ Feito] [Registrar]  │
│ ── Agora ─────────────────── │
│ 12:00 ⏳ Metformina 850 mg   │
│       Após o almoço          │
│       [✓ Dada]  [Registrar]  │
│ 12:00 ⏳ Almoço              │
│ 14:00 ⏳ Mudança de posição  │
│ ─── Se necessário ────────── │
│ 💊 Dipirona · 1 de 4 hoje    │
│    Pode dar a partir de 14:30│
├──────────────────────────────┤
│                 (+ Registrar)│
│                         (🎤) │
└──────────────────────────────┘
```

**Situação:** ⏳ pendente · 🔵 agora · 🔴 atrasado (fixado no topo) · ✅ feito (hora e quem) · 🟠 feito com atraso · ⛔ não dado/recusou (motivo). Setas para ontem e amanhã: o passado mostra o que foi feito e o futuro é só consulta.

**Formulários** (painel que sobe do rodapé, preenchidos com o item e a hora atual, com botões grandes):

| Tipo | Como fica |
|---|---|
| Medicação | [Dada] [Não dada] [Recusou]; motivos em botões (vomitou, dormindo, acabou, outro); hora e dose editáveis |
| Refeição | O que comeu (texto/voz); [Tudo][3/4][Metade][1/4][Recusou]; líquidos [100][200][300 ml][outro] |
| Banho e higiene | [Chuveiro][Leito][Assento], situação, pele (foto opcional) |
| Sinais vitais | Campos do plano; amarelo fora da faixa normal, vermelho na faixa crítica |
| Exercício | Feito, duração, reação |
| Sono | Horas dormidas, quantas vezes acordou |
| Ocorrência | Descrição (voz), gravidade [Leve][Moderada][Grave], o que foi feito |
| Observação de visita | Texto livre (familiar que visita) |

Um registro feito pelo Assistente mostra "Registrado pelo Assistente às 08:02" e o histórico de edições.

**Estados:** dia sem itens, fora de turno (faixa "Inicie o turno para registrar. [Iniciar turno]"), carregando, erro (o registro fica guardado e é reenviado quando a conexão volta).

**Decisões (aprovadas):**
1. **"✓ Feito" de um toque** para os casos simples, com "Desfazer" por alguns segundos.
2. O cuidador **edita os próprios registros até 2 h após o fim do turno**; depois, só o responsável. Toda edição fica no histórico.
3. **Registro esquecido** pode ter hora anterior, dentro do turno, com a marca "registrado depois".
4. **Valor crítico digitado** pede uma confirmação antes de disparar o "passando mal". Relato com sintomas pelo Assistente dispara direto.

**Nota (20/12/2026):** a tela passou a se chamar **Tarefas** ("Agenda" lembrava "agendar algo"). Segue o modelo de lista de tarefas: só o que falta (atrasadas primeiro), círculo para marcar com um toque, "Se necessário" e "Feitas" recolhidas no fim, sem barra de progresso nem filtros. Aparece no menu de todos os papéis, com o ícone de lista com marcas (`ListChecks`). Detalhes em `docs/specs/01-tarefas-e-registros.md`.

---

## 6.5 Tela Hoje (fechada)

**Objetivo:** responder em 5 segundos a "Como ela está hoje?". A Agenda mostra o que fazer; o Hoje mostra o que aconteceu. É a primeira tela dos familiares; para o cuidador, fica em "Mais".

```
┌──────────────────────────────┐
│ ← Dona Maria ▾               │
├──────────────────────────────┤
│ ‹  Hoje, qua 17 dez  ›       │
│ ┌──────────────────────────┐ │
│ │ ✨ Resumo do dia          │ │
│ │ Manhã tranquila. Tomou os│ │
│ │ remédios no horário e    │ │
│ │ comeu bem. O banho       │ │
│ │ atrasou 40 min.          │ │
│ │ Atualizado 11:30 · fontes▸│ │
│ └──────────────────────────┘ │
│ 🟢 Joana está cuidando       │
│    desde 06:00 · até 18:00   │
│ ┌────────────┐┌────────────┐ │
│ │💊 Remédios ││🍽 Alimentação│ │
│ │ 5 de 6     ││ 2 refeições│ │
│ │ 1 atrasado ││ 650/1500 ml│ │
│ └────────────┘└────────────┘ │
│ ┌────────────┐┌────────────┐ │
│ │❤️ Sinais   ││😴 Sono      │ │
│ │ PA 13x8 ✓  ││ 7 h · acor-│ │
│ │ Glic. 110 ✓││ dou 2x     │ │
│ └────────────┘└────────────┘ │
│ 🙂 Estado: Animada (09:15)   │
│ Linha do tempo  [Filtrar ▾]  │
│ 11:20 🍽 Lanche · aceitou tudo│
│ 10:40 🛁 Banho · com atraso  │
│ 09:15 👀 Visita · Carla      │
│ 08:05 💊 Losartana dada      │
│ 06:00 ▶ Joana iniciou turno  │
└──────────────────────────────┘
```

- **Faixa de emergência** no topo quando houver alerta ativo.
- **Resumo do dia pela IA**, com link para as fontes.
- **Quem cuida agora**; se estiver vago, "Sem ninguém agora" em vermelho, com atalho para a Escala (responsável).
- **Cartões** de remédios, alimentação, sinais vitais e sono, em verde, amarelo ou vermelho; tocar filtra a linha do tempo.
- **Linha do tempo** de tudo, com quem fez e filtro por tipo e pessoa. Setas para os dias anteriores.
- **Estados:** sem registros, sem turno agora, carregando, erro (se o resumo falhar, os cartões continuam).

**Decisões (aprovadas):**
1. O **resumo da IA** é gerado ao abrir a tela, só se houver registros novos, e também ao encerrar cada turno.
2. **Meta diária de líquidos** como campo opcional no Plano de cuidados (o cartão mostra "650 de 1500 ml").
3. Novo registro rápido **"Estado geral"**: [Animada][Normal][Abatida][Confusa][Agitada] (ajuda a IA a encontrar padrões).
4. **Fotos** (por exemplo, da pele) só para o responsável e os cuidadores.

**Nota de 22/12/2026: o Diário foi retirado.** Repetia as Tarefas. O registro rápido e o "Não fiz" com motivo e observação ficam na tela Tarefas (`docs/specs/01-tarefas-e-registros.md`). O texto abaixo é histórico.

**Nota de 20/12/2026:** o usuário escolheu o nome **Diário** (rota `/diario`) e o modelo **resumo + linha do tempo**, como o extrato de um app de banco: resumo curto, quem cuida agora e a linha do tempo, em coluna única como a Tarefas. Saem os quatro cartões, os filtros e a linha de estado geral (vira entrada da linha do tempo). Spec: `docs/specs/02-diario.md`.

---

## 6.6 Tela Passagem de turno (fechada)

**Objetivo:** nada se perde na troca de cuidador, mesmo sem encontro presencial. O cuidador entrega e recebe; o responsável vê todas as passagens.

**1. Encerrar o turno (entregar)**

```
┌──────────────────────────────┐
│ Encerrar turno · Joana       │
│ 06:00 – 18:00                │
├──────────────────────────────┤
│ ✨ Resumo do seu turno        │
│ Tomou todos os remédios.     │
│ Comeu bem no almoço, recusou │
│ o lanche. PA 13x8. Banho com │
│ 40 min de atraso.  [Editar]  │
├──────────────────────────────┤
│ ⚠️ Ficou pendente (2)         │
│ Mudança de posição 16:00     │
│  (●) Passar para o próximo   │
│  ( ) Não será feito · motivo │
│ Dúvida sem resposta: dipirona│
│  → segue para o próximo      │
├──────────────────────────────┤
│ 📝 Recado para o próximo     │
│ [ Ela reclamou de dor no  ] 🎤│
│ [ joelho, ficar de olho   ]  │
├──────────────────────────────┤
│ Próximo: Carla · 18:00       │
│      [ Encerrar turno ]      │
└──────────────────────────────┘
```

**2. Iniciar o turno (receber)**

```
┌──────────────────────────────┐
│ Seu turno · Carla 18:00–06:00│
├──────────────────────────────┤
│ 📝 Recado da Joana            │
│ "Ela reclamou de dor no      │
│  joelho, ficar de olho"      │
│ ✨ Resumo do turno anterior ▸ │
│ ⚠️ Pendências (2)             │
│ 📋 Mudou no plano desde o seu│
│    último turno: Losartana   │
│    agora 2x ao dia           │
│ ⏭ Próximos: 20:00 Losartana, │
│    Jantar                    │
├──────────────────────────────┤
│  [ Li e assumo o turno ]     │
└──────────────────────────────┘
```

**Regras:** sem próximo cuidador, a passagem vai para o responsável; a mesma pessoa em turnos seguidos vê só o que mudou; histórico de passagens (o responsável vê todas, o cuidador vê as suas); pelo Assistente: "Encerra meu turno, avisa que ela reclamou do joelho" preenche a tela e pede confirmação.

**Estados:** primeiro turno (sem passagem), resumo da IA indisponível (pendências e recado aparecem normalmente), carregando, erro.

**Decisões (aprovadas):**
1. **"Li e assumo o turno"** é obrigatório sem bloquear: dá para registrar e disparar emergência antes, mas a faixa "Leia a passagem" fica até a confirmação. O horário da ciência fica gravado.
2. As pendências vêm marcadas como **"Passar para o próximo"**; "Não será feito" exige motivo.
3. O **resumo da IA é editável**, com a marca "editado por [nome]"; a versão original fica guardada para o responsável.
4. Se o cuidador esquecer de encerrar, o **responsável encerra por ele** e a IA monta a passagem com os registros ("encerrado pelo responsável").

---

## 6.7 Tela Relatório para o médico (fechada)

**Objetivo:** levar à consulta um resumo confiável do período. Acessam o responsável e os familiares.

**Montar o relatório:**

```
┌──────────────────────────────┐
│ ← Dona Maria ▾               │
│ Relatório para o médico      │
├──────────────────────────────┤
│ Período                      │
│ [7 dias][30 dias][Escolher]  │
│ 17 nov – 17 dez              │
│ Incluir                      │
│ ☑ Resumo   ☑ Medicações      │
│ ☑ Sinais vitais ☑ Alimentação│
│ ☑ Sono  ☑ Estado geral       │
│ ☑ Ocorrências ☐ Fotos        │
├──────────────────────────────┤
│ ❓ Perguntas para o médico (2)│
│ • A dor no joelho pode ser   │
│   da medicação?        Carla │
│ • Pode trocar o horário da   │
│   metformina?          Ana   │
│ [+ Adicionar pergunta]       │
├──────────────────────────────┤
│ [ Ver relatório ]            │
└──────────────────────────────┘
```

**Conteúdo** (página para impressão/PDF A4):
1. Cabeçalho: nome, idade, condições, alergias, período, data de geração.
2. **Resumo do período (IA):** só fatos com fontes, sem diagnóstico nem recomendação, com o selo "Gerado por IA a partir dos registros".
3. Medicações: lista atual, mudanças no período, **adesão por remédio** (%, doses perdidas e motivos).
4. Sinais vitais: **gráficos de linha de pressão e glicemia** com a faixa normal sombreada e os pontos fora dela destacados; os demais em tabela (mínimo, média, máximo). Usar a skill `dataviz`.
5. Alimentação e hidratação (aceitação média, líquidos em relação à meta).
6. Sono e estado geral (média de horas, dias em cada estado).
7. Ocorrências (data, gravidade, o que foi feito).
8. Perguntas para o médico.

**Ações:** [Imprimir] [Baixar PDF]. **Estados:** poucos dados (aviso de relatório incompleto), gerando, erro.

**Pelo Assistente:** "Gera o relatório do último mês para a consulta de sexta"; "Anota para perguntar ao médico se...".

**Decisões (aprovadas):**
1. **Resumo da IA** só com fatos e fontes, sem diagnóstico, com selo de IA.
2. **Compartilhar só por imprimir/baixar PDF**, sem link público (LGPD).
3. **Fotos** desmarcadas por padrão; só o responsável pode incluí-las.
4. **Anotar a consulta:** o responsável conta ao Assistente o que o médico disse e ele prepara as alterações no Plano para confirmar. A anotação fica guardada junto do relatório.

---

## 6.8 Tela Início (fechada; refeita em 17/12/2026)

**Decisão do usuário:** a tela inicial **já é o chat com o assistente**, para todos os papéis, e as funcionalidades ficam fáceis de acessar. A versão anterior (lista de pacientes antes do chat) foi substituída.

```
Computador
┌──────────────┬───────────────────────────────────────────┐
│ Zelar        │  Dona Maria ▾            🟢 Em turno [Encerrar]
│              ├───────────────────────────────────────────┤
│ Assistente   │   Bom dia, Carla! Como posso ajudar       │
│ Agenda       │   com a Dona Maria hoje?                  │
│ Hoje         │                                           │
│ Escala       │   ┌ Agenda ┐ ┌ Registrar ┐ ┌ Hoje ┐      │  cartões de atalho
│ Caixa     ②  │   │3 pend. │ │ remédio   │ │resumo│      │  (com números)
│ Plano        │   └────────┘ └───────────┘ └──────┘      │
│ Relatório    │                                           │
│ Pessoas      │   [O que aconteceu ontem?] [O que falta?] │  sugestões
│ ──────────── │                                           │
│ Carla ▾      ├───────────────────────────────────────────┤
│              │  [ Escreva ou fale…                ] (🎤) │
└──────────────┴───────────────────────────────────────────┘
```

**Celular:** abre no chat; os cartões de atalho deslizam na horizontal acima das sugestões; embaixo, o menu inferior do papel (seção 5).

**Acesso às funcionalidades (decidido):**
1. **Menu lateral no computador** com todas as telas do papel; no celular, o menu inferior aprovado.
2. **Cartões de atalho no chat**, com números do momento, conforme o papel:
   - Cuidador: Agenda (pendentes e atrasados), Registrar, Passagem de turno, Escala.
   - Familiar responsável: Hoje (resumo), Caixa de entrada (não lidas), Plano, Relatório.
   - Familiar: Hoje, Caixa de entrada, Relatório, Escala.
   Os cartões ficam no topo da conversa do dia; com a conversa rolada, o menu continua dando o acesso.

**O que era do Início antigo e para onde foi:**
- **Escolher o paciente:** seletor "Dona Maria ▾" no topo, que já existia em todas as telas. Com um paciente só, nada muda.
- **Convite pendente, ativar sons, instalar o app:** viram **cartões do assistente** dentro do chat, com os mesmos botões ([Aceitar] [Recusar], [Ativar e testar], [Como instalar]).
- **Iniciar turno:** botão no topo e cartão no chat quando faltam até 30 min para o turno da escala. Continua abrindo a passagem (6.6).
- **Decisão do usuário (17/12/2026): o familiar também pode iniciar turno**, não só quem tem papel de cuidador. O botão aparece para todos os papéis; em turno, mostra "Em turno · desde 08:00" em texto sóbrio e o botão contornado [Encerrar turno] (no celular, só o botão).
- **Sem pacientes:** o assistente dá boas-vindas e oferece [Cadastrar um paciente] ou explica que o cuidador recebe um convite da família.
- Emergência ativa: a faixa vermelha do Assistente (6) fica no topo.

**Continuam valendo:** iniciar turno até 30 min antes; turno fora da escala permitido para qualquer papel (o responsável é avisado); quem cadastra um paciente vira o responsável.

---

## 6.9 Tela Entrar e cadastro (fechada)

**Objetivo:** entrar rápido (pode ser numa emergência) e criar conta sem complicação. Duas portas: **por convite** e **direto** (para cadastrar paciente).

**1. Entrar**

```
┌──────────────────────────────┐
│          🤍 Zelar AI          │
│  Cuidado de quem você ama    │
├──────────────────────────────┤
│ E-mail                       │
│ [ carla@email.com        ]   │
│ Senha                        │
│ [ ••••••••           👁 ]    │
│ [ Esqueci a senha ]          │
│                              │
│ [        Entrar        ]     │
│ ──────────── ou ───────────  │
│ [    Criar uma conta    ]    │
└──────────────────────────────┘
```

**2. Abrindo um convite**

```
┌──────────────────────────────┐
│          🤍 Zelar AI          │
├──────────────────────────────┤
│ Ana convidou você para       │
│ cuidar da Dona Maria         │
│ como Cuidadora               │
├──────────────────────────────┤
│ Nome      [ Joana Silva   ]  │
│ E-mail    [ joana@...     ]  │
│ Celular   [ (11) 9....    ]  │
│ Senha     [ ••••••    👁 ]   │
│ ☐ Li e aceito os Termos e a  │
│   Política de Privacidade    │
│ [ Criar conta e aceitar ]    │
│ Já tem conta? [Entrar]       │
└──────────────────────────────┘
```

**3. Criar conta direto:** mesmos campos, sem o quadro do convite. Depois: "Cadastrar um paciente" ou "Estou esperando um convite".

**Termos e Política:** os dois nomes abrem o texto num diálogo por cima do cadastro; tocar neles não marca o aceite. A Política abre também no consentimento do paciente. O texto fica em `frontend/src/components/legal/legalTexts.ts` e só promete o que o sistema faz.

**Regras:** senha com mínimo de 8 caracteres e botão 👁, sem regras complicadas; "Esqueci a senha" manda link por e-mail que vale 1 h; convite expirado ou usado mostra "Peça um novo para [nome]"; a mensagem de erro não diz se o problema é o e-mail ou a senha; bloqueio de 15 min após 5 erros.

**Estados:** entrando, erro de conexão, convite inválido.

**Decisões (aprovadas):**
1. **Só e-mail e senha** por enquanto ("Entrar com Google" fica para depois).
2. **Confirmação de e-mail** enviada, mas sem bloquear o uso. A faixa fica até confirmar, e a confirmação é necessária para recuperar a senha.
3. **Celular obrigatório** (os botões "Ligar" dependem dele).
4. **Sessão de 30 dias** por padrão; "Sair" fica no perfil.

---

## 6.10 Tela Pessoas e acesso (fechada)

**Objetivo:** controlar quem participa do cuidado de cada paciente e o que cada um pode fazer. **Todos veem** a equipe (nomes, papéis, botão de ligar); **só o responsável edita**.

```
┌──────────────────────────────┐
│ ← Dona Maria ▾               │
│ Pessoas e acesso             │
├──────────────────────────────┤
│ 👤 Ana Souza (você)          │
│    Filha · 📞                │
│    [Responsável]             │
│ 👤 Carla Souza               │
│    Filha · 📞                │
│    [Familiar][Cuidadora]     │
│    Próximo turno: sáb 08:00  │
│ 👤 Joana Silva               │
│    Cuidadora contratada · 📞 │
│    [Cuidadora]               │
│    Próximo turno: amanhã 06h │
│ ─── Convites pendentes ───── │
│ ✉️ Pedro (neto) · Familiar    │
│    Enviado há 2 dias ·       │
│    vence em 5 dias           │
│    [Reenviar] [Cancelar]     │
├──────────────────────────────┤
│ [ + Convidar pessoa ]        │
└──────────────────────────────┘
```

**Convidar:** nome, **relação** (só etiqueta, não muda permissões), **papéis** em caixas de marcar combináveis (cada uma com uma frase sobre o que permite), enviar por **[WhatsApp] [E-mail] [Copiar link]**, com prévia da mensagem.

**Detalhe da pessoa:** telefone, papéis (editáveis), próximos turnos, [Remover acesso].

**Regras:** remover acesso pede confirmação e mostra os turnos futuros, que ficam vagos (com aviso). **Registros antigos mantêm o nome da pessoa.** Alterar papel avisa a pessoa; perder o papel de cuidador deixa vagos os turnos futuros. O convite é único por pessoa, vale 7 dias e pode ser reenviado ou cancelado. Pelo Assistente: "Convida o Pedro como familiar" prepara o convite e pede confirmação.

**Estados:** só o responsável ("Convide quem ajuda no cuidado"), carregando, erro.

**Decisões (aprovadas):**
1. **Vários familiares responsáveis** por paciente, com permissões iguais; o sistema não deixa remover o último.
2. **Todos veem a equipe**; só o responsável edita (nova linha na tabela de permissões).
3. **O responsável pode sair**, desde que haja outro responsável.
4. **Acesso temporário fica para depois** (a escala resolve por enquanto).

---

## 6.11 Tela Paciente e consentimento (fechada)

**Objetivo:** dados fixos do idoso e consentimento LGPD (dados de saúde são sensíveis, art. 11). O responsável edita; os demais veem os dados do paciente, mas não a parte de consentimento.

**1. Dados do paciente**

```
┌──────────────────────────────┐
│ ← Dona Maria ▾               │
│ Paciente                     │
├──────────────────────────────┤
│        (📷 foto)             │
│ Nome       Maria Aparecida   │
│ Como gosta Dona Maria        │
│ de ser chamada               │
│ Nascimento 03/05/1942 · 84   │
│ Endereço   R. das Flores, 120│
│            Ap 32 · São Paulo │
│ Plano      Unimed · 0012345  │
├──────────────────────────────┤
│ Saúde                        │
│ Condições  Hipertensão,      │
│            diabetes tipo 2   │
│ Alergias   ⚠️ Penicilina      │
│ Mobilidade Anda com andador  │
├──────────────────────────────┤
│ Jeito dela 💛                 │
│ "Gosta de café sem açúcar e  │
│  de ouvir rádio à tarde.     │
│  Fica agitada à noite."      │
├──────────────────────────────┤
│ Cuidado                      │
│ Cobertura necessária  24 h   │
│ Consentimento  ✅ 17/12/2026 ▸│
└──────────────────────────────┘
```

- **Condições, alergias e mobilidade ficam só aqui**; a aba Cuidados do Plano e o Relatório apenas mostram esses dados.
- **"Jeito dela":** gostos, manias, o que acalma. O Assistente usa para orientar cuidadores novos.
- **Endereço obrigatório**, mostrado na emergência como "Endereço para informar ao 192".

**2. Consentimento** (no cadastro do paciente, antes de qualquer registro)

```
┌──────────────────────────────┐
│ Consentimento (LGPD)         │
├──────────────────────────────┤
│ O que guardamos: medicações, │
│ rotinas, sinais vitais,      │
│ registros e fotos.           │
│ Quem vê: só as pessoas que   │
│ você convidar.               │
│ IA: os registros são         │
│ processados pelo Claude      │
│ (Anthropic) para responder e │
│ resumir. Não é usado para    │
│ treinar modelos.             │
│ [Ler a política completa]    │
├──────────────────────────────┤
│ Quem está consentindo?       │
│ ( ) A própria Dona Maria     │
│ (●) Responsável por ela:     │
│     [Filha ▾]                │
├──────────────────────────────┤
│ ☑ Dados de saúde (obrigatório)│
│ ☑ Processamento por IA (obrig.)│
│ ☐ Fotos (opcional)           │
│ [ Confirmar consentimento ]  │
└──────────────────────────────┘
```

- **Direitos do titular:** [Baixar todos os dados], [Alterar consentimento], [Excluir paciente].
- Fica registrado quem consentiu, quando, em nome de quem e a versão do texto. Desmarcar "Fotos" apaga as fotos já enviadas, com aviso.
- **Pelo Assistente:** "Anota que ela gosta de ouvir rádio à tarde" vai para "Jeito dela", com confirmação.
- **Estados:** cadastro novo (dados → consentimento → "Agora monte o plano de cuidados"), carregando, erro.

**Decisões (aprovadas):**
1. Consente **a própria pessoa** ou **um responsável por ela**, que declara ter legitimidade (familiar ou curador).
2. **Dados de saúde e IA obrigatórios**; **fotos opcional**.
3. **Excluir paciente:** digitar o nome para confirmar e 7 dias para desfazer; depois tudo é apagado de vez. O sistema oferece baixar os dados antes.
4. **Endereço obrigatório.**

---

## 7. Ordem em que as telas foram detalhadas (todas concluídas)

1. Assistente (terminar)
2. Escala
3. Caixa de entrada
4. Plano de cuidados (lista + formulários de medicação e rotina)
5. Agenda do dia + formulários de registro
6. Hoje
7. Passagem de turno
8. Relatório para o médico
9. Início, Entrar e cadastro, Pessoas e acesso, Paciente e consentimento

Para cada tela, definir: objetivo, quem acessa, elementos, ações, o que o assistente faz por ela, estados (vazio, carregando, erro) e navegação.

---

## 8. Skills (instaladas no projeto em 17/12/2026)

| Skill | Responsabilidade | Como instalar |
|---|---|---|
| `frontend-design` (Anthropic) | Identidade visual e interfaces menos genéricas | `/plugin install frontend-design@claude-plugins-official` (o marketplace já está adicionado) |
| `emilkowalski/skills` (Emil Kowalski) | Animações, interações e acabamento | `/plugin marketplace add emilkowalski/skills` e depois `/plugin install emil@emilkowalski` (chamadas como `/emil:animate` etc.) |
| `vercel-labs/agent-skills` (Vercel) | Boas práticas, performance e arquitetura React | `! npx skills add vercel-labs/agent-skills` (não tem plugin para Claude Code; só pelo `npx`) |

**Instalação feita pelo Claude, no escopo do projeto:** os plugins estão em `.claude/settings.json` e as skills da Vercel em `.claude/skills/` (`skills-lock.json` na raiz). Da Vercel, só três foram instaladas: `vercel-react-best-practices`, `vercel-composition-patterns` e `web-design-guidelines`. As skills são só Markdown, sem scripts nem hooks. A `web-design-guidelines` baixa as regras do GitHub da Vercel quando roda.

**Mais úteis para o Zelar AI:**
- Emil: `mobile-native` (o app é para celular), `gestures` (painéis que sobem do rodapé), `break-ui` (nomes longos, listas vazias), `fix-layout-shift`, `review-animations`, `learn-taste` (gera `DESIGN.md`).
- Vercel: `react-best-practices` (ignorar as regras de servidor/Next.js), `composition-patterns`, `web-design-guidelines` (acessibilidade, foco, formulários). **Ignorar:** `vercel-optimize`, `deploy-to-vercel`, `vercel-cli-with-tokens`, `react-native-skills` (específicas da Vercel ou de React Native).

**Já disponíveis, sem instalar:** `run` (abrir o app e capturar telas), `dataviz` (gráficos do Relatório), `claude-api` (back-end C# com o SDK), `code-review`, `security-review`, `simplify`.

**Não escolhida:** `webapp-testing` (o pacote `example-skills` traz 12 skills e uma cópia duplicada do `frontend-design`).

---

## 9. Estado do código do front-end

Recriado do zero em 17/12/2026 em `frontend/` com `create-vite` 9 (React 19 + TypeScript 7 + Vite 8). A base está limpa: `App.tsx` só mostra "Zelar AI", sem CSS e sem imagens do modelo.

- Qualidade: Biome como formatador (`npm run format`, `npm run format:check`; linter do Biome desligado), oxlint (`npm run lint`, padrão do template novo, no lugar do ESLint), TypeScript `strict`. O `.editorconfig` fica na raiz (2 espaços; 4 em C#).
- `index.html` em pt-BR, com título "Zelar AI".
- Ainda não instalados (o usuário decide ao vibecodar): Tailwind, React Router, ícones.
- Regras de código em `CLAUDE.md` na raiz.

### Telas implementadas

- **Entrar e cadastro** (17/12/2026), com API simulada em `src/api/auth.ts`.
  - Rotas: `/entrar`, `/cadastro`, `/convite/:code` e `/esqueci-a-senha`. A `/` é provisória até a tela Início existir.
  - Identidade visual refeita duas vezes a pedido do usuário ("sem cara de IA", sofisticada). Versão atual: editorial e sóbria. Tokens em `src/styles/global.css`; fonte Manrope em tudo (escolhida pelo usuário entre 4 opções); campos com linha fina, sem sombras com brilho nem cartões flutuantes.
  - **Paleta (refeita a pedido do usuário: mais preto e cinza):** site branco; preto `#1D1D1F` no painel da marca, nos títulos, no botão principal (pílula) e nos links; cinza `#AAAAAA` no texto de apoio sobre o preto, nas bordas e nos ícones; `#F5F5F7` em superfícies leves; **azul `#007AFF` só na luz da logo**. `#6E6E73` para texto secundário no branco (contraste).
  - **Logo** (trocada pelo usuário em 28/12/2026; `src/assets/logo.webp`, `logo-mark.webp`, `components/Logo.tsx`, `public/favicon.png`, `public/icons/`): a casa pêssego com o casal de idosos abraçado no banco e "Zelar" em letra clara com serifa. Só para fundo escuro; num fundo claro falta uma versão com as letras escuras.
  - **Painel da marca:** foto de um casal de idosos (`src/assets/login-photo.jpg`) sob um véu azul.
  - `AuthLayout` é uma rota de layout (`<Outlet />`): a cena não reinicia ao trocar de tela.
  - No computador (≥ 960px), a tela se divide em painel e formulário; abaixo disso, a cena vira uma faixa no topo.
  - CSS Modules; dependências React Router, lucide-react (ícones públicos de lucide.dev).
  - Ficou para depois: links dos Termos e da Política (páginas ainda não existem) e a faixa "Confirme seu e-mail" (aparece nas telas internas).
- **Início / Assistente (6.8)** — `src/pages/app/`: `AppLayout` (menu lateral preto no computador, topo com seletor de paciente e turno, menu inferior com "Mais" no celular), `navigation.ts` (telas e atalhos por papel), `assistant/` (chat, cartões de atalho, sugestões, cartão de registro com Editar/Desfazer, campo com microfone). Dados e respostas simulados em `src/api/care.ts` (Carla é responsável pela Dona Maria e cuidadora do Seu José, para ver os dois papéis). O microfone usa a Web Speech API do navegador (tocar para começar e para parar; o texto vai para o campo para revisar). Telas ainda não feitas abrem `ComingSoon`.
  - **Paleta aplicada (regra do usuário):** fundo branco, ~30% preto, ~20% cinza, ~10% azul. Por isso o microfone gravando **pulsa em azul**, não em vermelho como dizia a seção 6: o vermelho fica só para emergência.
