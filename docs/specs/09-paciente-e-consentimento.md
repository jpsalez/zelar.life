# 09 — Escolher paciente, Ficha e Família e cuidadores

> Revista em 23/12/2026 pelo `docs/contrato-de-regras.md`: IA e fotos opcionais, qualidade de quem consente, papéis acumuláveis, exclusão em 7 dias, convite de uso único, último responsável, familiar que cuida e plantão por escala direta ou "Me prontifico" (spec 04).
>
> **23/12/2026, decisão do usuário:** a antiga "Ficha e família" virou **duas telas, sem abas**: **Ficha** e **Família e cuidadores**, cada uma com o seu item de menu. Consentimento, baixar e excluir ficam em **Privacidade e dados**, aberta por um link no fim da Ficha. Escolher quem cuidar ou olhar é outra tela, "Escolher paciente". O conteúdo da antiga spec 08 está aqui. Convite e cadastro por convite continuam.

- **Rotas:** `/pacientes` (Escolher paciente), `/pacientes/novo` (cadastro), `/ficha`, `/ficha/dados` (Privacidade e dados) e `/familia` (do paciente escolhido), `/convite/:code` (cadastro por convite) · **Arquivos:** `frontend/src/pages/app/patients/` e `patient/`
- **Quem usa:** todos os papéis (tabela abaixo). Responsável edita a ficha, convida, escala, aprova "me prontifico", edita papéis, remove e cuida do consentimento. Cuidador vê os pacientes que cuida e a ficha de leitura, **aceita ou recusa convites** e responde **Confirmar** ou **Não posso** aos plantões. Familiar vê a ficha de leitura e a equipe.
- **Planejamento:** seções 6.10 e 6.11 de `docs/planejamento-telas.md` (e 2.1, 2.5, 3). **Esta spec muda as duas** e a seção 5 (itens de menu "Ficha" e "Família e cuidadores" para todos os papéis).
- **Depende de:** spec 00 (casca móvel) e `CLAUDE.md`; spec 03 (plano resumido); spec 04 (turno vinculado, quem cuida de quem); spec 05 (os avisos chegam lá); `Sheet`, `PageHeader`, `ChoiceGroup`, `StatusMessage`, `TextField`, `FormError`

## Intenção

Um lugar só para o paciente e quem cuida dele. Para o Cuidador, ver **quem ele cuida**, abrir a ficha com o que precisa saber (alergias, condições, contatos, plano resumido, rotina) e responder ao que pediram a ele. Para o Responsável, guardar os dados fixos, chamar quem ajuda, combinar plantão com um passo só e cuidar do consentimento LGPD. O plantão confirmado fica "Agendado" na "Minha agenda" do cuidador e na Escala do paciente.

Ação principal: **Vou cuidar agora** ou **Só olhar** (Escolher paciente); **Editar** em cada bloco (Ficha, responsável); **Convidar pessoa** (Família e cuidadores, responsável); **Confirmar consentimento** (cadastro).

## Quem usa e permissões

**Ficha** e **Família e cuidadores** para todos; **Privacidade e dados** só para o Responsável.

| Tela | O que | Cuidador | Familiar responsável | Familiar |
|---|---|:---:|:---:|:---:|
| — | Escolher paciente | os que cuida (têm vínculo ativo) | os seus | os seus |
| — | Cadastrar paciente | | sim | |
| Ficha | Identificação, saúde (alergias, condições, mobilidade), "Jeito dela" | ler | editar | ler |
| Ficha | Endereço e plano de saúde | ler | editar | ler |
| Ficha | Contatos (família, médico, 192) | ler e ligar | editar | ler e ligar |
| Ficha | Plano resumido (hoje, remédios, cuidados) | ler | ler (edita em Plano) | ler |
| Ficha | Rotina (acordar e sono) | ler | editar | ler |
| Ficha | Horários de refeição (vêm do Plano) | ler | ler (edita em Plano) | ler |
| Ficha | Cobertura necessária | | editar | ler |
| Família e cuidadores | Ver a equipe do paciente (nome, relação, Ligar) | sim | sim | sim |
| Família e cuidadores | Ver o "Próximo turno" das pessoas | **não** (só o dele) | sim | sim |
| Família e cuidadores | Convidar pessoa, com ou sem plantão | | sim | |
| Família e cuidadores | Aceitar ou recusar convite de cuidado | sim | | |
| Família e cuidadores | Confirmar plantão ou "Não posso" | sim | | |
| Família e cuidadores | Aprovar ou recusar "me prontifico" | | sim | |
| Família e cuidadores | Mudar papéis, remover acesso | | sim | |
| Família e cuidadores | "Sair do cuidado" (do paciente) | sim | sim (se houver outro responsável) | sim |
| Privacidade e dados | Consentimento; ligar e desligar a IA | | sim | |
| Privacidade e dados | Baixar todos os dados, excluir paciente | | sim | |
| Privacidade e dados | Revogar consentimento; ver a auditoria | | sim | |

