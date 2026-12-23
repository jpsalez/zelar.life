# 09 — Pacientes e consentimento

> Revista em 23/12/2026 pelo `docs/contrato-de-regras.md`: IA e fotos opcionais, qualidade de quem consente, papéis acumuláveis e exclusão em 7 dias.

- **Rota:** `/pacientes` (lista), `/pacientes/:id` (ficha), `/pacientes/novo` (cadastro) · **Arquivos:** `frontend/src/pages/app/patient/`
- **Quem usa:** Cuidador vê os pacientes que cuida e a ficha de leitura de cada um; Familiar responsável edita tudo e vê o consentimento; Familiar vê a ficha de leitura (tabela abaixo).
- **Planejamento:** seção 6.11 de `docs/planejamento-telas.md` (e 3). **Esta spec muda a 6.11**: a tela deixa de se chamar "Paciente" e passa a ser "Pacientes" (lista + ficha), e o Cuidador passa a ter acesso à ficha de leitura. Atualizar o planejamento (seções 3, 4 e 5) junto.
- **Depende de:** spec 00; spec 03 (plano resumido), 04 (escala: quem cuida de quem), 08 (vínculo de acesso); `Sheet`, `PageHeader`, `ChoiceGroup`, `StatusMessage`, `TextField`

## Intenção

Para o Cuidador, ver **quem ele cuida** e abrir a ficha de cada um com o que precisa saber (alergias, condições, contatos, plano resumido, rotina), trocando de paciente sem esforço. Para o Responsável, guardar os dados fixos e o consentimento LGPD. Ação principal: **abrir o paciente** (lista); **Editar** em cada bloco (responsável); **Confirmar consentimento** (cadastro).

## Quem usa e permissões

| O que | Cuidador | Familiar responsável | Familiar |
|---|:---:|:---:|:---:|
| Lista de pacientes | os que cuida (têm vínculo ativo) | os seus | os seus |
| Ficha: identificação, saúde (alergias, condições, mobilidade), "Jeito dela" | ler | editar | ler |
| Endereço e plano de saúde | ler | editar | ler |
| Contatos (família, médico, 192) | ler e ligar | editar | ler e ligar |
| Plano resumido (hoje, remédios, cuidados) | ler | ler (edita em Plano) | ler |
| Rotina (horários de acordar, refeições, sono) | ler | editar | ler |
| Cobertura necessária | | editar | ler |
| Consentimento e direitos (baixar dados, excluir) | | sim | |
| Ligar e desligar a IA | | sim | |
| Cadastrar paciente | | sim | |

- O vínculo do Cuidador vem de **Pessoas e acesso** (spec 08): aceitou um convite ou um plantão. Perdeu o vínculo, o paciente some da lista na hora.
- Papéis acumulam: vale a soma. **Só cuidador não vê** dados financeiros, o relatório nem as perguntas ao médico. O endereço aparece porque é preciso na emergência.
- Dados editáveis por um papel viram leitura nos outros; **nunca** aparece botão desabilitado para quem não pode editar, simplesmente não aparece.

## Layout

### Celular (base)
**Lista** (`/pacientes`): topo com botão de menu rosado e o título "Pacientes". Cartões em uma coluna (52px de altura mínima de toque, 5rem no total): foto redonda de 3.5rem, nome como gosta de ser chamado, idade, e uma linha de situação ("Em turno agora", "Próximo: hoje 18:00", "Sem turno hoje") com ícone; uma etiqueta rosada "Alergia" quando houver (ícone `TriangleAlert` e a palavra). O paciente ativo no topo do app tem o selo "Aberto". Toque no cartão abre a ficha. Responsável vê no fim o botão secundário **Cadastrar paciente**. Com **um só paciente** a rota `/pacientes` abre direto a ficha dele.

**Troca simples:** na ficha, o nome do paciente no topo é um botão ("Dona Maria ▾") que abre folha de baixo "Trocar de paciente" com a mesma lista compacta. Escolher troca o paciente de **todo o app** (é o seletor do topo, o mesmo da spec 00) e permanece na ficha.

