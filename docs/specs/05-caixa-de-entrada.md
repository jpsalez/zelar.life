# 05 — Caixa de entrada

> Reescrita em 23/12/2026 (visual: paleta W1 do `CLAUDE.md`). Decisão do usuário: aqui se vê **tudo** o que a pessoa recebeu de aviso ou de algo pertinente sobre familiares e sobre os pacientes dela, cada item com a ação ao lado.
>
> Revista em 23/12/2026 pelo `docs/contrato-de-regras.md` (seções 3, 6, 7, 8 e 10): novos avisos, destinatários, encerramento da emergência e push.

> Implementada depois que o back-end estiver pronto.

- **Rota:** `/caixa-de-entrada` · **Arquivos:** `frontend/src/pages/app/inbox/`
- **Quem usa:** todos, cada um a sua caixa; quem acumula papéis recebe a soma.
- **Planejamento:** seção 6.2 de `docs/planejamento-telas.md`
- **Depende de:** spec 00 (casca móvel, push, offline); spec 03 (`Question`); spec 01 (`PageHeader`, `Segmented`, `StatusMessage`, estado do turno no contexto); specs 04 e 09 (solicitações); spec 13 (Reposição); `hooks/useIsDesktop.ts`.

## Intenção

Uma lista só, do mais novo para o mais antigo, com o que aconteceu e o botão para agir no próprio item. O que precisa de resposta fica sempre no topo ("Precisa de você"); a emergência vem antes de tudo.

## Quem recebe o quê

Os avisos funcionam sem IA e também chegam como push (spec 00). "De plantão" abaixo significa: quem está em turno; sem turno, os cuidadores; sem cuidador, o responsável.

| Aviso | Quem recebe | Quando | Ação ao lado |
|---|---|---|---|
| Emergência | familiares, quem está em turno e responsáveis | na hora | **Ligar 192**, Estou vendo; quem atendeu e o responsável: Resolvida, Foi engano; quem disparou: só Ligar 192 e Foi engano |
| Lembrete de dose | de plantão | no horário | Ver |
| Atraso | de plantão; 30 min depois, responsável | fim da tolerância (padrão: 60 min medicação, 30 min o resto) | sem botão |
| Medicação não dada | responsável | na hora | Ver |
| Possível dose dupla; limite de "se necessário" passado; registro feito com plano antigo | responsável | na hora (ou ao chegar do offline) | Ver |
| Ocorrência | responsável e familiar | na hora | Ver |
| Novo relato (spec 07); o push não leva o texto | responsável | na hora | Ver (só leitura: texto, autor, data e envolvidos) |
| Sinal para o responsável (3 vezes em 7 dias: mesma medicação ou refeição não feita, ou mesmo sintoma) | responsável | ao completar | **É importante** / Dispensar |
| Turno não iniciado | cuidador e responsável | 30 min depois | **Iniciar turno** (cuidador), Ver |
| Turno sem confirmação | cuidador; responsável | 24 h antes; 12 h antes | **Confirmar** / Não posso |
| Turno iniciado fora da escala por quem tem papel de cuidador; "Não posso" (volta a vago) | responsável | na hora | Ver |
| Convite de cuidado | cuidador convidado; responsável recebe a resposta | na hora | **Aceitar** / Recusar |
| "Me prontifico" | responsável; o cuidador recebe o resultado | na hora | **Aprovar** / Recusar |
| Turno vago | cuidadores | no resumo do dia; na hora, se começar em menos de 24 h | **Me prontifico** |
| Plantão escalado ou alterado; lembrete | cuidador | na hora; 1 h antes | **Confirmar** / Não posso; Iniciar turno, Ver |
| Dúvida e resposta | responsável e quem perguntou | na hora | **Responder**, Ver |
| Plano alterado | responsável e cuidadores | na hora | Ver mudança |
| Mudança de medicação | cuidadores | na hora | **Vi a mudança**, Ver mudança |
| Item de Reposição (spec 13) | todos os membros | urgente: na hora; os demais, no resumo do dia | **Eu compro**; depois, Chegou |
| Resumo do dia, com fontes (montado por regra no servidor; texto por IA opcional) | todos os membros, na Caixa de entrada | 20 h | Ver |
| Entrou, saiu ou mudou de papel | responsável e familiar | na hora | Ver |

- Um assunto resolvido sai sozinho; 3 ou mais iguais viram um ("3 itens atrasados").
- Emergência e itens pendentes não podem ser silenciados.
- **Vi a mudança** é a mesma confirmação da passagem (spec 06) e das Tarefas (spec 01): feita em um lugar, sai dos três. Até lá o item fica em "Precisa de você".

