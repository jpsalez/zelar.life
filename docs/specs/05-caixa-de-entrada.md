# 05 — Caixa de entrada

- **Rota:** `/caixa-de-entrada` · **Arquivos:** `frontend/src/pages/app/inbox/`
- **Quem usa:** todos, cada um a sua caixa, com o que o papel recebe (tabela da 6.2). Ações: cuidador confirma turno e inicia turno; responsável aprova, responde dúvida e resolve emergência.
- **Planejamento:** seção 6.2 de `docs/planejamento-telas.md` (inclui "Regras de atraso"; "Sons" e "passando mal" são da spec 10)
- **Depende de:** spec 01 (`PageHeader`, `Segmented`, `StatusMessage`, estado do turno no contexto); `hooks/useIsDesktop.ts` (spec 01)

## Intenção

Reunir o que a pessoa precisa saber ou decidir, já com o botão para agir. A ação principal é a do próprio item (Aprovar, Confirmar, Responder...); a emergência vem sempre primeiro.

## Layout

### Celular (base)
`PageHeader` ("Caixa de entrada" + "Marcar tudo como lido"), `Segmented` com Todas, Pendentes (com número), Alertas, Não lidas, e o seletor "Paciente" (Todos, ou um paciente) logo abaixo. Emergência fixada no topo em faixa vermelha com "Ligar 192" e "Ver". Depois, a lista agrupada por dia ("Hoje", "Ontem", data), cada item com: marcador de não lido, ícone do tipo, título, linha de detalhe, paciente e tempo ("há 10 min"), e as ações embaixo, no próprio item (resposta de dúvida: campo + enviar). Tocar no corpo do item marca como lido e abre a tela relacionada. Em celular deitado, os botões continuam no item, sem barra fixa.

### Tablet (600px ou mais)
Coluna de 40rem; mesmos itens, com ações lado a lado na mesma linha.

### Computador (960px ou mais)
Duas colunas: lista à esquerda (24rem), detalhe do item selecionado à direita (fixo). Na lista o item é compacto (título, uma linha, hora), sem botões; no detalhe estão o texto completo, o paciente, o horário, as ações e o botão "Abrir <tela relacionada>". Tocar no item seleciona e marca como lido (não navega). A emergência é selecionada ao entrar, se existir. A faixa vermelha ocupa as duas colunas, no topo. Os filtros ficam no topo da coluna da lista.

## Peças

| Peça | Reutiliza / cria | Arquivo |
|---|---|---|
| `PageHeader`, `Segmented`, `StatusMessage`, `TextField` | reutiliza | `components/` |
| `useIsDesktop` | reutiliza | `hooks/useIsDesktop.ts` |
| Página; estado: filtro, paciente, item selecionado | cria | `InboxPage.tsx` |
| Faixa de emergência | cria | `EmergencyBanner.tsx` |
| Lista agrupada por dia | cria | `InboxList.tsx` |
| Linha do item (marcador, ícone, texto) | cria | `InboxRow.tsx` |
| Ações do item (botões; resposta em texto) | cria | `InboxActions.tsx` |
| Detalhe (computador) | cria | `InboxDetail.tsx` |
| Ícone, rótulo e rota por tipo | cria | `kinds.ts` |
| Estilos | cria | `InboxPage.module.css` e um por componente com estilo próprio |

A rota sai do `ComingSoon` em `App.tsx`. Para o número no menu acompanhar a leitura, `getSummary(patientId).unread` passa a contar o `inbox.ts` e `AppContext` (`useAppContext.ts`) ganha `refreshSummary(): void`, chamado a cada leitura ou resolução.

## Dados

`frontend/src/api/inbox.ts`:

```ts
type InboxKind =
  | 'shift_assigned' | 'shift_changed' | 'shift_reminder'
  | 'volunteer_requested' | 'volunteer_answered' | 'shift_vacant'
  | 'question' | 'question_answered' | 'plan_changed' | 'incident' | 'emergency' | 'invite'
  | 'late_medication' | 'late_routine' | 'late_vitals' | 'late_shift_start' | 'late_shift_end'
  | 'late_shift_confirmation' | 'late_volunteer_approval' | 'late_question' | 'late_group'
type InboxAction = 'confirm' | 'decline' | 'start_shift' | 'approve' | 'reject' | 'volunteer'
  | 'reply' | 'view_change' | 'call_emergency' | 'accept_invite' | 'resolve'
type InboxItem = {
  id: string; patientId: string; kind: InboxKind
  title: string; detail: string; createdAt: string; read: boolean
  pending: boolean // exige ação; só sai ao resolver
  alert: boolean
  actions: InboxAction[]; link: string
  outcome?: string // "Aprovado às 10:02", "Feito com atraso (08:40)"
}
type InboxFilter = 'all' | 'unread' | 'pending' | 'alerts'

getInbox(filter: InboxFilter, patientId?: string): Promise<InboxItem[]> // emergência não resolvida primeiro; lidos há mais de 30 dias não vêm
getPendingCount(): Promise<number>
markRead(itemId: string): Promise<void>
markAllRead(patientId?: string): Promise<void>
performAction(itemId: string, action: InboxAction, text?: string): Promise<InboxItem> // devolve o item com outcome e pending false
```

