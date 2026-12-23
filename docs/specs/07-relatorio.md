# 07 — Relatório para o médico

> Revista em 23/12/2026 pelo `docs/contrato-de-regras.md`: período de até 90 dias, link revogável de 7 dias, relatórios guardados 12 meses e IA opcional.

- **Rota:** `/relatorio` (gerar), `/relatorio/:id` (rascunho e relatório entregue) · **Arquivos:** `frontend/src/pages/app/report/`
- **Quem usa:** Responsável gera, edita, entrega e vê o histórico; Familiar gera, entrega e vê só os seus; o papel de Cuidador sozinho não vê a tela. Papéis acumulam (tabela abaixo).
- **Planejamento:** seção 6.7 de `docs/planejamento-telas.md` (e 2.6, 3). **Esta spec muda duas decisões da 6.7**: o resumo passa a ser um texto escrito por agente de IA que cruza os registros (antes: texto fixo com fontes) e passa a existir **link com validade** (antes: só imprimir/PDF). Atualizar o planejamento junto.
- **Depende de:** spec 00; spec 01 (registros), 15 (sem internet não há relatório), 03 (plano e faixas), 06 (passagens); peças `PageHeader`, `Segmented`, `Sheet`, `StatusMessage`, `UndoToast`, `ChoiceGroup`

## Intenção

O familiar leva ao médico um resumo curto e confiável do período, escrito por um agente que **cruza** os registros (por exemplo: "a pressão subiu nos três dias em que ela recusou o almoço") em vez de só listá-los. Ação principal: **Gerar relatório**; depois, **Entregar**. Nada sai sem o responsável ler: o texto é um rascunho, cada frase mostra de onde veio e pode ser editada ou removida.

## Quem usa e permissões

| Papel | Gera e edita | Entrega (PDF, imprimir, copiar, link) | Histórico | Inclui fotos |
|---|:---:|:---:|---|:---:|
| Familiar responsável | sim | sim | todos do paciente | sim |
| Familiar | sim | sim | só os que ele gerou | não |
| Cuidador | não | não | não | não |

- Gerar e entregar exigem internet. Pelo Assistente, é ação de nível 3: propõe e espera confirmação.
- O Cuidador abrindo `/relatorio` vê "Este relatório é para a família." com link para o Assistente. Ele não perde nada: a passagem de turno (spec 06) cobre o repasse entre quem cuida.
- Só o responsável cria e revoga **link**; o Familiar entrega por PDF, impressão e cópia. (Ver pergunta 1.)
- O agente só lê o que o papel de quem gera pode ver: nada de conversas privadas do Assistente.

## Layout

### Celular (base)
Quatro etapas na mesma rota, uma por vez; o topo mostra só "Passo 2 de 3" em texto (a etapa 4 é uma folha).

1. **Para quem e quando:** topo com botão de menu rosado e nome do paciente. "Período" com chips [7 dias] [30 dias] [Escolher]; o intervalo por extenso abaixo ("17 nov – 17 dez"). "Escolher" abre folha de baixo com "De" e "Até" (máximo 90 dias; "Até" não passa de hoje). Botão principal **Continuar** fixo.
2. **O que incluir:** chips de marcar (rosado desmarcado, azul-escuro marcado, ícone de visto): Medicação, Sinais vitais, Ocorrências, Alimentação, Sono, Plano. Todos marcados menos "Fotos" (só responsável). Abaixo, "Perguntas para o médico" (lista curta e "Adicionar pergunta"; entram no fim do relatório, escritas por gente, nunca pelo agente). Botão **Gerar** fixo.
3. **Rascunho:** faixa rosada "Resumo feito por IA. Revise antes de entregar." Em seguida, as seções em uma coluna; cada uma com título e frases. Cada frase tem, no fim, um número pequeno em círculo rosado (referência); tocar na frase ou no número abre folha de baixo "De onde veio" com os registros (hora, quem registrou, o que foi). Cada frase tem ainda, no toque longo ou no botão "⋯" de 44px, **Editar** e **Tirar**. Botão principal **Entregar** fixo.
4. **Entregar:** folha de baixo com quatro linhas de 52px: Baixar PDF, Imprimir, Copiar texto, Criar link (só responsável; vale 7 dias).

Histórico: link de texto "Relatórios anteriores" no fim da etapa 1; abre lista (data, período, quem gerou, "Entregue por PDF"), toque abre o relatório em leitura.