**Ficha** (`/pacientes/:id`): topo com botão de menu, nome e seletor. Foto de 6rem e nome por extenso. Abaixo, **abas em chips** rolando para o lado só se não couberem (chip selecionado azul-escuro, os demais rosados): [Resumo] [Saúde] [Cuidado] [Contatos]; o Responsável tem mais [Consentimento]. Cada aba é uma sequência de linhas com rótulo em `--ink-soft` acima do valor, sem tabela.

- **Resumo** (abre aqui): faixa de alergias no topo (ícone, a palavra "Alergia", valor; se não houver: "Nenhuma alergia informada." em texto normal), condições, mobilidade, "Jeito dela" (gostos, o que acalma; é a memória que a IA usa sobre o paciente, visível, editável e apagável pelo responsável), próximos 3 itens do plano de hoje, botão secundário **Ver o plano de hoje** (vai a Tarefas).
- **Saúde:** condições, alergias, mobilidade, remédios de uso contínuo (nome e horários, só leitura, vindos do Plano), plano de saúde.
- **Cuidado:** rotina da pessoa (acorda, refeições, sono), cobertura necessária, cuidados importantes do plano (banho, mudança de posição) em lista curta.
- **Contatos:** família e responsável, médico, farmácia, 192 e endereço ("Endereço para informar ao 192"); cada contato com botão **Ligar** de 44px (`tel:`).
- **Consentimento** (só responsável): como na versão anterior (resumo do que é guardado, quem consentiu, quando, versão do texto, os três direitos).

No Responsável, cada bloco tem o botão de texto **Editar** (44px) à direita do título; abre folha só com os campos do bloco e **Salvar** fixo. No Cuidador e no Familiar não existe.

```
Lista (celular)                Ficha, aba Resumo
┌──────────────────────┐       ┌──────────────────────┐
│ (≡)  Pacientes       │       │ (≡) Dona Maria ▾     │
│ ┌──────────────────┐ │       │       (foto)         │
│ │(foto) Dona Maria │ │       │ Maria Aparecida...   │
│ │ 84 anos · Aberto │ │       │ [Resumo][Saúde][Cuid]│
│ │ ⏱ Em turno agora │ │       │ ⚠ Alergia: penicilina│
│ │ ⚠ Alergia        │ │       │ Condições            │
│ └──────────────────┘ │       │ Hipertensão, diabet..│
│ ┌──────────────────┐ │       │ Jeito dela           │
│ │(foto) Seu José   │ │       │ Gosta de café sem... │
│ │ 79 anos          │ │       │ Próximos             │
│ │ ⏱ Hoje 18:00     │ │       │ 20:00 Losartana      │
│ └──────────────────┘ │       │ [ Ver o plano de hoje]│
└──────────────────────┘       └──────────────────────┘
```

### Tablet (600px ou mais)
Coluna de 40rem; rótulo e valor lado a lado (rótulo em 10rem); folhas viram diálogo de 32rem.

### Computador (960px ou mais)
Duas colunas: à esquerda a **lista** de cartões (22rem, fixa, o paciente aberto realçado em rosado); à direita a **ficha** com as abas em chips no topo. Trocar de paciente é clicar na lista (não há folha). Com um só paciente a lista não aparece e a ficha ocupa o centro (44rem). Editar abre diálogo de cartão. O Consentimento do Responsável é uma aba, aberta na página, sem diálogo.

### Cadastro novo (`/pacientes/novo`, só responsável)
Três passos numerados no topo ("1 Dados · 2 Consentimento · 3 Plano"), uma tela por passo; celular com **Continuar** fixo no rodapé; computador em coluna de 36rem centralizada. Passo 3: "Agora monte o plano de cuidados." com **Montar o plano** (vai a `/plano`).

## Peças

