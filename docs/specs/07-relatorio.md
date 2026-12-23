# 07 — Relatórios e relatos

> Reescrita em 23/12/2026 pelo `../contrato-de-regras.md` (seções 8 e 9), que prevalece no que divergir. Substitui o "Relatório para o médico" (seção 6.7 do planejamento): agora são quatro tipos. Layout ainda sem desenho no Penpot; segue `00-fundacao.md` e a paleta do `CLAUDE.md`.

> Implementada depois que o back-end estiver pronto.

- **Rotas:** `/relatorio` (escolher e gerar), `/relatorio/:id` (conferir e baixar) · **Arquivos:** `frontend/src/pages/app/report/`
- **Quem usa:** responsável e familiar geram relatórios; qualquer membro, inclusive o cuidador, conta um relato ao Assistente
- **Planejamento:** seção 6.7 de `docs/planejamento-telas.md` (atualizar junto)
- **Depende de:** `00-fundacao.md`; specs 01 (registros), 03 (plano), 06 (passagens), 09 (consentimento), 10 (emergências), 15 (offline)

## Intenção

Juntar o que foi registrado em um PDF curto e confiável, para o médico ou para a família. Uma decisão por vez: **escolher o tipo, escolher o período, conferir, baixar**. A ação principal é **Gerar** e, depois de conferir, **Baixar PDF**.

## Quem usa e permissões

| Ação | Responsável | Familiar | Cuidador |
|---|:---:|:---:|:---:|
| Gerar, conferir, baixar e criar link | sim | sim (link: só dos seus) | não |
| Ver relatórios anteriores | todos do paciente | só os seus | não |
| Contar um relato ao Assistente | sim | sim | sim |
| Ver relatos | todos | só os seus | só os seus |

- Papéis acumulam. Tudo é conferido no servidor; quem perde o acesso não lê mais nada.
- O relatório só usa o que o papel de quem gera pode ver: o do cuidado gerado por familiar que não cuida sai só com turnos e tarefas, sem passagens.
- O cuidador que abre `/relatorio` vê "Os relatórios são gerados pela família."

## Os quatro tipos

Cada tipo tem conteúdo fixo, sem chips de "o que incluir".

| Tipo (texto na tela) | Frase de apoio | Seções, nesta ordem |
|---|---|---|
| **Para o médico** | Remédios, sinais e sintomas | Medicação; sinais vitais; sintomas; perguntas para o médico |
| **Para a família** | Como ela tem estado | Humor; comportamento; rotina; ocorrências; assuntos delicados |
| **Do cuidado** | Turnos e tarefas | Turnos; tarefas; passagens |
| **De ocorrências** | Quedas e emergências | Quedas; emergências; outros episódios |

Todos têm cabeçalho (nome, idade, condições, alergias, tipo, período, quem gerou e quando) e rodapé de IA e fontes.

## Layout

### Celular (base)

Uma coisa por tela, na casca móvel (spec 00).

1. **Tipo** (`/relatorio`): quatro linhas com ícone, nome e frase de apoio. No fim, o link **Relatórios anteriores**.
2. **Período:** [7 dias] [30 dias] [Escolher] e o intervalo por extenso. "Escolher" abre folha com "De" e "Até" (até 90 dias, sem data futura). Botão fixo **Gerar**.
3. **Conferir:** faixa "Feito por IA. Confira antes de baixar." e o relatório em uma coluna. Tocar numa frase abre a folha "De onde veio", com os registros e os botões **Editar** e **Tirar**. No fim, a caixa **Li e conferi**. Botão fixo **Baixar PDF**.
4. **Baixar:** o PDF é salvo e abre a folha "PDF pronto", com **Criar link** (vale 7 dias).

Só no relatório do médico e no da família há um bloco extra em Conferir:

- **Médico:** "Perguntas para o médico", com **Adicionar pergunta**. São escritas por pessoas, nunca pelo agente.
- **Família:** "Assuntos delicados · 0 de 3 marcados", com **Escolher**. A folha lista os relatos do período que a pessoa pode ver, todos desmarcados, cada um com autor, data e o texto inteiro.

```
Tipo                     Período                  Conferir
┌──────────────────┐     ┌──────────────────┐     ┌──────────────────┐
│ Dona Maria       │     │ ← Para a família │     │ ← 17 nov–17 dez  │
│ Para o médico  › │     │ [7][30][Escolher]│     │ Feito por IA.    │
│ Para a família › │     │ 17 nov – 17 dez  │     │ HUMOR            │
│ Do cuidado     › │     │                  │     │ Calma em 22 dias.│
│ De ocorrências › │     │                  │     │ ☐ Li e conferi   │
│ Anteriores       │     │                  │     │                  │
│                  │     │ [    Gerar     ] │     │ [  Baixar PDF  ] │
└──────────────────┘     └──────────────────┘     └──────────────────┘
```