- Uma conta por pessoa; os papéis são por paciente e **acumulam**: vale a soma das permissões, conferidas no servidor em cada operação.
- Pode haver vários responsáveis. O último não sai sem transferir o papel ou excluir o paciente.
- O familiar registra cuidado e pode iniciar turno quando for cuidar. Para entrar na escala, precisa também do papel de Cuidador.
- O vínculo do Cuidador nasce ao aceitar um convite ou um plantão. Quem perde o acesso não lê mais nada, e o paciente some da lista na hora; os registros que fez continuam com o nome.
- **Só cuidador não vê** dados financeiros, o relatório nem as perguntas ao médico. O endereço aparece porque é preciso na emergência.
- Dados editáveis por um papel viram leitura nos outros; **nunca** aparece botão desabilitado para quem não pode editar, simplesmente não aparece.

## Layout

### Celular (base)
Casca móvel (spec 00).

**Escolher paciente** (`/pacientes`): é onde o app abre no celular depois do login e onde se troca de paciente. Um cartão por paciente, em uma coluna: nome, idade, "Você é [papel]", situação com ícone ("Vendo agora", "Em turno desde 14:00", "Próximo: hoje 18:00"), etiqueta "Alergia" quando houver e **Ver ficha**. Botões:

- Sem turno: **Vou cuidar agora** (inicia o turno e abre Tarefas) e **Só olhar** (abre Tarefas sem iniciar).
- No paciente do turno: **Continuar** e **Encerrar turno** (pede confirmação, spec 06).
- Nos demais, durante um turno: só **Só olhar**, com "Encerre o turno atual para cuidar."

No fim, para quem pode cadastrar, **Adicionar familiar** (`/pacientes/novo`).

**Ficha** (`/ficha`) e **Família e cuidadores** (`/familia`) mostram o paciente escolhido; para trocar, "Trocar paciente" no menu. Cada uma tem o seu título na página. Cada bloco é uma sequência de linhas com rótulo em `--ink-soft` acima do valor, sem tabela.

#### Ficha
Nome por extenso, idade e foto de 6rem. No fim, só para o responsável, o link discreto **Privacidade e dados**.

Seções na mesma página, nesta ordem:

- **Resumo:** faixa de alergias no topo (ícone, a palavra "Alergia", valor; se não houver: "Nenhuma alergia informada." em texto normal), condições, mobilidade, "Jeito dela" (gostos, o que acalma; é a memória que a IA usa sobre o paciente, visível, editável e apagável pelo responsável), próximos 3 itens do plano de hoje, botão secundário **Ver o plano de hoje** (vai a Tarefas).
- **Saúde:** condições, alergias, mobilidade, remédios de uso contínuo (nome e horários, só leitura, vindos do Plano), plano de saúde.
- **Cuidado:** rotina da pessoa (acorda e sono; as refeições aparecem como estão no Plano, só leitura), cobertura necessária (janelas de dias e horários), cuidados importantes do plano (banho, mudança de posição) em lista curta.
- **Contatos** (só aqui se editam, como o plano de saúde): família e responsável, médico, farmácia, plano de saúde, 192 e endereço ("Endereço para informar ao 192"); cada contato com botão **Ligar** de 44px (`tel:`).

No Responsável, cada bloco tem o botão de texto **Editar** (44px) à direita do título; abre folha só com os campos do bloco e **Salvar** fixo. No Cuidador e no Familiar não existe.

#### Família e cuidadores
Conteúdo em seções, na ordem:

1. **Precisa de você** (só se houver solicitação para a pessoa). Um cartão por solicitação, com o texto em linguagem simples ("Carla convidou você para cuidar da Dona Maria", "Plantão: sáb 20 dez, 18:00 às 22:00") e dois botões lado a lado, o principal azul-escuro e o outro em contorno de 2px: **Aceitar**/**Recusar** no convite, **Confirmar**/**Não posso** no plantão. No convite, embaixo, em `--ink-soft`: "Vence em 7 dias".
2. **Quem ajuda no cuidado**: linhas separadas por filete, iniciais em círculo rosado, nome, "Filha · Cuidadora" e, à direita, o botão **Ligar** (círculo rosado, 44px). Toque na linha abre o detalhe em folha de baixo.
3. **Convites enviados** (só responsável): linhas com "Reenviar" e "Cancelar".

Responsável: botão principal **Convidar pessoa** fixo embaixo, acima do menu. Para o cuidador não há botão fixo: a ação dele está dentro do cartão.

"Precisa de você" mostra as solicitações pendentes da pessoa em todos os pacientes. Quem ainda não tem vínculo com nenhum paciente vê esses cartões na própria tela, acima do texto de vazio.

**Detalhe da pessoa:** Nome grande, relação, telefone com **Ligar**, papéis em texto (responsável vê caixas de marcar com a frase de cada papel) e, só para responsável e familiar, os próximos turnos da pessoa. No fim, "Remover acesso" em texto sublinhado (só responsável).

**Convite (folha ou diálogo):** Campos: nome, relação (lista), contato (telefone **ou** e-mail), papéis (ao menos um). Se o papel inclui Cuidador, aparece o botão de texto **Já combinar um plantão** que abre o formulário de turno da Escala (spec 04) dentro do mesmo convite. Depois, "Enviar por" (`ChoiceGroup`: WhatsApp, E-mail, Copiar link) e a prévia da mensagem em texto. Botão: **Enviar convite**.

#### Privacidade e dados (`/ficha/dados`, só responsável)
Tem **Voltar à ficha** no alto. Os outros papéis que abrirem a rota voltam para a Ficha.

- **Consentimento:** resumo do que é guardado, quem consentiu, quando, versão do texto e os três direitos; ligar e desligar IA e Fotos.
- **Revogar consentimento** (abaixo).
- **Auditoria:** lista, só de leitura, de acessos à ficha, edições e ações da IA (quem, quando, o quê).
- **Baixar todos os dados**.
- **Excluir paciente**.

### Tablet (600px ou mais)
Coluna de 40rem; rótulo e valor lado a lado (rótulo em 10rem). **Convidar pessoa** vai para o topo, à direita. Folhas, detalhe da pessoa e convite viram diálogo centralizado de 32rem.

### Computador (1000px ou mais)
Escolher paciente, Ficha e Família e cuidadores são telas separadas, em coluna de 44rem; não há lista de pacientes ao lado da ficha. A troca é pelo seletor da barra de cima. Editar e convite abrem em diálogo (cartão flutuante). Privacidade e dados abre como página, sem diálogo.

Em Família e cuidadores o centro se divide: à esquerda a equipe e os convites, com "Precisa de você" no topo em cartões de fundo rosado; à direita o detalhe da pessoa selecionada, sem abrir painel. Para quem não é responsável o detalhe é só leitura.

### Cadastro novo (`/pacientes/novo`, só responsável)
Três passos numerados no topo ("1 Dados · 2 Consentimento · 3 Plano"), uma tela por passo; celular com **Continuar** fixo no rodapé; computador em coluna de 36rem centralizada. Passo 3: "Agora monte o plano de cuidados." com **Montar o plano** (vai a `/plano`).

## Peças