```
Etapa 3 (celular)
┌────────────────────────────┐
│ (≡)  Dona Maria            │
│ Relatório · 17 nov–17 dez  │
│ ┌ Resumo feito por IA.   ┐ │
│ └ Revise antes de entregar┘ │
│ MEDICAÇÃO                  │
│ Tomou 94% das doses. ①     │
│ As 2 doses perdidas foram  │
│ de metformina: recusou e   │
│ dormindo. ②                │
│ SINAIS VITAIS              │
│ A pressão passou de 14 por │
│ 9 em 7 dias, quase todos à │
│ noite. ③                   │
│ [   Entregar   ]           │
└────────────────────────────┘
```

### Tablet (600px ou mais)
Coluna de 40rem; as folhas de baixo viram diálogo de 32rem; botões fixos viram botões no fim do conteúdo.

### Computador (960px ou mais)
Duas zonas na central, sem etapas: à esquerda (22rem, fixa) paciente, período, chips e perguntas, com **Gerar** no pé; à direita a **folha do relatório** (cartão branco sobre linho, largura de 46rem, borda `--rule`), que mostra o rascunho. A fonte da frase abre num painel lateral de 22rem que ocupa o lugar das opções ("De onde veio", com "Voltar às opções"), sem diálogo. **Entregar** é um botão no cabeçalho da folha com menu de cartão (PDF, imprimir, copiar, link). Histórico: aba "Anteriores" ao lado de "Novo" no cabeçalho da tela.

### Impressão (A4)
`@media print`: `@page { size: A4; margin: 16mm }`; só a folha (esconde menus, opções, botões, referências em círculo); fonte 11pt; seção com `break-inside: avoid`. Cabeçalho com nome, idade, condições, alergias, período, data de geração; rodapé "Resumo feito por IA e revisado por [nome] em [data]. Fontes: registros do Zelar." Gráficos como na versão anterior (SVG, faixa normal, losango fora da faixa, valor escrito, `aria-label` com a contagem).

## Peças

| Peça | Reutiliza ou cria | Arquivo |
|---|---|---|
| Página (etapas, escolhe modo) | cria | `Report.tsx` |
| Período e chips | cria | `ReportOptions.tsx` |
| Perguntas para o médico | cria | `DoctorQuestions.tsx` |
| Rascunho (seções e frases) | cria | `ReportDraft.tsx` |
| Frase com referência e menu Editar/Tirar | cria | `ReportSentence.tsx` |
| "De onde veio" (folha ou painel) | cria | `SourcePanel.tsx` |
| Entregar (PDF, imprimir, copiar, link) | cria | `DeliverMenu.tsx` |
| Histórico | cria | `ReportHistory.tsx` |
| Gráfico de linha SVG com faixa normal | cria | `VitalsChart.tsx` |
| `PageHeader`, `Segmented`, `Sheet`, `StatusMessage`, `UndoToast` | reutiliza | `src/components/` |

## Fluxo passo a passo

1. Abrir "Relatório" no menu. Se houver mais de um paciente, o paciente é o do topo (troca por lá).
2. Escolher o período (7 dias é o padrão se há registros; senão, "Escolher").
3. Marcar o que incluir. Sem nenhum chip marcado, **Gerar** fica desabilitado: "Marque ao menos um item."
4. Tocar em **Gerar**. A tela mostra "Escrevendo o resumo…" no lugar do rascunho (espaço reservado, sem salto). O agente leva alguns segundos; o botão vira **Cancelar**.
5. O rascunho aparece com o aviso fixo "Resumo feito por IA. Revise antes de entregar." O botão **Entregar** só liga depois que a pessoa rolou ou tocou em **Li e conferi** (caixa de marcar de 44px no fim do rascunho). Isso registra a revisão.
6. Revisar: tocar numa frase mostra "De onde veio". **Tirar** remove a frase (com Desfazer por 8 s). **Editar** abre a frase em campo; frase editada ganha "editada por você" e perde a referência automática (a fonte original continua visível em "ver original").
7. **Entregar:** Baixar PDF, Imprimir, Copiar texto ou Criar link. O relatório é salvo no histórico com o texto final, o texto original do agente e quem entregou, como e quando.
8. Voltar a um relatório do histórico abre-o em leitura, com "Entregar de novo" e "Gerar outro com este período".

## Contrato do agente

O agente é chamado pelo back-end, nunca pelo navegador. Regras de segurança fixas no prompt e conferidas depois no servidor:

- **Registros:** cada um entra com seu estado (feito, parcial, não feito, não observado, com o motivo), a hora do fato e as marcas ("fora do turno", "registrado por familiar", "corrigido", "conferir: possível dose dupla", "conferir hora"). "Não observado" não conta como dose dada nem perdida.
- **Entrada:** só os registros do período e do que foi marcado, já filtrados por permissão, mais o perfil (condições, alergias), o plano vigente e suas alterações, as faixas normais e as passagens de turno. Cada item entra com `id`.
- **Saída:** JSON com seções e frases; **toda frase traz `sources`** (ids dos registros). O servidor **descarta** frase sem fonte ou com fonte inexistente, e confere números (percentuais, contagens, valores) recalculando a partir dos registros; divergência derruba a frase.
- **Só afirma o que está nos registros.** Sem diagnóstico, sem causa ("por causa de"), sem recomendação de dose ou conduta. Cruzamento é permitido como **coincidência observada** ("nos 3 dias em que recusou o almoço, a pressão do fim do dia ficou acima da faixa"), com a palavra "coincidiu" e nunca "causou". O servidor rejeita frases com termos de diagnóstico de uma lista curta.
- Exame anexado não é interpretado.
- Sem dados no período para uma seção, o agente devolve a seção vazia; o texto "Sem registros neste período." vem do app, não do agente.
- O agente não vê fotos, conversas do Assistente nem nomes de terceiros além dos de quem registrou.

## Dados

`frontend/src/api/report.ts`:

```ts
export type ReportSection = 'medication' | 'vitals' | 'incidents' | 'meals' | 'sleep' | 'plan' | 'photos'
export type ReportRequest = { from: string; to: string; sections: ReportSection[] } // datas ISO

export type ReportSentence = {
  id: string
  text: string
  sources: string[]          // ids de CareRecord, PlanChange ou Handoff; nunca vazio
  editedBy?: string          // nome, se a pessoa mudou o texto
  originalText?: string      // texto do agente, se foi editada
  removed?: boolean
}
export type ReportBlock = { section: ReportSection; sentences: ReportSentence[]; chart?: VitalsChartData }
export type VitalsChartData = { label: string; unit: string; normal: { min: number; max: number }; points: { at: string; value: number; secondary?: number }[] }

export type SourceRecord = { id: string; kind: 'record' | 'planChange' | 'handoff'; at: string; by: string; description: string }

export type ReportStatus = 'draft' | 'delivered'
export type ReportDelivery = { via: 'pdf' | 'print' | 'copy' | 'link'; by: string; at: string; link?: { url: string; expiresAt: string; revokedAt?: string } }
export type Report = {
  id: string; patientId: string; from: string; to: string; sections: ReportSection[]
  generatedBy: string; generatedAt: string
  status: ReportStatus
  reviewedBy?: string; reviewedAt?: string
  blocks: ReportBlock[]
  questions: DoctorQuestion[]
  incomplete: boolean        // poucos registros no período
  deliveries: ReportDelivery[]
}
export type DoctorQuestion = { id: string; text: string; author: string }

export function generateReport(patientId: string, request: ReportRequest): Promise<Report>   // chama o agente; 4 s simulados
export function getReport(reportId: string): Promise<Report>
export function listReports(patientId: string): Promise<Report[]>        // responsável: todos; familiar: os seus
export function editSentence(reportId: string, sentenceId: string, text: string): Promise<Report>
export function removeSentence(reportId: string, sentenceId: string): Promise<Report>
export function restoreSentence(reportId: string, sentenceId: string): Promise<Report>
export function confirmReview(reportId: string): Promise<Report>          // grava reviewedBy e reviewedAt
export function getSources(reportId: string, ids: string[]): Promise<SourceRecord[]>
export function deliverReport(reportId: string, via: ReportDelivery['via']): Promise<ReportDelivery> // exige review; link vale 7 dias
export function revokeLink(reportId: string): Promise<void>
export function addDoctorQuestion(patientId: string, text: string): Promise<DoctorQuestion>
export function listDoctorQuestions(patientId: string): Promise<DoctorQuestion[]>
```

Contrato do agente no servidor (para o back-end; no protótipo `generateReport` devolve texto fixo):