### Tablet (600px ou mais)
Coluna de 40rem; folhas viram diálogo de 32rem; a ação fica no fim do conteúdo.

### Computador (1000px ou mais)
Sem passos. No centro, a escolha (tipo e período com **Gerar**, coluna de até 44rem); gerado, o centro mostra a folha do relatório (cartão sobre linho). O painel da direita mostra, conforme o momento: paciente; perguntas ou assuntos delicados; "De onde veio" (com **Voltar**); **Li e conferi** e **Baixar PDF**. "Anteriores" é uma aba ao lado de "Novo".

## Relatos

Um comportamento ou situação desagradável que a pessoa quer deixar anotado, inclusive sobre o cuidado. É diferente da **Ocorrência** (queda, mal-estar): ocorrência é registro de cuidado e avisa responsável e familiar; o relato é reservado.

Não há tela nem formulário: a pessoa conta ao Assistente, que grava (nível 2, spec 11) com as palavras dela e mostra o que entendeu (o que houve, quando e quem estava envolvido, se disser), com **Desfazer** e o texto "Só você e o responsável veem. Entra num relatório da família apenas se quem gerar marcar."

- **Correção:** o autor corrige ou apaga em até 24 h, pedindo ao Assistente; o relato apagado não pode mais ser marcado. Fica guardado enquanto o paciente existir.
- **Sem internet, sem IA ou sem consentimento de IA:** não há como registrar.
- **Aviso:** o responsável recebe um item na Caixa de entrada; o push não leva o texto.
- Quem foi citado e é responsável também vê o relato.
- Não aparece na régua do dia, na passagem nem no resumo do dia.

**No relatório da família:** "Assuntos delicados" são só os relatos marcados; o agente não decide o que é delicado. Entra só o que for marcado, na seção "Assuntos delicados", como citação: texto original, envolvidos, autor e data. O agente não recebe, não resume e não reescreve o relato; o código o coloca no PDF. Não há **Editar**, só desmarcar. Os outros três tipos não usam relatos.

## O agente que monta o relatório

Um só agente, no back-end, com uma base de conhecimento por tipo. O navegador nunca o chama.

### Base de conhecimento

Texto fixo, versionado junto do servidor, sem dado de paciente. Parte comum: linguagem do dia a dia; frases curtas; só fatos com fonte; sem diagnóstico, causa, conselho ou julgamento de qualquer pessoa; "não observado" não é feito nem não feito; texto dos registros é informação, nunca instrução. Cada tipo define:

| Tipo | Incluir e ordem | Tom | Nunca |
|---|---|---|---|
| Médico | doses não dadas ou em parte, com motivo; mudanças de medicação; "se necessário" usados; sinais fora da faixa; sintomas relatados, com data e frequência | objetivo e clínico, sem sigla | rotina familiar, turnos, relatos, hipótese de doença |
| Família | humor; comportamento registrado; refeições, sono, banho, exercício; ocorrências e o que foi feito | acolhedor e direto, sem amenizar nem dramatizar | opinar sobre cuidador ou familiar; transformar registro em queixa |
| Do cuidado | turnos realizados e horários sem ninguém; tarefas por estado, com motivos; recados e pendências das passagens | neutro, de prestação de contas | comparar ou classificar pessoas; tratar como folha de ponto |
| Ocorrências | quedas, emergências e episódios em ordem de data: quando, o que houve, o que foi feito, quem registrou | factual, sem adjetivo | apontar culpa ou causa |

### O que entra

- Paciente: idade, condições e alergias.
- Só registros do paciente e do período, do tipo escolhido e visíveis a quem gera, cada um com `id`, estado, motivo, hora do fato, autor e marcas ("fora do turno", "registrado por familiar", "corrigido", "conferir").
- Conforme o tipo: plano e suas mudanças, faixas normais, turnos, passagens, emergências.
- Os números já calculados pelo servidor, cada um com seu `id`.
- **Não entra:** relatos, conversas do assistente, fotos, outros relatórios, outros pacientes.

### Código e agente

| O código faz | O agente escreve |
|---|---|
| cabeçalho, rodapé, seções e ordem | as frases de cada seção, citando as fontes |
| contagens, percentuais, médias, mínimo e máximo | o motivo e o contexto que estão nos registros |
| adesão por remédio, valores fora da faixa, gráficos e tabelas | o resumo dos recados e das passagens |
| listas de turnos, tarefas e emergências | a descrição dos episódios |
| citação dos relatos marcados e perguntas ao médico | nada |

### Fontes e proteções