| Peça | Reutiliza ou cria | Arquivo |
|---|---|---|
| Escolher paciente | cria | `patients/ChoosePatient.tsx` |
| Ficha | cria | `FilePage.tsx` |
| Título e aviso de exclusão | cria | `PageHead.tsx` |
| Bloco com título e Editar | cria | `ProfileSection.tsx` |
| Formulários dos blocos | cria | `ProfileForms.tsx` |
| Contatos com Ligar | cria | `ContactList.tsx` |
| Privacidade e dados: consentimento, baixar, excluir | cria | `DataPage.tsx` |
| Escolha de quem consente | cria sobre `ChoiceGroup` | `ConsentForm.tsx` |
| Excluir paciente | cria | `DeletePatientSheet.tsx` |
| Cadastro em passos | cria | `NewPatient.tsx` |
| Formulário de turno da Escala dentro do convite | reutiliza | `pages/app/schedule/ShiftForm.tsx` |
| Família e cuidadores (listas + detalhe) | cria | `CarePage.tsx` |
| Cartão de solicitação (Aceitar/Recusar ou Aprovar/Recusar) | cria; o mesmo cartão é usado na Caixa de entrada | `RequestCard.tsx` |
| Linha de pessoa | cria | `MemberRow.tsx` |
| Detalhe e edição de papéis | cria | `MemberDetail.tsx` |
| Caixas de papéis com frase | cria | `RoleCheckboxes.tsx` |
| Convite com prévia | cria | `InviteSheet.tsx` |
| Convites enviados | cria | `SentInvites.tsx` |
| Confirmação de remoção | cria | `RemoveMemberSheet.tsx` |
| `Sheet`, `PageHeader`, `ChoiceGroup`, `StatusMessage`, `TextField`, `FormError` | reutiliza | `src/components/` |

Frases dos papéis: Cuidador, "Faz plantões e registra o cuidado"; Familiar responsável, "Monta a escala, edita o plano e convida pessoas"; Familiar, "Acompanha o dia, registra o cuidado e gera relatórios".

`navigation.ts`: itens "Ficha" (`/ficha`) e "Família e cuidadores" (`/familia`), para todos os papéis, e "Trocar paciente" (`/pacientes`) no topo do menu. Não há item "Pessoas".

## Fluxo passo a passo

**Cuidador**
1. Depois do login cai em "Escolher paciente": cartões com situação do turno e alergia.
2. Toca **Vou cuidar agora** (começa o turno) ou **Só olhar**; os dois abrem Tarefas.
3. Para ver alergias, saúde e contatos, abre **Ficha** no menu ou **Ver ficha** no cartão.
4. Para trocar de paciente, **Trocar paciente** no menu volta a "Escolher paciente".

**Responsável**
1. Mesma tela, mais **Adicionar familiar**.
2. Na ficha, **Editar** em cada bloco, **Salvar**; o bloco mostra o novo valor e "Salvo" por 5 s.
3. Em Privacidade e dados: ver, alterar IA e Fotos, revogar, ver a auditoria, baixar os dados ou excluir.
4. Cadastro novo: dados, consentimento, "Agora monte o plano".

### Convites e plantões

**A. Convite de cuidado, com plantão**
1. Responsável toca em **Convidar pessoa**, preenche, marca "Cuidador", toca **Já combinar um plantão** e escolhe dia, hora e repetição. O turno nasce "Aguardando confirmação".
2. **Enviar convite**. O convite aparece em "Convites enviados" ("Enviado agora, vence em 7 dias").
3. Se a pessoa já tem conta: ela recebe item na Caixa de entrada e o cartão "Precisa de você" em Família e cuidadores. Se não tem: abre o link `/convite/:code`, cria conta e cai direto no cartão. O convite vale 7 dias, é de uso único e vale para a conta que abrir o link, seja o contato e-mail ou telefone. Para aparecer numa conta que já existe sem o link, o servidor compara o contato do convite com o e-mail ou telefone da conta (igualdade exata).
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

## Dados

`frontend/src/api/patient.ts`:

```ts
export type Address = { street: string; complement: string; city: string }
export type Contact = { id: string; name: string; relation?: string; phone: string; kind: 'family' | 'doctor' | 'pharmacy' | 'health_plan' | 'emergency'; note?: string } // único tipo de contato do app
export type Habits = { wakeUp: string; bedtime: string } // "HH:mm"; refeições ficam no Plano
export type CoverageWindow = { days: number[]; from: string; to: string } // 0 = domingo; 24 h: todos os dias, 00:00 a 24:00
export type PatientProfile = {
  id: string; fullName: string; nickname: string; birthDate: string
  address: Address; healthPlan: { name: string; number: string } | null
  conditions: string[]; allergies: string[]; mobility: string
  personality: string; coverage: CoverageWindow[]; photoUrl: string | null
  routine: Habits; contacts: Contact[]
}
export type PatientSummary = {
  id: string; nickname: string; age: number; photoUrl: string | null
  hasAllergy: boolean
  myRoles: Role[] // de care.ts
  situation: { kind: 'onShift' | 'nextShift' | 'none'; label: string } // "Em turno agora", "Hoje 18:00"
}
export type PatientView = { // o que a ficha mostra, já filtrado pelo papel
  profile: Omit<PatientProfile, 'healthPlan'> & { healthPlan?: PatientProfile['healthPlan'] }
  nextItems: { time: string; title: string }[] // 3 próximos do plano
  medications: { name: string; times: string[] }[]
  careNotes: string[]
  meals: string[] // do Plano, só leitura
  canEdit: boolean; canSeeConsent: boolean
}
export type Consent = {
  givenAs: 'patient' | 'curator' | 'family'; givenByName: string; onBehalfOf: string
  givenAt: string; version: string; photos: boolean; aiProcessing: boolean; healthData: true
}
export function listMyPatients(): Promise<PatientSummary[]> // só os com vínculo ativo
export function getPatientView(patientId: string): Promise<PatientView>
export function savePatientProfile(patientId: string, profile: Partial<PatientProfile>): Promise<PatientProfile> // só responsável
export function getConsent(patientId: string): Promise<Consent | null> // só responsável
export function saveConsent(patientId: string, consent: Omit<Consent, 'givenAt' | 'version'>): Promise<Consent>
export function revokeConsent(patientId: string): Promise<void> // só responsável; guarda quem e quando
export function exportPatientData(patientId: string): Promise<Blob>
export function requestPatientDeletion(patientId: string): Promise<{ deleteAt: string }>
export function undoPatientDeletion(patientId: string): Promise<void>
export const formatAddress: (address: Address) => string
```

`formatAddress` também alimenta o "Endereço para informar ao 192" da spec 10. `getPatientView` aplica as permissões da tabela no servidor (o Cuidador nunca recebe consentimento nem dados de edição). Exemplo: Dona Maria (Carla responsável): Maria Aparecida da Silva, "Dona Maria", 03/05/1942 (84 anos), "R. das Flores, 120", "Ap 32", São Paulo, Unimed 0012345, hipertensão e diabetes tipo 2, alergia a penicilina, "Anda com andador", "Gosta de café sem açúcar e de ouvir rádio à tarde. Fica agitada à noite.", cobertura 24 h, acorda 07:00 e dorme 22:00, contatos: Carla (filha), Dr. Paulo (médico), Farmácia Central, 192. Seu José (Carla é cuidadora): perfil completo, consentimento dado por Rui. `listMyPatients` espera 300 ms.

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
getInvitation(code: string): Promise<InvitationPreview> // assinatura na spec 11
acceptByCode(code: string): Promise<void>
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

- **Vou cuidar agora**, **Só olhar** e **Ver ficha** mudam o paciente ativo do app.
- **Revogar consentimento:** confirmação ("Sem consentimento ninguém registra nada novo de Dona Maria."). Os registros ficam para leitura, a IA desliga, a emergência continua, e o responsável pode baixar, excluir ou consentir de novo.
- **Salvar** valida e fecha o painel; o bloco mostra o novo valor e "Salvo" por 5 s.
- **Foto:** botão "Trocar foto" no formulário de identificação com `<input type="file" accept="image/*">`.
- **Condições e alergias:** campo que vira itens ao escrever vírgula ou Enter; cada item tem "Remover" (`X` com `aria-label`).
- **Consentimento (formulário):** `ChoiceGroup` "Quem está consentindo?" [A própria Dona Maria] [Curador] [Familiar]; nos dois últimos, a caixa "Declaro que tenho legitimidade para consentir por ela." (obrigatória). "Dados de saúde" marcada e bloqueada ("obrigatório"); "Assistente com IA" e "Fotos", opcionais e desmarcadas. **Confirmar consentimento** só habilita com quem consente e os dados de saúde.
- **Sem IA:** o assistente fica desligado e o resto do app funciona.
- **Desmarcar Fotos** com consentimento dado: "Desmarcar apaga as fotos já enviadas. Isso não volta. [Apagar fotos e salvar] [Voltar]".
- **Baixar todos os dados:** JSON com perfil e consentimento (`dados-dona-maria.json`).
- **Excluir paciente:** oferece "Baixar os dados antes"; depois "Digite Dona Maria para confirmar" e **Excluir paciente**, habilitado só com o nome igual. Depois, faixa "Dona Maria será apagada em 30 dez. [Desfazer]" (7 dias); depois apaga tudo, inclusive arquivos.
- **Ligar:** `tel:`; no computador copia o número e mostra "Número copiado."
- Pelo Assistente ("Anota que ela gosta de ouvir rádio"): spec 11; este bloco só recebe o valor.
- **Aceitar/Aprovar:** um toque, sem confirmação; aviso com **Desfazer** por 6 s (`cancelRequest`). **Recusar:** um toque, abre a folha curta "Quer avisar por quê?" com campo opcional e **Recusar**. **Confirmar** e **Não posso** seguem a spec 04 ("Não posso" pede confirmação curta).
- Convite: nome vazio, "Escreva o nome."; sem contato, "Escreva o telefone ou o e-mail."; sem papel, "Escolha ao menos um papel." WhatsApp abre `wa.me/<telefone>?text=...`; E-mail abre `mailto:`; "Copiar link" usa `navigator.clipboard` e mostra "Link copiado" por 3 s.
- Reenviar renova a validade para 7 dias ("Convite reenviado"). Cancelar convite pede confirmação em linha.
- Teclado: linhas e cartões são botões ou têm botões na ordem de leitura (texto, ação principal, a outra); Enter abre; Esc fecha folha e diálogo; o foco volta ao item ou botão que abriu. Cada **Ligar** tem `aria-label` com o nome.

