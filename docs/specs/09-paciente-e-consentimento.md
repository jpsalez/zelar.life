# 09 — Paciente e consentimento

- **Rota:** `/paciente` (e `/paciente/novo` para o cadastro) · **Arquivos:** `frontend/src/pages/app/patient/`
- **Quem usa:** Familiar responsável edita tudo e vê o consentimento. Familiar e Cuidador veem os dados do paciente, sem a parte de consentimento e sem editar.
- **Planejamento:** seção 6.11 de `docs/planejamento-telas.md` (e 3)
- **Depende de:** spec 00; `Sheet`, `PageHeader`, `ChoiceGroup`, `StatusMessage`, `TextField`

## Intenção

Guardar os dados fixos do idoso (que o resto do app apenas mostra) e o consentimento LGPD. Ação principal: **Editar** em cada bloco; no cadastro novo, **Confirmar consentimento**.

## Layout

### Celular (base)
`PageHeader` "Paciente". Foto redonda de 6rem no topo com o nome por extenso. Blocos em sequência, cada um com título e, à direita, o botão de texto **Editar** (44px, só para o responsável): "Dados" (nome, como gosta de ser chamada, nascimento e idade, endereço, plano de saúde), "Saúde" (condições, alergias, mobilidade), "Jeito dela" (texto livre), "Cuidado" (cobertura necessária e, só para o responsável, a linha "Consentimento · 17/12/2026 ›"). Cada dado é uma linha com rótulo em `--ink-soft` acima do valor, sem tabela. Alergias com ícone `TriangleAlert` e a palavra "Alergia" antes do valor. Editar abre `Sheet` só com os campos do bloco; **Salvar** fixo no rodapé do painel.

### Tablet (600px ou mais)
Coluna de 40rem; rótulo e valor lado a lado (rótulo em 10rem); `Sheet` vira diálogo.

### Computador (960px ou mais)
Duas colunas. Esquerda (identidade): foto, nome, "Dados" e "Saúde". Direita: "Jeito dela", "Cuidado" e, para o responsável, o painel **Consentimento** aberto na página (resumo do que é guardado, quem consentiu, quando, versão do texto, e os três botões de direitos), sem `Sheet`. Editar continua em diálogo. Para Familiar e Cuidador a coluna direita termina em "Cuidado".

### Cadastro novo (`/paciente/novo`)
Três passos numerados no topo ("1 Dados · 2 Consentimento · 3 Plano"), uma tela por passo. Celular: um passo por vez com **Continuar** fixo no rodapé. Computador: coluna única de 36rem centralizada. Passo 3 é a frase "Agora monte o plano de cuidados." com o botão **Montar o plano** (vai para `/plano`).

## Peças

| Peça | Reutiliza ou cria | Arquivo |
|---|---|---|
| Página (leitura e blocos) | cria | `PatientPage.tsx` |
| Bloco com título e Editar | cria | `ProfileSection.tsx` |
| Formulários dos blocos | cria | `ProfileForms.tsx` |
| Painel/Sheet do consentimento | cria | `ConsentPanel.tsx` |
| Escolha de quem consente | cria sobre `ChoiceGroup` | `ConsentForm.tsx` |
| Excluir paciente | cria | `DeletePatientSheet.tsx` |
| Cadastro em passos | cria | `NewPatient.tsx` |
| `Sheet`, `StatusMessage`, `TextField`, `FormError` | reutiliza | `src/components/` |

## Dados

`frontend/src/api/patient.ts`:

```ts
export type Address = { street: string; complement: string; city: string }
export type PatientProfile = {
  id: string; fullName: string; nickname: string; birthDate: string
  address: Address; healthPlan: { name: string; number: string } | null
  conditions: string[]; allergies: string[]; mobility: string
  personality: string; coverage: string; photoUrl: string | null
}
export type Consent = {
  givenBy: 'patient' | 'guardian'; guardianRelation?: string; givenByName: string
  givenAt: string; version: string; photos: boolean
}
export function getPatientProfile(patientId: string): Promise<PatientProfile>
export function savePatientProfile(patientId: string, profile: Partial<PatientProfile>): Promise<PatientProfile>
export function getConsent(patientId: string): Promise<Consent | null>
export function saveConsent(patientId: string, consent: Omit<Consent, 'givenAt' | 'version'>): Promise<Consent>
export function exportPatientData(patientId: string): Promise<Blob>
export function requestPatientDeletion(patientId: string): Promise<{ deleteAt: string }>
export function undoPatientDeletion(patientId: string): Promise<void>
export const formatAddress: (address: Address) => string
```