## Layout

### Celular (base)
Casca móvel (spec 00). Na tela, "Caixa de entrada" e, à direita, "Marcar tudo como lido" (texto sublinhado). Abaixo, chips rosados `Tudo`, `Precisa de você` (com número) e `Alertas`; o escolhido fica azul-escuro. Quem tem mais de um paciente vê, em seguida, o chip de paciente ("Todos", "Dona Maria"...). Emergência fixada no topo, em faixa vermelha com ícone e texto "Emergência", **Ligar 192** e Ver. Depois, a lista em dois grupos: **Precisa de você** e, abaixo, o resto agrupado por dia ("Hoje", "Ontem", data).

Cada item é um cartão: marcador azul-escuro de não lido, ícone, título curto ("Joana se prontificou"), uma linha de detalhe ("Hoje, 18:00 às 22:00"), paciente e tempo ("Dona Maria · há 10 min") e, **embaixo no mesmo cartão**, a ação principal (botão azul-escuro) e a secundária (contorno), lado a lado. Item sem ação não tem botão. Tocar no corpo marca como lido e abre a tela relacionada.

### Tablet (600px ou mais)
Coluna de 40rem. A ação sai de baixo e vai para o fim da própria linha do cartão, à direita.

### Computador (1000px ou mais)
Uma coluna centralizada de 44rem, o item com a ação **ao lado** (botões à direita, alinhados ao centro). Mesmos chips no topo, em linha. Não há painel de detalhe fixo; itens com conteúdo longo (dúvida, mudança do plano, resumo do dia) abrem em cartão flutuante ao tocar no corpo, com a ação no rodapé do cartão. Emergência é uma faixa vermelha no topo da coluna.

## Fluxos principais

1. **Convite ou plantão recebido (cuidador):** convite ("Carla convidou você para cuidar da Dona Maria") com **Aceitar** e Recusar; plantão escalado com **Confirmar** e Não posso. O mesmo pedido aparece na aba Pessoas de Ficha e família. Respondido, o item sai de "Precisa de você"; confirmado, o turno fica "Agendado" em "Minha agenda" (spec 04).
2. **"Me prontifico" (responsável):** item "Joana se prontificou: hoje 18:00 às 22:00" com **Aprovar** e Recusar. Até aprovar, o horário não conta como coberto. Aprovado, o turno entra na Escala; a Joana recebe "Seu plantão foi aprovado".
3. **"Não posso":** com confirmação curta, o turno volta a vago e o responsável é avisado. O horário vago aparece sozinho aos cuidadores do paciente, com **Me prontifico**, sem o responsável precisar oferecer.
4. **Lembrete de turno:** "Seu turno começa em 1 hora" com **Iniciar turno** (vale desde 30 min antes); resolve o item.
5. **Dúvida:** "Dúvida da Joana: Pode dar dipirona agora?" com **Responder**. Responder abre campo e **Enviar**; o campo fica visível acima do teclado.
6. **Atraso:** "Metformina das 12:00 atrasada", âmbar, em "Precisa de você", sem botão; ao registrar vira "Feito com atraso (12:40)".
7. **Emergência:** faixa fixa até ser encerrada com **Resolvida** ou **Foi engano** por quem atendeu ou pelo responsável, que pode encerrar mesmo sem ninguém ter atendido (spec 10). Vinda do offline e já resolvida, chega como informação, sem alarme: "Emergência às 14:10, enviada às 14:35".

## Peças

| Peça | Reutiliza / cria | Arquivo |
|---|---|---|
| `PageHeader`, `Segmented`, `StatusMessage`, `TextField`, `Sheet` | reutiliza | `components/` |
| `RequestCard` (Aceitar/Recusar, Aprovar/Recusar) | reutiliza da spec 09 | `pages/app/patient/RequestCard.tsx` |
| Página; estado: filtro, paciente | cria | `InboxPage.tsx` |
| Faixa de emergência | reutiliza a da spec 10 | `pages/app/emergency/EmergencyBanner.tsx` |
| Lista (grupo "Precisa de você" e dias) | cria | `InboxList.tsx` |
| Cartão do item (marcador, ícone, texto, ações) | cria | `InboxRow.tsx` |
| Resposta de dúvida (campo + enviar) | cria | `ReplyField.tsx` |
| Ícone, rótulo e rota por tipo | cria | `kinds.ts` |