```ts
type AgentInput = { patient: { age: number; conditions: string[]; allergies: string[] }; period: { from: string; to: string }
  records: CareRecord[]; planChanges: PlanChange[]; handoffs: Handoff[]; ranges: Record<string, VitalsRange>; sections: ReportSection[] }
type AgentOutput = { sections: { section: ReportSection; sentences: { text: string; sources: string[] }[] }[] }
```

Exemplo (Dona Maria, 17 nov–17 dez): Medicação: "Tomou 94% das doses no período." (fonte: 142 registros) e "As 2 doses perdidas foram de metformina: recusou (4 dez) e dormindo (11 dez)." Sinais vitais: "A pressão passou de 14 por 9 em 7 dias, quase todos à noite." Alimentação: "Recusou o almoço em 3 dias seguidos (8 a 10 dez)." Cruzamento: "Nos mesmos 3 dias (8 a 10 dez), a pressão da noite ficou acima de 14 por 9." Plano: "A losartana passou para 2 vezes ao dia em 12 dez." Perguntas: "A dor no joelho pode ser da medicação?" (Carla), "Pode trocar o horário da metformina?" (Ana). `generateReport` espera 4 s; `deliverReport` 400 ms.

## Interações

- **Gerar** substitui um rascunho aberto só após confirmar: "Gerar de novo apaga as suas edições deste rascunho. [Gerar] [Voltar]".
- Tocar numa frase abre "De onde veio"; cada item da lista leva ao registro (folha de leitura com o histórico de edições do registro, spec 01).
- **Tirar** frase: some, `UndoToast` "Frase tirada. [Desfazer]" por 8 s.
- **Copiar texto:** copia o relatório em texto simples, sem referências, com a linha do rodapé de IA; aviso "Texto copiado."
- **Criar link:** só responsável; mostra o endereço, a validade de 7 dias ("Vale até 30 dez"), [Copiar link] e [Cancelar link]. A página do link abre sem login, só leitura, com o mesmo rodapé; ao expirar ou cancelar: "Este link não vale mais."
- **Imprimir** e **PDF:** `window.print()` com `document.title` "Relatório Dona Maria 17 nov–17 dez" (PDF próprio no servidor fica para o back-end).
- Teclado: tudo por Tab; Enter na frase abre a fonte; "⋯" abre menu com setas; Esc fecha folha, painel e menu e devolve o foco ao que abriu.

## Estados

- **Vazio** (primeira visita): "Nenhum relatório ainda. Escolha o período e toque em Gerar."
- **Carregando** (gerando): "Escrevendo o resumo…"; no histórico: "Carregando os relatórios…".
- **Erro:** "Não deu para gerar o relatório. Nada foi perdido. [Tentar de novo]".
- **IA indisponível:** "O resumo escrito não está disponível agora. Você pode levar os registros sem o resumo. [Gerar só com os dados] [Tentar de novo]". O modo "só dados" mostra os gráficos, a adesão e as ocorrências em lista, sem frases do agente.
- **Dados insuficientes no período** (menos de 3 dias com registro ou nenhuma seção marcada com dado): "Há poucos registros neste período. O resumo pode ficar incompleto." com [Escolher outro período] [Gerar mesmo assim]; o relatório leva a faixa "Relatório incompleto: confira antes de levar." Seção sem dados: "Sem registros neste período."
- **Sem internet:** "Precisa de internet para gerar o relatório."
- **Sem permissão** (Cuidador): "Este relatório é para a família." Familiar tentando "Criar link": o botão não aparece.
- **Link expirado ou cancelado:** "Este link não vale mais."
- **Entregar sem revisar:** botão desabilitado com a explicação "Marque Li e conferi para entregar."

## Segurança e LGPD

- O resumo só afirma o que está nos registros; frase sem fonte válida não existe (regra do servidor, não só do prompt). Nada de diagnóstico, causa ou conduta.
- Aviso de IA sempre visível na tela, no PDF e na impressão ("Resumo feito por IA e revisado por…").
- Auditoria por relatório: quem gerou e quando, quem revisou e quando, cada entrega (via, quem, quando), criação, uso e revogação do link, texto original do agente versus texto final. Visível ao responsável em "Histórico".
- **Minimização:** o agente recebe só o período e as seções marcadas; fotos só com consentimento de fotos (spec 09) e só do responsável. O link expõe só o relatório, nunca o app, e vale 7 dias, revogável.
- **Consentimento:** IA é opcional (spec 09). Sem ele, o relatório sai no modo "só dados", com o texto "O resumo escrito está desligado. O responsável pode ligar em Pacientes."
- **Retenção:** relatórios ficam 12 meses; a auditoria, enquanto o paciente existir. Excluir o paciente apaga tudo.
- O link e o PDF contêm dado de saúde: aviso na entrega "Este relatório tem dados de saúde. Envie só ao médico."