`formatAddress` também alimenta o "Endereço para informar ao 192" da spec 10. Exemplo, Dona Maria: Maria Aparecida da Silva, "Dona Maria", 03/05/1942 (84 anos), "R. das Flores, 120", "Ap 32", São Paulo, Unimed 0012345, hipertensão e diabetes tipo 2, alergia a penicilina, "Anda com andador", "Gosta de café sem açúcar e de ouvir rádio à tarde. Fica agitada à noite.", cobertura 24 h, consentimento de Carla (filha) em 17/12/2026, versão "2026-12". Seu José: perfil completo, consentimento dado por Rui.

## Interações

- **Salvar** valida e fecha o painel; o bloco mostra o novo valor e, por 5 s, "Salvo".
- **Foto:** botão "Trocar foto" no `Sheet` de Dados com `<input type="file" accept="image/*">`; a imagem fica como URL local.
- **Condições e alergias:** campo de texto que vira itens ao escrever vírgula ou Enter; cada item tem "Remover" (`X` com `aria-label`).
- **Consentimento (formulário):** `ChoiceGroup` "Quem está consentindo?" [A própria Dona Maria] [Responsável por ela]; no segundo, o campo "Você é" e a frase "Declaro que tenho legitimidade para consentir por ela." (caixa obrigatória). Caixas "Dados de saúde" e "Processamento por IA" marcadas e bloqueadas, com "obrigatório"; "Fotos" opcional. **Confirmar consentimento** só habilita com tudo preenchido.
- **Desmarcar Fotos** com consentimento já dado: confirmação "Desmarcar apaga as fotos já enviadas. Isso não volta. [Apagar fotos e salvar] [Voltar]".
- **Baixar todos os dados:** monta um JSON com perfil e consentimento e baixa `dados-dona-maria.json`.
- **Excluir paciente:** `DeletePatientSheet` oferece primeiro "Baixar os dados antes"; depois campo "Digite Dona Maria para confirmar" e botão **Excluir paciente** habilitado só com o nome igual. Depois, faixa na página "Dona Maria será apagada em 24 dez. [Desfazer]".
- **Pelo Assistente** ("Anota que ela gosta de ouvir rádio"): spec 11; este bloco só recebe o valor.
- Teclado: Esc fecha, foco volta ao botão **Editar** que abriu.

## Estados

- Carregando: "Carregando os dados…". Erro: "Não deu para carregar os dados. [Tentar de novo]".
- Sem permissão: Familiar e Cuidador não veem **Editar**, a linha de consentimento nem os direitos. Se abrirem `/paciente/novo`: "Só o familiar responsável cadastra um paciente."
- Campo obrigatório vazio: "Escreva o nome.", "Informe a data de nascimento.", "O endereço é obrigatório: ele é informado ao 192 numa emergência."
- Cadastro: passo 1 "Continuar" só com nome, nascimento e endereço; passo 2 não deixa seguir sem os dois obrigatórios.
- Exclusão pendente: faixa com a data e **Desfazer**; ao desfazer, "Cadastro mantido."
- Alergia vazia: "Nenhuma alergia informada." (em texto normal, sem destaque).

## Fora desta entrega

- Política de privacidade completa: o link "Ler a política completa" abre `Sheet` com texto simulado de uma frase.
- Apagar de verdade após 7 dias, fotos enviadas de verdade e registro do consentimento no servidor.
- "Cobertura necessária" ligada à Escala (alerta de período sem ninguém).
- Criação do paciente no seletor do topo e entrada por "Cadastrar um paciente" do Assistente (spec 11).

## Pronto quando

- Em 1024px a página tem duas colunas e o consentimento aparece aberto à direita só para o responsável; em Seu José (leitura) ele não existe.
- O endereço em branco impede salvar e impede concluir o cadastro.
- Desmarcar Fotos mostra o aviso antes de salvar.
- Excluir só habilita ao digitar o nome exato e mostra a data de 7 dias.
- "Baixar todos os dados" entrega um arquivo.
- Alergia aparece com ícone e a palavra "Alergia".

## Perguntas em aberto

1. Quais as opções de "Cobertura necessária"? O exemplo mostra só "24 h".
2. O que o campo "Filha ▾" lista (relação com o paciente, ou Familiar/Curador)? O texto fala em "familiar ou curador".
3. "Alterar consentimento" permite retirar dados de saúde e IA (obrigatórios)? Assumi que só Fotos muda; retirar o resto seria excluir o paciente.
4. Rota própria do cadastro (`/paciente/novo`) está certa, ou o cadastro vive dentro de `/paciente`?
5. Durante os 7 dias da exclusão o paciente continua no seletor e nas telas? Assumi que sim, com a faixa.
