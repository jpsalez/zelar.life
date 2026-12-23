# 08 — Pessoas e acesso

> Reescrita em 23/12/2026 (visual: paleta W1 do `CLAUDE.md`). Decisões novas do usuário: o cuidador responde aqui aos pedidos de cuidado e de plantão, e o plantão entra na agenda (spec 04).
>
> Revista em 23/12/2026 pelo `docs/contrato-de-regras.md`: papéis acumuláveis, convite de uso único, último responsável, familiar que cuida e plantão por escala direta ou "Me prontifico" (spec 04).

- **Rota:** `/pessoas` · **Arquivos:** `frontend/src/pages/app/people/`
- **Quem usa:** Responsável convida, escala, aprova "me prontifico", edita papéis e remove. Cuidador **aceita ou recusa convites**, responde **Confirmar** ou **Não posso** aos plantões e vê quem ajuda no cuidado. Familiar vê a equipe.
- **Planejamento:** seção 6.10 de `docs/planejamento-telas.md` (e 2.1, 2.5, 3). Esta spec muda a 6.10 e a tabela de menu da seção 5: o cuidador passa a ter "Pessoas e acesso".
- **Depende de:** spec 00 e `CLAUDE.md`; spec 04 (turno vinculado); spec 05 (os avisos chegam lá); componentes `Sheet`, `PageHeader`, `ChoiceGroup`, `StatusMessage`, `TextField`, `FormError`.

## Intenção

Responsável: chamar quem ajuda e combinar plantão com um passo só. Cuidador: ver o que pediram a ele e responder: **Aceitar** ou **Recusar** o convite, **Confirmar** ou **Não posso** no plantão. O plantão confirmado fica "Agendado" na "Minha agenda" dele e na Escala do paciente.

## Quem faz o quê

| Ação | Responsável | Cuidador | Familiar |
|---|---|---|---|
| Ver a equipe do paciente (nome, relação, Ligar) | sim | sim | sim |
| Ver o "Próximo turno" das pessoas | sim | **não** (só o dele) | sim |
| Convidar pessoa, com ou sem plantão | sim | | |
| Aceitar ou recusar convite de cuidado | | sim | |
| Confirmar plantão ou "Não posso" | | sim | |
| Aprovar ou recusar "me prontifico" | sim | | |
| Mudar papéis, remover acesso | sim | | |
| "Sair do cuidado" (do paciente) | sim (se houver outro responsável) | sim | sim |

- Uma conta por pessoa; os papéis são por paciente e acumulam. Vale a soma das permissões, conferidas no servidor em cada operação.
- Pode haver vários responsáveis. O último não sai sem transferir o papel ou excluir o paciente (spec 09).
- O familiar registra cuidado, mas não inicia turno. Familiar que cuida recebe os dois papéis (Familiar e Cuidador).
- Quem perde o acesso não lê mais nada; os registros que fez continuam com o nome.

## Layout

### Celular (base)
Topo: botão de menu rosado, "Pessoas e acesso". Conteúdo em seções, na ordem:

1. **Precisa de você** (só se houver solicitação para a pessoa). Um cartão por solicitação, com o texto em linguagem simples ("Carla convidou você para cuidar da Dona Maria", "Plantão: sáb 20 dez, 18:00 às 22:00") e dois botões lado a lado, o principal azul-escuro e o outro em contorno de 2px: **Aceitar**/**Recusar** no convite, **Confirmar**/**Não posso** no plantão. No convite, embaixo, em `--ink-soft`: "Vence em 7 dias".
2. **Quem ajuda no cuidado**: linhas separadas por filete, iniciais em círculo rosado, nome, "Filha · Cuidadora" e, à direita, o botão **Ligar** (círculo rosado, 44px). Toque na linha abre o detalhe em folha de baixo.
3. **Convites enviados** (só responsável): linhas com "Reenviar" e "Cancelar".

Responsável: botão principal **Convidar pessoa** fixo embaixo, acima do menu. Para o cuidador não há botão fixo: a ação dele está dentro do cartão.

### Tablet (600px ou mais)
Coluna de 40rem. **Convidar pessoa** vai para o topo, à direita. Detalhe e convite abrem em diálogo centralizado.

### Computador (960px ou mais)
Centro em duas colunas: à esquerda a lista (equipe, convites); à direita o detalhe da pessoa selecionada, sem abrir painel. "Precisa de você" fica no topo da coluna da esquerda, em cartões de fundo rosado. Convite abre em diálogo (cartão flutuante). Para quem não é responsável o detalhe é só leitura.