## Estados

- **Vazio** (Cuidador sem vínculo): "Você ainda não cuida de nenhum paciente. Peça um convite ao familiar responsável." Responsável sem pacientes: "Cadastre o primeiro paciente." com **Cadastrar paciente**.
- **Carregando:** "Carregando os pacientes…" na lista; "Carregando a ficha…" na Ficha, com altura reservada; "Carregando a equipe…" em Família e cuidadores (`StatusMessage`).
- **Erro:** "Não deu para carregar os pacientes. [Tentar de novo]"; "Não deu para carregar a ficha. [Tentar de novo]".
- **Sem permissão:** Cuidador abrindo ficha de paciente sem vínculo: "Você não tem acesso a este paciente."; Familiar ou Cuidador em `/pacientes/novo`: "Só o familiar responsável cadastra um paciente."; o link Privacidade e dados e os botões de edição simplesmente não aparecem.
- **Consentimento revogado:** faixa "Consentimento revogado. Nada novo é registrado."
- **Sem internet:** a ficha baixada continua legível, com contatos e Ligar (spec 15); editar, cadastrar, consentir e excluir mostram "Precisa de internet."
- **Vínculo removido durante o uso:** "Você não cuida mais de Dona Maria." e volta à lista.
- **Campo obrigatório vazio:** "Escreva o nome.", "Informe a data de nascimento.", "O endereço é obrigatório: ele é informado ao 192 numa emergência."
- **Cadastro:** passo 1 só continua com nome, nascimento e endereço; passo 2 não deixa seguir sem quem consente e sem os dados de saúde. Sem consentimento não há registro.
- **Exclusão pendente:** faixa com a data e **Desfazer**; ao desfazer, "Cadastro mantido." O paciente continua na lista e no seletor com o rótulo "Será apagado em 30 dez".
- **Sem contatos:** "Nenhum contato cadastrado." (Responsável: com **Adicionar contato**).

**Família e cuidadores**

- Sem internet em Família e cuidadores: a equipe fica só para leitura; convidar, aceitar, aprovar, mudar papéis e remover mostram "Precisa de internet." (spec 00). O que a pessoa registrou antes de perder o acesso é aceito, e os dados do aparelho são apagados na reconexão (spec 15).
- Sem solicitação: a seção "Precisa de você" não aparece.
- Só o responsável na equipe: "Convide quem ajuda no cuidado." e o botão.
- Solicitação vencida: o cartão muda para "Venceu há 1 dia" e só mostra "Ok" (cuidador) ou **Reenviar** (responsável).
- Plantão que já foi tomado por outro ou cancelado antes da resposta: "Este plantão não está mais disponível." e só "Ok".
- Sem permissão em Família e cuidadores: cuidador e familiar não veem Convidar, Remover nem caixas de papéis; o detalhe diz "Só o familiar responsável muda papéis e acessos."
- Sucesso: "Plantão confirmado." / "Convite enviado" / "Joana aprovada", sempre com **Desfazer** quando reversível.
- Erro: "Não deu para carregar. [Tentar de novo]". Erro ao responder: o cartão mantém os botões e mostra "Não deu certo. Tente de novo."