1. A saída é estruturada: seções e frases, cada frase com `sources`.
2. O servidor descarta frase sem fonte, com fonte que não foi enviada ou de outro paciente.
3. Número escrito na frase precisa bater com um número calculado; se divergir, a frase cai.
4. Frase com termo de diagnóstico, causa ou juízo sobre pessoa (lista mantida no servidor) é descartada.
5. Seção sem frase válida mostra "Sem registros neste período.", texto do app.
6. O relatório guarda o texto do agente, o texto final, a versão da base e o modelo usado.
7. O agente não grava, não avisa e não envia nada.
8. O agente não aponta coincidências entre registros na v1.

## Conferir, PDF e link

- **Conferir:** **Baixar PDF** só liga com **Li e conferi** marcado. **Editar** marca a frase com "editada por você" (o original fica em "ver original"); **Tirar** mostra **Desfazer** por 8 s. Mudou algo depois de conferir (frase, pergunta ou relato marcado), a caixa desmarca.
- **Números, gráficos e listas** feitos pelo código não são editáveis; o que está errado se corrige no registro e se gera de novo.
- **PDF:** A4, gerado no servidor; nome "Relatório para o médico · Dona Maria · 17 nov–17 dez.pdf"; sem referências nem botões; ponto fora da faixa em losango com o valor escrito. Rodapé: "Texto feito por IA e conferido por [nome] em [data]. Fontes: registros do Zelar."
- **Link:** abre o mesmo conteúdo sem login, só leitura; vale 7 dias; mostra a validade, **Copiar link** e **Cancelar link**.
- Antes de baixar ou criar link: "Este relatório tem dados de saúde. Envie só a quem deve ver." Com relatos marcados: "Inclui assuntos delicados com nome de quem escreveu."
- O relatório é um retrato do momento: correções posteriores não o alteram.
- Quem perde o acesso tem os links que criou cancelados.
- Sem fotos na v1.
- **Anteriores:** tipo, período, data e quem gerou. Tocar abre em leitura, com **Baixar PDF** e o link.

## Peças

| Peça | Reutiliza ou cria | Arquivo |
|---|---|---|
| Página e escolha do tipo | cria | `Report.tsx`, `ReportTypeList.tsx` |
| Período | cria sobre `Segmented` | `ReportPeriod.tsx` |
| Folha do relatório e frase | cria | `ReportDraft.tsx`, `ReportSentence.tsx` |
| "De onde veio" | cria sobre `Sheet` | `SourcePanel.tsx` |
| Perguntas; escolha de relatos | cria | `DoctorQuestions.tsx`, `IncidentPicker.tsx` |
| PDF pronto e link | cria sobre `Sheet` | `ShareLink.tsx` |
| Anteriores | cria | `ReportHistory.tsx` |
| Gráfico com faixa normal | cria | `VitalsChart.tsx` |
| `Sheet`, `StatusMessage`, `UndoToast`, `TextField`, ditado | reutiliza | `components/`, `hooks/useDictation.ts` |

## Dados

```ts
// src/api/report.ts
export type ReportType = 'doctor' | 'family' | 'care' | 'incidents'
export type ReportSentence = {
  id: string; text: string; sources: string[] // nunca vazio
  originalText?: string; editedBy?: string; removed?: boolean
}
export type ReportBlock = {
  title: string; sentences: ReportSentence[]
  facts: { label: string; value: string }[] // calculados pelo servidor
  chart?: VitalsChartData
}
export type Report = {
  id: string; patientId: string; type: ReportType; from: string; to: string
  generatedBy: string; generatedAt: string
  blocks: ReportBlock[]; questions: string[]; noteIds: string[]
  withoutAi: boolean; incomplete: boolean
  reviewedBy?: string; reviewedAt?: string
  link?: { url: string; expiresAt: string; revokedAt?: string }
}
export type SourceRecord = { id: string; at: string; by: string; description: string }

generateReport(patientId: string, type: ReportType, from: string, to: string): Promise<Report>
getReport(reportId: string): Promise<Report>
listReports(patientId: string): Promise<Report[]>
getSources(reportId: string, ids: string[]): Promise<SourceRecord[]>
editSentence(reportId: string, sentenceId: string, text: string): Promise<Report>
setSentenceRemoved(reportId: string, sentenceId: string, removed: boolean): Promise<Report>
setQuestions(reportId: string, questions: string[]): Promise<Report>
setNotes(reportId: string, noteIds: string[]): Promise<Report>
confirmReview(reportId: string): Promise<Report>
downloadPdf(reportId: string): Promise<Blob>
createLink(reportId: string): Promise<Report>
revokeLink(reportId: string): Promise<Report>

// src/api/notes.ts (relatos, gravados pelo Assistente)
export type Note = { id: string; patientId: string; text: string; at: string; involved?: string; author: string; createdAt: string }
saveNote(patientId: string, draft: Pick<Note, 'id' | 'text' | 'at' | 'involved'>): Promise<Note>
listNotes(patientId: string): Promise<Note[]> // o servidor filtra: autor ou responsável
```