| Peça | Reutiliza ou cria | Arquivo |
|---|---|---|
| Página (lista e ficha, escolhe o modo) | cria | `PatientsPage.tsx` |
| Cartão de paciente na lista | cria | `PatientCard.tsx` |
| Folha "Trocar de paciente" | cria sobre `Sheet`; reutiliza a lista do seletor do topo | `PatientSwitcher.tsx` |
| Ficha com abas em chips | cria | `PatientFile.tsx` |
| Bloco com título e Editar | cria | `ProfileSection.tsx` |
| Formulários dos blocos | cria | `ProfileForms.tsx` |
| Contatos com Ligar | cria | `ContactList.tsx` |
| Painel do consentimento | cria | `ConsentPanel.tsx` |
| Escolha de quem consente | cria sobre `ChoiceGroup` | `ConsentForm.tsx` |
| Excluir paciente | cria | `DeletePatientSheet.tsx` |
| Cadastro em passos | cria | `NewPatient.tsx` |
| `Sheet`, `StatusMessage`, `TextField`, `FormError` | reutiliza | `src/components/` |

## Fluxo passo a passo

**Cuidador**
1. Abre "Pacientes" no menu: vê os cartões dos pacientes que cuida, com situação do turno e alergia.
2. Toca num cartão: abre a ficha na aba Resumo (alergias e o que fazer hoje primeiro).
3. Navega pelas abas Saúde, Cuidado e Contatos; toca em **Ligar** num contato.
4. Para trocar de paciente: toca no nome no topo ("Dona Maria ▾") e escolhe outro; o app inteiro passa a mostrar o novo paciente.
5. Para registrar o cuidado do dia, **Ver o plano de hoje** leva às Tarefas do paciente aberto.

**Responsável**
1. Mesma lista, mais **Cadastrar paciente**.
2. Na ficha, **Editar** em cada bloco, **Salvar**; o bloco mostra o novo valor e "Salvo" por 5 s.
3. Na aba Consentimento: ver, alterar IA e Fotos, baixar os dados ou excluir.
4. Cadastro novo: dados, consentimento, "Agora monte o plano".

## Dados

`frontend/src/api/patient.ts`:

```ts
export type Address = { street: string; complement: string; city: string }
export type Contact = { id: string; name: string; relation: string; phone: string; kind: 'family' | 'doctor' | 'pharmacy' | 'emergency' }
export type Routine = { wakeUp: string; meals: string[]; bedtime: string } // "HH:mm"
export type PatientProfile = {
  id: string; fullName: string; nickname: string; birthDate: string
  address: Address; healthPlan: { name: string; number: string } | null
  conditions: string[]; allergies: string[]; mobility: string
  personality: string; coverage: string; photoUrl: string | null
  routine: Routine; contacts: Contact[]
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
export function exportPatientData(patientId: string): Promise<Blob>
export function requestPatientDeletion(patientId: string): Promise<{ deleteAt: string }>
export function undoPatientDeletion(patientId: string): Promise<void>
export const formatAddress: (address: Address) => string
```

`formatAddress` também alimenta o "Endereço para informar ao 192" da spec 10. `getPatientView` aplica as permissões da tabela no servidor (o Cuidador nunca recebe consentimento nem dados de edição). Exemplo: Dona Maria (Carla responsável): Maria Aparecida da Silva, "Dona Maria", 03/05/1942 (84 anos), "R. das Flores, 120", "Ap 32", São Paulo, Unimed 0012345, hipertensão e diabetes tipo 2, alergia a penicilina, "Anda com andador", "Gosta de café sem açúcar e de ouvir rádio à tarde. Fica agitada à noite.", cobertura 24 h, rotina 07:00, 07:30, 12:00, 19:30, 22:00, contatos: Carla (filha), Dr. Paulo (médico), Farmácia Central, 192. Seu José (Carla é cuidadora): perfil completo, consentimento dado por Rui. `listMyPatients` espera 300 ms.

## Interações