## Segurança e LGPD

- O servidor filtra a ficha pelo papel; o Cuidador só recebe o que a tabela permite e só do paciente com vínculo ativo.
- Cada abertura de ficha por Cuidador e cada edição fica em log (quem, quando, o quê) visível ao responsável em Privacidade e dados.
- Consentimento registrado: quem consentiu, quando, em nome de quem, em que qualidade (o próprio, curador, familiar) e a versão do texto. Dados de saúde são obrigatórios; IA e Fotos, opcionais. O resumo por IA (specs 07 e 06) só existe com o consentimento de IA.
- Telas e capturas com dado de saúde não são cacheadas fora do app; ao perder o vínculo, a ficha some da lista e das rotas.

## Fora desta entrega

**Ainda não construído na primeira versão das telas (23/12/2026):**

- "Precisa de você": aceitar ou recusar convite, confirmar plantão ou "Não posso" e aprovar "Me prontifico" (fluxos A a D).
- "Já combinar um plantão" dentro do convite; o link do convite ainda não abre um cadastro.
- Foto do paciente.
- Desfazer nos avisos, "Sem internet", log de acesso, política de privacidade e próximos 3 itens do plano na ficha.
- Alergia editada na ficha vale na ficha e na emergência, mas não atualiza os "Cuidados" do Plano.

**Fora do escopo:**

- Política de privacidade completa: "Ler a política completa" abre `Sheet` com texto simulado de uma frase.
- Apagar de verdade após 7 dias, fotos enviadas de verdade e registro do consentimento no servidor; log de acesso à ficha.
- "Cobertura necessária" ligada à Escala (alerta de período sem ninguém).
- Ficha de emergência (endereço, alergias, remédios, contatos, 192): spec 10, com os dados daqui.
- Aviso de alergia ao salvar remédio: spec 03, com a lista daqui.
- Criação do paciente no seletor do topo e "Cadastrar um paciente" do Assistente (spec 11).
- Notas livres do cuidador na ficha.
- Envio real por WhatsApp e e-mail; push (back-end e spec 10).
- Marketplace de cuidadores e pagamento.
- Acesso temporário (continua para depois).
- Convite pelo Assistente (spec 11).

## Pronto quando

- Cuidador vê só os seus pacientes; "Vou cuidar agora" inicia o turno, "Só olhar" não, e os dois mudam o app inteiro.
- O menu tem "Ficha", "Família e cuidadores" e "Trocar paciente"; Privacidade e dados só aparece para o responsável.
- O Resumo da Ficha mostra alergia primeiro, com ícone e a palavra "Alergia", sem botão de editar para Cuidador e Familiar.
- Cuidador não vê Privacidade e dados, relatório nem dados financeiros; Contatos têm botão Ligar.
- Em 1024px não há lista de pacientes ao lado da ficha.
- O endereço em branco impede salvar e impede concluir o cadastro.
- Desmarcar Fotos mostra o aviso antes de salvar; excluir só habilita ao digitar o nome exato e mostra a data de 7 dias.
- "Baixar todos os dados" entrega um arquivo.
- Em 320px e 375px, sem rolagem horizontal e com alvos de 44px.
- Seu José (cuidador) vê o cartão "Rui convidou você para um plantão", toca **Confirmar** e o turno fica "Agendado" em "Minha agenda" e na Escala do Seu José para o responsável.
- **Não posso** devolve o turno a vago e gera aviso ao responsável.
- Dona Maria (responsável) convida alguém com plantão, vê o convite em "Convites enviados" e, depois da resposta, o turno muda de "Aguardando confirmação" para "Agendado".
- O responsável aprova "Marta se prontificou" e o turno entra na Escala e na agenda de Marta.
- O cuidador não vê "Próximo turno" de ninguém e não vê botões de edição.
- Em Família e cuidadores, em 1024px o detalhe fica à direita e muda ao tocar em outra pessoa; em 375px os botões ficam no cartão, com 44px ou mais.
- Remover Joana lista os turnos que ficam vagos antes de confirmar; remover o último responsável é impossível.

## Referências e o que adotamos