### Detalhe da pessoa
Nome grande, relação, telefone com **Ligar**, papéis em texto (responsável vê caixas de marcar com a frase de cada papel) e, só para responsável e familiar, os próximos turnos da pessoa. No fim, "Remover acesso" em texto sublinhado (só responsável).

### Convite (folha ou diálogo)
Campos: nome, relação (lista), contato (telefone **ou** e-mail), papéis (ao menos um). Se o papel inclui Cuidador, aparece o botão de texto **Já combinar um plantão** que abre o formulário de turno da Escala (spec 04) dentro do mesmo convite. Depois, "Enviar por" (`ChoiceGroup`: WhatsApp, E-mail, Copiar link) e a prévia da mensagem em texto. Botão: **Enviar convite**.

## Fluxos principais

**A. Convite de cuidado, com plantão**
1. Responsável toca em **Convidar pessoa**, preenche, marca "Cuidador", toca **Já combinar um plantão** e escolhe dia, hora e repetição. O turno nasce "Aguardando confirmação".
2. **Enviar convite**. O convite aparece em "Convites enviados" ("Enviado agora, vence em 7 dias").
3. Se a pessoa já tem conta: ela recebe item na Caixa de entrada e o cartão "Precisa de você" em Pessoas. Se não tem: abre o link `/convite/:code`, cria conta e cai direto no cartão. O convite vale 7 dias, é de uso único e vale para a conta que abrir o link, seja o contato e-mail ou telefone.
4. Cuidador toca **Aceitar**: vira cuidador do paciente e o plantão combinado aparece como cartão com **Confirmar** e **Não posso**. Confirmado, fica "Agendado".
5. Responsável recebe na Caixa de entrada "Joana aceitou o convite".
6. **Recusar**: sem pergunta de motivo (campo opcional "Quer avisar por quê?" na mesma folha, pulável). O turno combinado volta a vago e o responsável é avisado.

**B. Plantão para quem já cuida (escala direta)**
Responsável, na Escala, cria o turno para uma cuidadora: ele fica "Aguardando confirmação" e ela recebe o cartão com **Confirmar** e **Não posso** (avisos 24 h e 12 h antes, spec 05).

**C. "Me prontifico" (cuidador pede um plantão vago)**
Cuidador toca **Me prontifico** num plantão aberto (spec 04). O responsável vê o cartão "Precisa de você" com **Aprovar** e **Recusar**; até a aprovação o horário não conta como coberto. Sem aprovação, o pedido vence em 2 dias ou 6 h antes do início, o que vier primeiro, e o turno continua vago. Aprovado: turno vai para a agenda do cuidador e a Escala; o cuidador é avisado.

**D. "Não posso"**
Cuidador toca **Não posso** e confirma (spec 04). O turno volta a vago e o responsável é avisado, sem aprovação. O horário vago aparece sozinho aos cuidadores do paciente para **Me prontifico**, sem o responsável precisar oferecer.

**E. Mudar papéis e remover** (inalterado em essência)
"Salvar papéis" abre confirmação curta; se a pessoa perde o papel Cuidador, lista os turnos que ficam vagos. "Remover acesso" lista os turnos futuros que ficam sem ninguém e diz "Os registros antigos continuam com o nome dela." Último responsável não pode sair nem ser removido: "Sempre precisa haver um familiar responsável. Passe o papel a outra pessoa ou exclua o paciente."

## Peças

| Peça | Reutiliza ou cria | Arquivo |
|---|---|---|
| `Sheet`, `PageHeader`, `ChoiceGroup`, `StatusMessage`, `TextField`, `FormError` | reutiliza | `src/components/` |
| Formulário de turno da Escala dentro do convite | reutiliza | `pages/app/schedule/ShiftForm.tsx` |
| Página (listas + detalhe) | cria | `PeoplePage.tsx` |
| Cartão de solicitação (Aceitar/Recusar ou Aprovar/Recusar) | cria; o mesmo cartão é usado na Caixa de entrada | `RequestCard.tsx` |
| Linha de pessoa | cria | `MemberRow.tsx` |
| Detalhe e edição de papéis | cria | `MemberDetail.tsx` |
| Caixas de papéis com frase | cria | `RoleCheckboxes.tsx` |
| Convite com prévia | cria | `InviteSheet.tsx` |
| Convites enviados | cria | `SentInvites.tsx` |
| Confirmação de remoção | cria | `RemoveMemberSheet.tsx` |

Frases dos papéis: Cuidador, "Faz plantões e registra o cuidado"; Familiar responsável, "Monta a escala, edita o plano e convida pessoas"; Familiar, "Acompanha o dia, registra o cuidado e gera relatórios".

`navigation.ts`: o cuidador ganha `SCREENS.people` no menu (depois da Caixa de entrada).