Exemplo, coerente com 04 e 03: para Dona Maria (usuário responsável) "Joana se prontificou: hoje 18:00–22:00" (Aprovar/Recusar), "Dúvida da Joana: Pode dar dipirona agora?" (Responder), "Metformina das 12:00 atrasada" (`late_medication`, pendente, sem botão), "Recusou almoço 3 dias seguidos" (alerta, lido), "Plano alterado: Losartana passou para 2 por dia" (ontem, Ver mudança). Para Seu José (usuário cuidador): "Turno atribuído: hoje 20:00–08:00" (Confirmar, Não posso), "Lembrete: seu turno começa em 1 hora" (Iniciar turno), "Horário ficou vago: sáb 18:00–22:00" (Me prontifico). Uma emergência fixada, para teste, em Dona Maria: "Queda registrada às 14:10" (Ligar 192, Ver).

## Interações

- Filtros: Todas; Não lidas; Pendentes (só `pending`); Alertas (`alert`). O filtro de paciente vale para todos. O número em "Pendentes" não muda com os outros filtros.
- Tocar no item: `markRead` e, no celular e tablet, navega para `link` (Tarefas, Escala, Plano, Diário...); no computador, seleciona. Botões de ação não navegam.
- Ação com um toque: `performAction`; o item vira o resultado ("Aprovado às 10:02"), sai de Pendentes e mostra Desfazer por 6 s só para ações reversíveis (Confirmar, Aprovar, Recusar). Responder: campo + enviar; vazio não envia; Enter envia.
- "Ligar 192" é link `tel:192`. "Iniciar turno" chama a função do estado de turno do contexto (spec 01) e então resolve o item. Atraso resolvido ao registrar vira "Feito com atraso (08:40)", sem ação do usuário.
- Vários atrasos viram um item `late_group` ("3 itens atrasados") que abre as Tarefas.
- Emergência só sai por "Resolvida" (`resolve`) e não pode ser silenciada nem marcada como lida em massa.
- "Marcar tudo como lido" não afeta pendentes nem emergência.
- Teclado: Tab percorre filtros, itens e ações; no computador ↑/↓ muda o item selecionado; Enter abre a tela relacionada. Marcador de não lido tem texto escondido "Não lida".

## Estados

- Vazio (todas): "Tudo em dia ✓". Filtro sem resultado: "Nada em [Pendentes]." com "Ver todas".
- Carregando: `StatusMessage` "Carregando..." com os filtros já visíveis. Erro: "Não foi possível carregar suas notificações." + "Tentar de novo". Erro ao agir: o item mantém os botões e mostra "Não deu certo. Tente de novo."
- Item lido: texto normal; não lido: título em negrito, marcador azul e "Não lida". Pendente: ícone de relógio e "Precisa de você". Atrasado: âmbar, ícone e texto "Atrasado". Emergência: vermelho, ícone e texto "Emergência".
- Sem permissão: não existe; a tela só mostra o que o papel recebe.

## Fora desta entrega

- Push do navegador e silenciar por tipo (e sons): back-end e spec 10; "Estou vendo" e tela cheia de passando mal.
- Geração real das notificações e das regras de atraso (horários, +30 min, "Se não tem ninguém em turno"): no simulado o conjunto é fixo e muda só pelas ações da tela.
- Remoção após 30 dias: o simulado só filtra.
- "Registrar agora" do atraso no Assistente (spec 02); sugestão de alteração do plano.
- Convite e papel alterado: o botão Aceitar só marca o item como resolvido (a tela Pessoas, spec 11, não existe).

## Pronto quando

- Cada tipo da tabela 6.2 e cada tipo de atraso tem rótulo, ícone, ação e destino certos em `kinds.ts`.
- Aprovar a Joana, confirmar o turno, responder a dúvida e "Não posso" tiram o item de Pendentes e atualizam o número no menu.
- Filtros e seletor de paciente combinam entre si; "Marcar tudo como lido" poupa pendentes e emergência.
- Em 1024px a lista fica à esquerda e o detalhe à direita, sem navegar ao tocar; em 375px as ações ficam no próprio item.
- Responder dúvida funciona com teclado virtual aberto, com campo e botão visíveis.
- Cada estado do item se distingue por ícone e texto, não só por cor.

## Perguntas em aberto

1. Atrasos entram no filtro Alertas, ou só em Pendentes? A 6.2 diz que Alertas substitui a antiga tela (ocorrências, padrões, emergências) e que atrasos são pendentes.
2. Quem marca a emergência como "Resolvida" (qualquer familiar, só o responsável)? E ela some para todos?
3. "Aceitar" convite ou papel alterado: o que acontece aqui, já que a tela de pessoas é outra? Esta spec só marca como resolvido.
4. "Ver" da emergência e "Ver mudança" do plano: abrem Diário e Plano (Histórico) respectivamente?
5. "Recusar" uma prontificação pede motivo ou só um toque?