A rota sai do `ComingSoon`. `getSummary(patientId).unread` passa a contar o `inbox.ts`; `AppContext` ganha `refreshSummary()`, chamado a cada leitura ou resolução.

## Dados

`frontend/src/api/inbox.ts`:

```ts
type InboxKind =
  | 'care_invite' | 'volunteer_requested'
  | 'request_answered' // "Joana aceitou o convite", "Seu plantão foi aprovado"
  | 'shift_assigned' | 'shift_changed' | 'shift_reminder' | 'shift_vacant'
  | 'shift_unconfirmed' | 'shift_off_schedule'
  | 'question' | 'question_answered' | 'plan_changed' | 'medication_changed' | 'incident' | 'private_note' | 'emergency'
  | 'family_joined' | 'family_changed'
  | 'dose_reminder' | 'medication_missed' | 'record_to_check' | 'care_signal'
  | 'supply_item' | 'daily_summary'
  | 'late_medication' | 'late_routine' | 'late_vitals' | 'late_shift_start'
  | 'late_shift_end' | 'late_request' | 'late_question' | 'late_group'
type InboxAction =
  | 'accept' | 'decline' | 'approve' | 'reject' | 'volunteer' | 'start_shift' | 'confirm_shift' | 'decline_shift'
  | 'reply' | 'view' | 'call_emergency' | 'seen' | 'resolve' | 'false_alarm'
  | 'confirm_change' | 'mark_important' | 'dismiss' | 'buy' | 'arrived'
type InboxItem = {
  id: string; patientId?: string // sem paciente: assunto de família
  kind: InboxKind; title: string; detail: string
  happenedAt: string // hora do fato
  createdAt: string; read: boolean
  pending: boolean // exige ação; só sai ao resolver
  alert: boolean
  actions: InboxAction[] // a primeira é a principal
  requestId?: string // liga a ShiftRequest (specs 04 e 09)
  link: string
  outcome?: string // "Você aceitou às 10:02", "Feito com atraso (12:40)"
}
type InboxFilter = 'all' | 'pending' | 'alerts'

getInbox(filter: InboxFilter, patientId?: string): Promise<InboxItem[]> // emergência não resolvida primeiro; lidos há mais de 30 dias não vêm
getPendingCount(): Promise<number>
markRead(itemId: string): Promise<void>
markAllRead(patientId?: string): Promise<void>
performAction(itemId: string, action: InboxAction, text?: string): Promise<InboxItem> // devolve o item com outcome e pending false
undoAction(itemId: string): Promise<InboxItem>
```

As ações chamam `schedule.ts`: `accept`, `decline`, `approve` e `reject` usam `answerRequest`; `volunteer`, `volunteerForShift`; `confirm_shift` e `decline_shift`, `confirmShift` e `declineShift`; `reply`, `answerQuestion` (spec 03); `confirm_change`, `confirmPlanChange` (spec 06); por isso a Caixa de entrada, a aba Pessoas e a Agenda sempre mostram o mesmo estado.

Exemplo, coerente com 04 e 09: Dona Maria (responsável): "Joana se prontificou" (Aprovar/Recusar), "Dúvida da Joana" (Responder), "Metformina das 12:00 atrasada", "Recusou almoço 3 vezes em 7 dias" (sinal), "Falta fralda" (urgente, Eu compro), "Plano alterado" (ontem, Ver mudança), "Resumo de ontem", "Ana passou a ser cuidadora" (Ver). Seu José (cuidador): "Plantão: sáb 18:00 às 22:00" (Confirmar/Não posso), "Seu turno começa em 1 hora" (Iniciar turno), "Plantão aberto: dom 06:00 às 18:00" (Me prontifico). Emergência de teste na Dona Maria: "Queda registrada às 14:10" (Ligar 192, Ver).

## Interações

- **Chips:** Tudo; Precisa de você (`pending`, número fixo, não muda com o paciente escolhido); Alertas (`alert`, inclui atrasos). "Não lidas" não é filtro: o marcador e "Marcar tudo como lido" bastam.
- **Ação com um toque:** o item vira o resultado ("Você aceitou às 10:02") e mostra **Desfazer** por 6 s em Aceitar, Aprovar, Recusar, Me prontifico e Eu compro. "Não posso" pede confirmação curta. Responder, Resolvida e Foi engano não se desfazem.
- **Recusar:** um toque, sem motivo; o campo de motivo existe só na aba Pessoas de Ficha e família (opcional).
- "Ligar 192" é `tel:192`. "Iniciar turno" usa o estado de turno do contexto.
- Emergência não se silencia nem entra em "Marcar tudo como lido".
- Teclado: Tab percorre chips, itens e ações; Enter no corpo abre a tela relacionada; Esc fecha o cartão flutuante. Marcador de não lido tem texto escondido "Não lida".