## Dados

`frontend/src/api/people.ts`:

```ts
import type { Role } from './care.ts'
export type Member = {
  id: string; name: string; relation: string; phone: string; roles: Role[]
  nextShift?: string // só para responsável e familiar
  isYou: boolean
}
export type Invitation = {
  id: string; name: string; relation: string; roles: Role[]
  contact: string; sentAt: string; expiresAt: string; code: string
  shiftRequestId?: string // convite com plantão
}
export type InviteInput = {
  name: string; relation: string; contact: string; roles: Role[]
  shift?: ShiftInput // "Já combinar um plantão"
}
export type VacatedShift = { id: string; label: string } // "sáb 20 dez, 08:00–14:00"

listMembers(patientId: string): Promise<Member[]>
listInvitations(patientId: string): Promise<Invitation[]>
createInvitation(patientId: string, input: InviteInput): Promise<Invitation>
resendInvitation(patientId: string, id: string): Promise<Invitation> // vence em 7 dias
cancelInvitation(patientId: string, id: string): Promise<void>
updateMemberRoles(patientId: string, memberId: string, roles: Role[]): Promise<VacatedShift[]>
removeMember(patientId: string, memberId: string): Promise<VacatedShift[]>
```

Solicitações vivem em `frontend/src/api/schedule.ts` (spec 04), porque envolvem turno:

```ts
type RequestKind = 'care_invite' | 'volunteer' // escala direta não é solicitação: confirmShift e declineShift (spec 04)
type RequestStatus = 'pending' | 'accepted' | 'declined' | 'canceled' | 'expired'
type ShiftRequest = {
  id: string; patientId: string; kind: RequestKind; status: RequestStatus
  from: string // quem pediu ("Carla")
  to: string | 'responsible' // quem decide: um cuidador ou o responsável
  start?: string; end?: string; repeat?: Repeat // o plantão, se houver
  createdAt: string; expiresAt: string; note?: string
}
listRequests(): Promise<ShiftRequest[]> // as pendentes da pessoa, em todos os pacientes
answerRequest(requestId: string, accept: boolean, note?: string): Promise<ShiftRequest> // aceita/aprova ou recusa
cancelRequest(requestId: string): Promise<void> // Desfazer, ou quem pediu desiste
```

`answerRequest` com `accept: true` em `care_invite` cria o vínculo (paciente entra em `getPatients()` da pessoa) e, se houver plantão, cria o `Shift` "Aguardando confirmação"; em `volunteer` cria o `Shift` "Agendado". Tudo gera item na Caixa de entrada de quem pediu (`inbox.ts`).

Exemplo: Dona Maria (usuário responsável): Carla Souza (você, Filha, Familiar responsável), Ana Souza (Filha, Familiar + Cuidador), Joana Silva (Cuidadora, Cuidador); convite para Pedro (Neto, Familiar, vence em 5 dias); "Marta se prontificou: hoje 18:00–22:00" (Aprovar/Recusar). Seu José (usuário cuidador): "Plantão: sáb 18:00–22:00" (Confirmar/Não posso) e a equipe em leitura (Rui, Carla), sem "Próximo turno" dos outros.

## Interações

- **Aceitar/Aprovar:** um toque, sem confirmação; aviso com **Desfazer** por 6 s (`cancelRequest`). **Recusar:** um toque, abre a folha curta "Quer avisar por quê?" com campo opcional e **Recusar**. **Confirmar** e **Não posso** seguem a spec 04 ("Não posso" pede confirmação curta).
- Convite: nome vazio, "Escreva o nome."; sem contato, "Escreva o telefone ou o e-mail."; sem papel, "Escolha ao menos um papel." WhatsApp abre `wa.me/<telefone>?text=...`; E-mail abre `mailto:`; "Copiar link" usa `navigator.clipboard` e mostra "Link copiado" por 3 s.
- Reenviar renova a validade para 7 dias ("Convite reenviado"). Cancelar convite pede confirmação em linha.
- Teclado: linhas e cartões são botões ou têm botões na ordem de leitura (texto, ação principal, a outra); Enter abre; Esc fecha folha; o foco volta ao item ao fechar. Cada **Ligar** tem `aria-label` com o nome.

## Estados