| App | O que faz | Decisão | Motivo |
|---|---|---|---|
| Gmail, Slack (seletor de conta) | Troca de conta pelo nome/foto no topo, uma lista curta | **Adotar** | O familiar já conhece: nome no topo com seta abre a lista; troca o app inteiro |
| Apple Família | Cartões com foto e nome de cada pessoa | **Adaptar** | Cartão com foto grande e nome como gosta de ser chamado, sem cadastro extra |
| AxisCare, CareSmartz360, WellSky | App do cuidador com lista de clientes, cuidados e contatos de emergência | **Adotar** | Lista de pacientes + ficha de leitura com contatos; descartamos GPS e ponto eletrônico |
| Epic Haiku, apps de enfermagem | Cartão do paciente com alergias, condições e pendências no topo | **Adotar** | Alergia primeiro, com ícone e palavra; é o que o cuidador novo precisa saber antes de tudo |
| Cerner e prontuários completos | Dezenas de abas e dados clínicos | **Descartar** | Informação demais; mantemos duas telas curtas |
| Caredove, agendas de visita | Mostra "próximo atendimento" por cliente | **Adaptar** | Linha de situação no cartão ("Em turno agora", "Hoje 18:00") |
| Dexcom Clarity, Apple Saúde | O dono dos dados escolhe o que compartilhar | **Adaptar** | Responsável edita; cuidador só lê o que cabe ao papel |
| Google Calendar | Convite com resposta própria (aceitar, recusar) | **Adotar**, só duas respostas (sem "talvez") | Todo leigo conhece; dois botões, sem dúvida |
| Apple Saúde (compartilhar) | O dono envia, quem recebe escolhe aceitar; o remetente é avisado | **Adotar** | Controle fica com o cuidador; responsável sabe o resultado |
| Airbnb (anfitrião) | Pedido pendente com prazo de resposta | **Adotar** (convite vence em 7 dias; pedido de "Me prontifico", em 2 dias ou 6 h antes) | Evita turno parado e dá clareza |
| Caring Village | Aba por pessoa cuidada; voluntário pega tarefa | **Adaptar** | Aqui só turnos |
| Lotsa Helping Hands | Voluntários se inscrevem e recebem lembretes | **Adaptar** | "Me prontifico" com aprovação; lembretes na Caixa de entrada |
| Jointly | Círculo com papéis | **Descartar** a conversa privada e o círculo aberto | Recado do grupo está fora do produto |
| Careswitch, HHAeXchange (agências) | Plantão aberto aparece como oferta; aceito entra na agenda | **Adaptar** (fluxo C: com aprovação) | Mantém o controle do responsável |
| Notion | Convite por link com papel definido | **Adotar** (Copiar link) | Funciona para quem não tem conta |
| Cariloop, Papa, Honor | Acompanhante contratado pelo app | **Descartar** | Marketplace está fora do escopo |

Fontes: páginas de ajuda e lojas de aplicativos de Lotsa Helping Hands, Caring Village, Jointly, Careswitch, HHAeXchange, When I Work e Apple Saúde, consultadas em 23/12/2026. Não achamos app brasileiro com fluxo equivalente; a decisão se apoia nos apps acima.

## Perguntas em aberto

1. O Familiar (não responsável) vê a ficha completa? **Recomendação:** sim, de leitura, menos consentimento.
2. O Cuidador vê o plano de saúde? O endereço ele vê (ficha de emergência). **Recomendação:** sim, é usado na ida ao hospital.
3. Cuidador pode anotar na ficha (por exemplo, "agora prefere o chá morno")? **Recomendação:** não nesta entrega; avisa o responsável, que decide o que entra em "Jeito dela".
4. **Opções de "relação":** lista fixa (Filho, Filha, Neto, Esposo, Cuidador contratado, Outro) ou texto livre? *Recomendo:* lista fixa com "Outro", mais fácil para leigo.
5. **Pessoa com dois papéis (Ana: Familiar + Cuidador):** vê a Escala do paciente e a "Minha agenda" na mesma tela com um seletor? *Recomendo:* sim, `Segmented` "Minha agenda | Do paciente" (mesma pergunta da spec 04).
6. **Aceitar um convite com plantão combinado já confirma o plantão?** Aqui não: ele ainda pede **Confirmar**.
7. Resumo, Saúde, Cuidado e Contatos ficam como seções da Ficha, sem abas.