## Estados

- Vazio: "Tudo em dia." Filtro sem resultado: "Nada em Precisa de você." com "Ver tudo".
- Carregando: `StatusMessage` "Carregando..." com chips já visíveis. Erro: "Não foi possível carregar seus avisos." + "Tentar de novo". Erro ao agir: o item mantém os botões e mostra "Não deu certo. Tente de novo."
- Sem internet: mostra os itens já baixados e o indicador da spec 00. "Eu compro", "Chegou" e as ações da emergência funcionam no aparelho e ficam "aguardando envio" (spec 15); ações de solicitação mostram "Precisa de internet."
- Lido: texto normal; não lido: título em negrito, marcador e "Não lida". Precisa de você: ícone de relógio e texto "Precisa de você". Atrasado: âmbar, ícone e "Atrasado". Emergência: vermelho, ícone e "Emergência".
- Solicitação vencida ou tomada por outro: "Venceu" / "Este plantão não está mais disponível", sem botão. O pedido de "Me prontifico" sem aprovação vence em 2 dias ou 6 h antes, o que vier primeiro, e o turno continua vago.
- Sem permissão: não existe; a tela mostra só o que o papel recebe.

## Referências e o que adotamos

| App | Ideia | Decisão | Motivo |
|---|---|---|---|
| Gmail | Marcar tudo como lido; negrito para não lido | **Adotar** | Padrão que todos conhecem |
| Slack (Atividade) | Uma lista só para tudo que te menciona | **Adotar** | É o desejo de "ver tudo" num lugar |
| Linear (Caixa) | Ação direta no item; "Desfazer" | **Adotar** | Resolve sem trocar de tela |
| WhatsApp | Bolinha de não lido no menu; sem filtros complicados | **Adotar** (3 chips só) | Pouca informação, nada para aprender |
| Apple Saúde | Convite aparece como aviso e como cartão no app | **Adotar** (vale para convite e plantão) | O aviso e a ação ficam juntos |
| Airbnb host | Pedido com prazo de resposta ("vence em...") | **Adotar** | Evita item esquecido |
| Lotsa Helping Hands | Lembretes antes do compromisso | **Adaptar** (turno: só 1 hora antes) | Muito lembrete cansa |
| Slack/Linear | Filtros por canal, por tipo, notificações customizadas | **Descartar** | Sobrecarga para leigo |
| Apps de agência (Careswitch, HHAeXchange) | Alerta de plantão aberto com aceitar na hora | **Adaptar** (plantão aberto com **Me prontifico** e aprovação) | Fecha vagos mais rápido |

## Fora desta entrega

- Envio real de push, ligação ou SMS da emergência sem resposta e sons (back-end, specs 10 e 15).
- Geração real das notificações e regras de atraso (no simulado o conjunto é fixo e muda só pelas ações).
- Remoção após 30 dias: o simulado só filtra.
- "Registrar agora" do atraso pelo Assistente; sugestão de alteração do plano.

## Pronto quando

- Cada aviso da tabela tem rótulo, ícone, ação e destino certos em `kinds.ts`.
- Confirmar o plantão no Seu José tira o item de "Precisa de você", atualiza o número no menu e deixa o turno "Agendado" em "Minha agenda".
- Aprovar a Joana na Dona Maria cria o turno na Escala e gera `request_answered` para ela.
- O mesmo pedido mostra o mesmo estado na Caixa de entrada e na aba Pessoas de Ficha e família.
- Em 1024px a ação fica ao lado do item, sem painel fixo; em 375px, embaixo no cartão, com 44px ou mais.
- Responder dúvida funciona com teclado virtual aberto, campo e botão visíveis.
- "Marcar tudo como lido" poupa itens "Precisa de você" e a emergência.

## Perguntas em aberto

1. **Familiar recebe "Plano alterado"?** Hoje fora da tabela. *Recomendo:* sim. **Depende do usuário.** (Atraso não vai ao familiar.)
2. **O cuidador vê avisos de família** (quem entrou ou saiu)? *Recomendo:* não, só responsável e familiar.
3. **Turno não encerrado, dúvida e prontificação sem resposta** continuam com reforço, como no planejamento? O contrato não os lista. *Recomendo:* sim.