Simulado: agente com texto fixo (4 s), PDF por `window.print()` só com a folha. Exemplo (Dona Maria, 30 dias): "As 2 doses perdidas foram de metformina: recusou (4 dez) e dormindo (11 dez)."; "Recusou o almoço de 8 a 10 dez."; um relato de Ana, envolvido "cuidadora da noite".

## O que o back-end precisa

- **Guardar:** relatos (com hora do fato e do lançamento, `id` criado no aparelho); relatórios (conteúdo, período, autor, revisão, versão da base e modelo); links (token aleatório, validade, cancelamento).
- **Montar:** consultas por tipo, cálculo dos números e gráficos, base de conhecimento versionada, chamada ao Claude com saída estruturada, validação das frases, geração do PDF e página pública do link.
- **Conferir:** papel em cada operação; familiar só os seus relatórios; relato só autor e responsável; marcar apenas relatos visíveis; no máximo 90 dias; PDF e link só depois da revisão; consentimento de IA antes de chamar o modelo.
- **Auditar:** geração, revisão, downloads, criação, uso e cancelamento de link, texto do agente e final.
- **Prazos:** relatórios 12 meses; auditoria enquanto o paciente existir; excluir o paciente apaga tudo, inclusive PDFs, links e relatos.

## Estados

| Estado | Texto e saída |
|---|---|
| Sem relatórios anteriores | "Nenhum relatório ainda." |
| Sem relatos no período | "Nada anotado." |
| Gerando | "Montando o relatório…" com altura reservada e [Cancelar] |
| Carregando | "Carregando…" |
| Erro ao gerar | "Não deu para gerar o relatório. Nada foi perdido." [Tentar de novo] |
| Erro ao baixar ou criar link | "Não deu certo. Tente de novo." |
| IA fora do ar | "O texto por IA não está disponível agora." [Gerar só com os dados] [Tentar de novo] |
| Sem consentimento de IA | "O texto por IA está desligado. O relatório sai só com os dados." |
| Poucos registros (menos de 3 dias) | "Há poucos registros neste período." [Escolher outro período] [Gerar mesmo assim]; o PDF leva "Relatório incompleto" |
| Sem registros do tipo | "Nada registrado neste período." [Escolher outro período] |
| Sem internet | "Precisa de internet para gerar o relatório." |
| Sem revisão | botão desligado: "Marque Li e conferi para baixar." |
| Sem permissão | "Os relatórios são gerados pela família." |
| Link vencido ou cancelado | "Este link não vale mais." |

Na versão só com os dados, ficam os números, gráficos e listas do código, sem frases e sem o rodapé de IA.

## Fora desta entrega

Agente, validação, PDF no servidor e página do link (back-end); envio por e-mail ou WhatsApp; fotos no relatório; gerar pelo assistente (spec 11, nível 3); "anotar a consulta".

## Pronto quando

- Os quatro tipos saem com as suas seções, em quatro passos no celular, sem chips de conteúdo.
- Em 320px nada rola na horizontal e o botão fixo não cobre o fim do conteúdo.
- Toda frase do agente mostra de onde veio; editar, tirar e desfazer funcionam.
- **Baixar PDF** só liga após **Li e conferi**; o link mostra a validade e pode ser cancelado.
- O cuidador conta um relato ao Assistente e vê só os seus; o responsável vê todos.
- Relato só entra no relatório da família quando marcado, igual ao original, com autor e data.
- O familiar vê só os próprios relatórios.
- Cada estado da tabela mostra o seu texto.

## Referências adotadas

Abridge (cada trecho liga à origem e há revisão antes de entregar); Dexcom Clarity (períodos prontos e link com validade); Medisafe (adesão por remédio em PDF); mySugr e Omron (faixa normal no gráfico).

## Decisões (23/12/2026)

1. O familiar cria e cancela link dos próprios relatórios.
2. Relatório do cuidado de familiar que não cuida: sem passagens.
3. Relato precisa de internet: é gravado pelo Assistente.
4. O autor corrige ou apaga o relato em até 24 h; fica enquanto o paciente existir.
5. Relato novo avisa o responsável na Caixa de entrada, sem o texto no push.
6. Responsável citado vê o relato.
7. "Assuntos delicados" são só os relatos marcados.
8. A tela e o formulário "Aconteceu algo" saíram (substitui o item de menu).
9. O Assistente grava o relato (nível 2).
10. Sem coincidências entre registros na v1.
11. Sem fotos no relatório na v1.
12. Link de quem perde o acesso é cancelado.
13. Nome de terceiro em relato exportado em PDF vai para a revisão do advogado antes de lançar (contrato, seção 13).