- Toque no cartão abre a ficha; no computador, clique seleciona na lista e atualiza a ficha à direita.
- Trocar de paciente (folha ou lista) muda `patientId` ativo do app e mantém a aba atual.
- **Salvar** valida e fecha o painel; o bloco mostra o novo valor e "Salvo" por 5 s.
- **Foto:** botão "Trocar foto" no formulário de Dados com `<input type="file" accept="image/*">`.
- **Condições e alergias:** campo que vira itens ao escrever vírgula ou Enter; cada item tem "Remover" (`X` com `aria-label`).
- **Consentimento (formulário):** `ChoiceGroup` "Quem está consentindo?" [A própria Dona Maria] [Curador] [Familiar]; nos dois últimos, a caixa "Declaro que tenho legitimidade para consentir por ela." (obrigatória). "Dados de saúde" marcada e bloqueada ("obrigatório"); "Assistente com IA" e "Fotos", opcionais e desmarcadas. **Confirmar consentimento** só habilita com quem consente e os dados de saúde.
- **Sem IA:** o assistente fica desligado e o resto do app funciona.
- **Desmarcar Fotos** com consentimento dado: "Desmarcar apaga as fotos já enviadas. Isso não volta. [Apagar fotos e salvar] [Voltar]".
- **Baixar todos os dados:** JSON com perfil e consentimento (`dados-dona-maria.json`).
- **Excluir paciente:** oferece "Baixar os dados antes"; depois "Digite Dona Maria para confirmar" e **Excluir paciente**, habilitado só com o nome igual. Depois, faixa "Dona Maria será apagada em 30 dez. [Desfazer]" (7 dias); depois apaga tudo, inclusive arquivos.
- **Ligar:** `tel:`; no computador copia o número e mostra "Número copiado."
- Pelo Assistente ("Anota que ela gosta de ouvir rádio"): spec 11; este bloco só recebe o valor.
- Teclado: chips de abas navegam por setas; Enter abre; Esc fecha folha e diálogo e o foco volta ao botão que abriu.

## Estados

- **Vazio** (Cuidador sem vínculo): "Você ainda não cuida de nenhum paciente. Peça um convite ao familiar responsável." Responsável sem pacientes: "Cadastre o primeiro paciente." com **Cadastrar paciente**.
- **Carregando:** "Carregando os pacientes…" na lista; "Carregando a ficha…" na ficha, com altura reservada.
- **Erro:** "Não deu para carregar os pacientes. [Tentar de novo]"; "Não deu para carregar a ficha. [Tentar de novo]".
- **Sem permissão:** Cuidador abrindo ficha de paciente sem vínculo: "Você não tem acesso a este paciente."; Familiar ou Cuidador em `/pacientes/novo`: "Só o familiar responsável cadastra um paciente."; abas e botões de edição simplesmente não aparecem.
- **Sem internet:** a ficha baixada continua legível, com contatos e Ligar (spec 15); editar, cadastrar, consentir e excluir mostram "Precisa de internet."
- **Vínculo removido durante o uso:** "Você não cuida mais de Dona Maria." e volta à lista.
- **Campo obrigatório vazio:** "Escreva o nome.", "Informe a data de nascimento.", "O endereço é obrigatório: ele é informado ao 192 numa emergência."
- **Cadastro:** passo 1 só continua com nome, nascimento e endereço; passo 2 não deixa seguir sem quem consente e sem os dados de saúde. Sem consentimento não há registro.
- **Exclusão pendente:** faixa com a data e **Desfazer**; ao desfazer, "Cadastro mantido." O paciente continua na lista e no seletor com o rótulo "Será apagado em 30 dez".
- **Sem contatos:** "Nenhum contato cadastrado." (Responsável: com **Adicionar contato**).

## Segurança e LGPD

- O servidor filtra a ficha pelo papel; o Cuidador só recebe o que a tabela permite e só do paciente com vínculo ativo.
- Cada abertura de ficha por Cuidador e cada edição fica em log (quem, quando, o quê) visível ao responsável em Pessoas e acesso.
- Consentimento registrado: quem consentiu, quando, em nome de quem, em que qualidade (o próprio, curador, familiar) e a versão do texto. Dados de saúde são obrigatórios; IA e Fotos, opcionais. O resumo por IA (specs 07 e 06) só existe com o consentimento de IA.
- Telas e capturas com dado de saúde não são cacheadas fora do app; ao perder o vínculo, a ficha some da lista e das rotas.