- Sem internet: a equipe fica só para leitura; convidar, aceitar, aprovar, mudar papéis e remover mostram "Precisa de internet." (spec 00). O que a pessoa registrou antes de perder o acesso é aceito, e os dados do aparelho são apagados na reconexão (spec 15).
- Sem solicitação: a seção "Precisa de você" não aparece.
- Só o responsável na equipe: "Convide quem ajuda no cuidado." e o botão.
- Carregando: `StatusMessage` "Carregando a equipe…". Erro: "Não deu para carregar. [Tentar de novo]". Erro ao responder: o cartão mantém os botões e mostra "Não deu certo. Tente de novo."
- Solicitação vencida: o cartão muda para "Venceu há 1 dia" e só mostra "Ok" (cuidador) ou **Reenviar** (responsável).
- Plantão que já foi tomado por outro ou cancelado antes da resposta: "Este plantão não está mais disponível." e só "Ok".
- Sem permissão: cuidador e familiar não veem Convidar, Remover nem caixas de papéis; o detalhe diz "Só o familiar responsável muda papéis e acessos."
- Sucesso: "Plantão confirmado." / "Convite enviado" / "Joana aprovada", sempre com **Desfazer** quando reversível.

## Referências e o que adotamos

| App | Ideia | Decisão | Motivo |
|---|---|---|---|
| Google Calendar | Convite com resposta própria (aceitar, recusar) | **Adotar**, só duas respostas (sem "talvez") | Todo leigo conhece; dois botões, sem dúvida |
| Apple Saúde (compartilhar) | O dono envia, quem recebe escolhe aceitar; o remetente é avisado | **Adotar** | Controle fica com o cuidador; responsável sabe o resultado |
| Airbnb (anfitrião) | Pedido pendente com prazo de resposta | **Adotar** (convite vence em 7 dias; pedido de "Me prontifico", em 2 dias ou 6 h antes) | Evita turno parado e dá clareza |
| Caring Village | Aba por pessoa cuidada; voluntário pega tarefa | **Adaptar** | Aqui só turnos; a tarefa livre é a tarefa avulsa (spec 13) |
| Lotsa Helping Hands | Voluntários se inscrevem e recebem lembretes | **Adaptar** | "Me prontifico" com aprovação; lembretes na Caixa de entrada |
| Jointly | Círculo com papéis | **Descartar** a conversa privada e o círculo aberto | O Mural (spec 14) cobre o recado do grupo |
| Careswitch, HHAeXchange (agências) | Plantão aberto aparece como oferta; aceito entra na agenda | **Adaptar** (fluxo C: com aprovação) | Mantém o controle do responsável |
| Notion | Convite por link com papel definido | **Adotar** (Copiar link) | Funciona para quem não tem conta |
| Cariloop, Papa, Honor | Acompanhante contratado pelo app | **Descartar** | Marketplace está fora do escopo |

Fontes: páginas de ajuda e lojas de aplicativos de Lotsa Helping Hands, Caring Village, Jointly, Careswitch, HHAeXchange, When I Work e Apple Saúde, consultadas em 23/12/2026. Não achamos app brasileiro com fluxo equivalente; a decisão se apoia nos apps acima.

## Fora desta entrega

- Envio real por WhatsApp e e-mail; push (back-end e spec 10).
- Marketplace de cuidadores e pagamento.
- Acesso temporário (continua para depois).
- Convite pelo Assistente (spec 11).
- A lista "Meus pacientes" do cuidador é da tela Paciente (spec 09); aqui só aparece o vínculo.

## Pronto quando

- Seu José (cuidador) vê o cartão "Rui convidou você para um plantão", toca **Confirmar** e o turno fica "Agendado" em "Minha agenda" e na Escala do Seu José para o responsável.
- **Não posso** devolve o turno a vago e gera aviso ao responsável.
- Dona Maria (responsável) convida alguém com plantão, vê o convite em "Convites enviados" e, depois da resposta, o turno muda de "Aguardando confirmação" para "Agendado".
- O responsável aprova "Marta se prontificou" e o turno entra na Escala e na agenda de Marta.
- O cuidador não vê "Próximo turno" de ninguém e não vê botões de edição.
- Em 1024px o detalhe fica à direita e muda ao tocar em outra pessoa; em 375px os botões ficam no cartão, com 44px ou mais.
- Remover Joana lista os turnos que ficam vagos antes de confirmar; remover o último responsável é impossível.

## Perguntas em aberto

1. **Opções de "relação":** lista fixa (Filho, Filha, Neto, Esposo, Cuidador contratado, Outro) ou texto livre? *Recomendo:* lista fixa com "Outro", mais fácil para leigo.
2. **Pessoa com dois papéis (Ana: Familiar + Cuidador):** vê a Escala do paciente e a "Minha agenda" na mesma tela com um seletor? *Recomendo:* sim, `Segmented` "Minha agenda | Do paciente" (mesma pergunta da spec 04).
3. **Aceitar um convite com plantão combinado já confirma o plantão?** Aqui não: ele ainda pede **Confirmar**.