## Fora desta entrega

- Agente real (Claude pelo back-end), conferência de números no servidor e lista de termos de diagnóstico: back-end; aqui o texto é fixo e as fontes são simuladas.
- PDF gerado no servidor; página pública do link e sua expiração.
- Fotos no relatório (não há envio ainda; a opção existe e inclui "Sem fotos neste período.").
- "Anotar a consulta" (o responsável conta ao Assistente o que o médico disse) e atalho "Gera o relatório do último mês": spec 11.
- Envio direto por e-mail ou WhatsApp ao médico.

## Pronto quando

- Em 320px e 375px, os botões fixos não cobrem o último campo e os chips têm 44px de altura.
- "Escrevendo o resumo…" aparece ao gerar, sem salto de layout, e o rascunho traz o aviso "Resumo feito por IA. Revise antes de entregar."
- Tocar numa frase (celular) ou clicar (computador) mostra os registros de origem; nenhuma frase aparece sem referência.
- Editar, tirar e desfazer uma frase funciona; a editada mostra "editada por você".
- **Entregar** só liga após "Li e conferi"; PDF, imprimir, copiar e link funcionam; o link mostra a validade e pode ser cancelado.
- O histórico lista os relatórios com data, período, quem gerou e como foi entregue; o responsável vê todos, o Familiar só os seus.
- Cuidador vê "Este relatório é para a família."; Familiar não vê "Criar link".
- IA indisponível, dados insuficientes e erro mostram os textos acima.
- A impressão em A4 mostra só a folha, com o rodapé de IA e sem corte de gráfico; ponto fora da faixa é losango com o valor escrito.
- Sem rolagem horizontal; nenhuma dependência nova.

## Referências e o que adotamos

| App | O que faz | Decisão | Motivo |
|---|---|---|---|
| Abridge (nota clínica por IA) | Cada trecho da nota liga ao trecho da conversa de origem; o clínico revisa antes de arquivar | **Adotar** | Cada frase liga ao registro de origem e nada é entregue sem revisão; dá confiança a quem não entende de IA |
| Dexcom Clarity | Relatórios por período (2, 7, 14, 30, 90 dias), escolhe quais relatórios incluir; compartilha por código com validade | **Adaptar** | Períodos prontos em chips (7, 30, escolher) e escolha do que incluir; link com validade em vez de código |
| Medisafe | Relatório de adesão em PDF por período e remédio, enviado ao médico | **Adotar** | Adesão por remédio é o que o médico mais pede; PDF e envio simples |
| Apple Saúde (compartilhar com o médico) | O usuário escolhe quais categorias de dado compartilhar | **Adaptar** | Chips de "o que incluir"; sem sincronização contínua, só relatório pontual |
| MyChart / Epic | Portal do paciente com acesso a registros | **Descartar** | Pressupõe integração com o hospital; fora do escopo |
| mySugr, Omron Connect | Gráfico com faixa-alvo e pontos fora dela | **Adotar** | Faixa normal sombreada e ponto fora da faixa em losango; o médico lê num relance |
| Fitbit, Oura, Withings | Relatórios longos com muitas métricas | **Descartar** | Informação demais para o familiar e para o médico em uma consulta curta |
| I-PASS / SBAR | Resumo estruturado: situação, contexto, avaliação, o que fazer | **Adaptar** | Ordem curta (resumo, medicação, sinais, ocorrências, perguntas); sem "recomendação", que o app não dá |
| Caring Village, CareZone | Resumo e diário de cuidado para compartilhar | **Adaptar** | A lista "Perguntas para o médico" fica ao lado do resumo |
| Nabla, Suki | Revisão humana antes de assinar a nota | **Adotar** | "Li e conferi" registra quem revisou |

## Perguntas em aberto

1. Só o responsável cria e revoga link? O contrato define o link (revogável, 7 dias), não quem cria. Mantido só o responsável. **Depende do usuário.**
2. O agente pode apontar "coincidências" entre registros (almoço recusado e pressão alta)? O contrato pede só fatos com fonte, sem diagnóstico. **Recomendação:** sim, com "coincidiu", fonte nas duas pontas e nunca causa. **Depende do usuário.**