## Fora desta entrega

- Política de privacidade completa: "Ler a política completa" abre `Sheet` com texto simulado de uma frase.
- Apagar de verdade após 7 dias, fotos enviadas de verdade e registro do consentimento no servidor; log de acesso à ficha.
- "Cobertura necessária" ligada à Escala (alerta de período sem ninguém).
- Ficha de emergência (endereço, alergias, remédios, contatos, 192): spec 10, com os dados daqui.
- Documentos (receitas e exames): spec 14.
- Aviso de alergia ao salvar remédio: spec 03, com a lista daqui.
- Aceitar plantão ou convite por esta tela: fica em Pessoas e acesso (spec 08); aqui o vínculo já existe.
- Criação do paciente no seletor do topo e "Cadastrar um paciente" do Assistente (spec 11).
- Notas livres do cuidador na ficha.

## Pronto quando

- Cuidador vê só os seus pacientes; trocar de paciente (pelo topo ou pela lista) muda o app inteiro e mantém a aba.
- A aba Resumo mostra alergia primeiro, com ícone e a palavra "Alergia", sem botão de editar para Cuidador e Familiar.
- Cuidador não vê Consentimento, relatório nem dados financeiros; Contatos têm botão Ligar.
- Em 1024px a lista fica à esquerda e a ficha à direita; com um só paciente só a ficha aparece.
- O endereço em branco impede salvar e impede concluir o cadastro.
- Desmarcar Fotos mostra o aviso antes de salvar; excluir só habilita ao digitar o nome exato e mostra a data de 7 dias.
- "Baixar todos os dados" entrega um arquivo.
- Em 320px e 375px, sem rolagem horizontal e com chips de 44px.

## Referências e o que adotamos

| App | O que faz | Decisão | Motivo |
|---|---|---|---|
| Gmail, Slack (seletor de conta) | Troca de conta pelo nome/foto no topo, uma lista curta | **Adotar** | O familiar já conhece: nome no topo com seta abre a lista; troca o app inteiro |
| Apple Família | Cartões com foto e nome de cada pessoa | **Adaptar** | Cartão com foto grande e nome como gosta de ser chamado, sem cadastro extra |
| AxisCare, CareSmartz360, WellSky | App do cuidador com lista de clientes, cuidados e contatos de emergência | **Adotar** | Lista de pacientes + ficha de leitura com contatos; descartamos GPS e ponto eletrônico |
| Epic Haiku, apps de enfermagem | Cartão do paciente com alergias, condições e pendências no topo | **Adotar** | Alergia primeiro, com ícone e palavra; é o que o cuidador novo precisa saber antes de tudo |
| Cerner e prontuários completos | Dezenas de abas e dados clínicos | **Descartar** | Informação demais; mantemos 4 abas curtas |
| Caredove, agendas de visita | Mostra "próximo atendimento" por cliente | **Adaptar** | Linha de situação no cartão ("Em turno agora", "Hoje 18:00") |
| Dexcom Clarity, Apple Saúde | O dono dos dados escolhe o que compartilhar | **Adaptar** | Responsável edita; cuidador só lê o que cabe ao papel |

## Perguntas em aberto

1. A tela "Paciente" some do menu e vira "Pacientes" para todos os papéis? **Recomendação:** sim, com um paciente só ela abre direto a ficha; evita dois itens de menu.
2. O Familiar (não responsável) vê a ficha completa? **Recomendação:** sim, de leitura, menos consentimento.
3. O Cuidador vê o plano de saúde? O endereço ele vê (ficha de emergência). **Recomendação:** sim, é usado na ida ao hospital.
4. Cuidador pode anotar na ficha (por exemplo, "agora prefere o chá morno")? **Recomendação:** não nesta entrega; vai pelo Mural, e o responsável decide o que entra em "Jeito dela".
5. Quais as opções de "Cobertura necessária"? **Recomendação:** "Sem cuidador fixo", "Horário comercial", "12 h", "24 h".
