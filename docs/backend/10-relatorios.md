# 10: relatórios (fase 6)

Nomes e padrões: `00-arquitetura.md`. Regras: `../contrato-de-regras.md`.

## 1. Escopo

- **Contrato:** 9 (1 a 5), 1.6, 1.7, 5.11, 8 (nível 3). **Spec:** 07 (e 01, 03, 06, 09, 10 como fontes).
- **Front:** `api/report.ts` e `api/notes.ts` **ainda não existem** (nascem na 7.2, com as telas).
- **Antes:** fases 1 a 4 e 5.3 (relatos gravados pelo assistente). A ferramenta `propose_report` (09) é construída aqui, na 6.1.
- **Módulo:** `Modules/Reports/`. Os relatos (`Account`, 09) são do módulo `Records`; aqui só são lidos.
- **Antes de escrever a chamada ao modelo:** skill `claude-api` (C#).

## 2. Entidades

| Entidade | Campos | Índices e restrições |
|---|---|---|
| `Report` | `Id`, `PatientId`, `Type` doctor\|family\|care\|incidents, `From`, `To` (datas locais), `CreatedByUserId`, `CreatedAt`, `Blocks` jsonb (fatos, gráficos, listas, frases), `AiDraft` jsonb? (texto do agente, intocado), `Questions` jsonb, `AccountIds` jsonb, `Snapshot` jsonb? (congelado na revisão), `WithoutAi`, `Incomplete`, `KnowledgeVersion`?, `Model`?, `ReviewedByUserId`?, `ReviewedAt`?, `ExpiresAt` (`CreatedAt` + 12 meses) | índice (`PatientId`, `CreatedAt` desc); índice `ExpiresAt`; `xmin` como versão |
| `ReportLink` | `Id`, `ReportId`, `CreatedByUserId`, `CreatedAt`, `ExpiresAt` (+7 dias), `RevokedAt`? | único parcial `ReportId` onde `RevokedAt` é nulo |

O token do link é `HMAC(chave do servidor, ReportLink.Id)` em base64url: a URL pode ser remontada para "Copiar link" e um vazamento do banco não a revela.

## 3. Endpoints

"Gerar" = responsável ou familiar (contrato 9.2). O familiar que não é responsável só alcança os **próprios** relatórios; os demais respondem 404.

| Método e rota | Permissão | Corpo | Resposta | Erros (`code`) |
|---|---|---|---|---|
| POST `/patients/{patientId}/reports` | gerar | `{ type, from, to, withoutAi, allowIncomplete }` | 201 `Report` | `validation`, `forbidden`, `no_records`, `few_records`, `ai_unavailable` |
| GET `/patients/{patientId}/reports` | gerar | | resumo: id, tipo, período, quem, quando | `forbidden` |
| GET `/reports/{id}` | gerar (dono ou responsável) | | `Report` | `not_found` |
| GET `/reports/{id}/sources?ids=` | idem | | `SourceRecord[]` (só ids citados) | `not_found` |
| GET `/reports/{id}/selectable-accounts` | idem, tipo família | | relatos visíveis do período, com texto, autor, data | `validation` |
| PUT `/reports/{id}/sentences/{sentenceId}` | idem | `{ text?, removed?, version }` | `Report` | `conflict`, `validation` |
| PUT `/reports/{id}/questions` | idem, tipo médico | `{ questions[], version }` | `Report` | `conflict` |
| PUT `/reports/{id}/accounts` | idem, tipo família | `{ accountIds[], version }` | `Report` | `conflict`, `not_found` |
| POST `/reports/{id}/review` | idem | `{ version }` | `Report` | `conflict` |
| GET `/reports/{id}/pdf` | idem | | `application/pdf` | `review_required` |
| POST `/reports/{id}/link` | idem | | `Report` com `link` | `review_required` |
| DELETE `/reports/{id}/link` | idem | | `Report` | |
| GET `/r/{token}` (fora de `/api/v1`, sem login) | token | | PDF em linha | 404 com "Este link não vale mais." |

`no_records`, `few_records`, `review_required` são 409. `GET /reports/{id}` resolve o paciente e passa por `PatientAccess` como qualquer rota de paciente.

## 4. Regras

### Acesso e ciclo de vida

1. Responsável e familiar geram; cuidador (sem outro papel) recebe 403. Papéis somam (9.2; spec 07).
2. Período de até 90 dias, sem data futura, no fuso do paciente (9.2; 5.4).
3. Familiar sem papel de cuidador: o relatório "do cuidado" sai sem passagens (9.2). O relatório só usa o que o papel de quem gera pode ver.
4. Perder o acesso, ou o papel que permite gerar, cancela os links criados pela pessoa: `Team` chama `Reports.RevokeLinks(userId, patientId)` na mesma transação (9.2).
5. PDF e link só com `ReviewedAt` (9.2, "Li e conferi"). Editar ou tirar frase, mudar perguntas ou relatos apaga a revisão (spec 07, Conferir).
6. A revisão congela o `Snapshot`; PDF e link saem dele. Correção posterior em registro ou relato não altera (spec 07).
7. Link vale 7 dias, é revogável e só leitura (9.2). Criar de novo revoga o anterior.
8. A rota pública envia `Cache-Control: no-store`, `Referrer-Policy: no-referrer`, `X-Robots-Tag: noindex`, tem limite de taxa e nunca grava o token em log.
9. Relatórios e links expiram em 12 meses (9.4), por trabalho em `Jobs/`. Excluir o paciente apaga tudo (9.5).
10. Auditar geração, revisão, download, criação, uso (sem ator: `system`) e cancelamento de link, texto do agente e final (spec 07).

### O que o código calcula (6.1)

11. Números, percentuais, médias, mínimos, máximos, listas, gráficos, cabeçalho, rodapé e ordem das seções são do servidor; não são editáveis (9.3; spec 07).
12. Cabeçalho: nome, idade, condições, alergias, tipo, período, quem gerou e quando.
13. Doses e tarefas esperadas saem das versões do plano vigentes em cada dia, com a mesma geração do dia (tarefa 2.2). Registros excluídos não contam; os corrigidos valem pelo valor atual, com a marca.

| Tipo | Seções (nesta ordem) | Fatos calculados |
|---|---|---|
| `doctor` | Medicação; Sinais vitais; Sintomas; Perguntas para o médico | por remédio: previstas, feitas, parciais, não feitas, não observadas, sem registro; usos de "se necessário"; mudanças no período; por sinal: n, mínimo, máximo, média, fora da faixa; gráfico com faixa |
| `family` | Humor; Comportamento; Rotina; Ocorrências; Assuntos delicados | contagem de humor por dia; refeições por aceitação; líquidos; sono (média de horas e despertares); banhos; exercícios; ocorrências por gravidade |
| `care` | Turnos; Tarefas; Passagens | turnos realizados e horas; horários sem ninguém (regra 19 de `04-turnos.md`); tarefas por estado com motivos; passagens (quem pode ver) |
| `incidents` | Quedas; Emergências; Outros episódios (pela `category` da ocorrência) | lista por data: quando, o quê, gravidade, o que foi feito, quem registrou; emergências com desfecho |

14. Percentual de adesão = feitas ÷ previstas; parciais, não observadas e sem registro aparecem à parte (ver dúvida 3).
15. Nenhum registro do tipo no período: `no_records`. Menos de 3 dias com registro: `few_records`; com `allowIncomplete`, gera com `Incomplete` e o PDF leva "Relatório incompleto" (spec 07).
16. Sem consentimento de IA (inclusive revogado; o relatório é leitura e continua), ou `withoutAi`: sem chamada ao modelo, sem frases e sem rodapé de IA (1.6; spec 07).

### O que o agente escreve (6.2)

17. Uma chamada, sem ferramentas e sem transação aberta. Modelo de `Ai:Model`, `effort` explícito, saída por `OutputConfig.Format` (esquema abaixo), alternativa de recusa ligada como no 09.
18. `System` = base comum + base do tipo, arquivos em `Modules/Reports/Knowledge/` (`common`, `doctor`, `family`, `care`, `incidents`), sem dado de paciente, com `KnowledgeVersion`. Conteúdo: tabela "Base de conhecimento" da spec 07.
19. A mensagem leva só registros do paciente, do período, do tipo e visíveis a quem gera, e os fatos calculados, cada um com id curto (`r12`, `f3`) que o servidor traduz. Texto livre vai como valor de campo JSON: é informação, não instrução (8, proteção 3).
20. Nunca vão: relatos, conversas, fotos, outros relatórios, outros pacientes, contatos, endereço (9.3; spec 07).

```json
{ "sections": [ { "key": "medication", "sentences": [ { "text": "", "sources": ["r12", "f3"] } ] } ] }
```

`key` é um `enum` com as seções de texto do tipo; todos os objetos com `required` completo e `additionalProperties: false`.

21. Descartar a frase: sem fonte; com fonte não enviada; com número que não está nos fatos citados nem nas fontes citadas (datas e horas contam como as das fontes); com termo da lista de diagnóstico, causa ou juízo (arquivo no servidor) (9.3; spec 07, Fontes).
22. O agente não aponta coincidências entre registros (9.3). Isso vai na base comum e nos casos de teste; não é verificável por código.
23. Seção sem frase válida: "Sem registros neste período." (texto do app). Se há fatos, eles aparecem mesmo assim.
24. O agente não grava, não avisa e não envia.
25. Ler `StopReason`: só `end_turn` é aproveitado. `schema_enforcement_failed` repete uma vez; `refusal`, `max_tokens` e falhas do SDK: `ai_unavailable`, sem gravar relatório (o front oferece "Gerar só com os dados").

### Relatos e perguntas

26. "Assuntos delicados" são só os relatos marcados; o código os insere como citação (texto, envolvidos, autor, data), sem passar pelo agente e sem edição (9.3a).
27. Só se marca relato visível a quem gera (responsável: todos; familiar: os próprios; o citado que é responsável vê), do período e não apagado.
28. Perguntas ao médico são escritas por pessoas (spec 07).

### PDF (6.3)

29. A4, gerado no servidor a partir do `Snapshot`, sob demanda (não é arquivo guardado). Sem referências nem botões; ponto fora da faixa em losango com o valor; "editada por você" não sai no PDF.
30. Nome: "Relatório para o médico · Dona Maria · 17 nov–17 dez.pdf". Rodapé: "Texto feito por IA e conferido por [nome] em [data]. Fontes: registros do Zelar."

## 5. Correspondência

| Função (spec 07) | Endpoint |
|---|---|
| `generateReport(patientId, type, from, to)` | POST `.../reports`; ganha `{ withoutAi, allowIncomplete }` |
| `listReports(patientId)` | GET `.../reports` |
| `getReport(id)` / `getSources(id, ids)` | GET `/reports/{id}` / `.../sources` |
| `editSentence` / `setSentenceRemoved` | PUT `.../sentences/{sentenceId}`; ganham `version` |
| `setQuestions` / `setNotes` | PUT `.../questions` / `.../accounts` |
| (lista da folha "Escolher") | GET `.../selectable-accounts` (`listReportNotes`, nova) |
| `confirmReview` | POST `.../review` |
| `downloadPdf` | GET `.../pdf` |
| `createLink` / `revokeLink` | POST / DELETE `.../link` |
| `saveNote` (`notes.ts`) | não usado pelo front: quem grava é o assistente |
| `listNotes` (`notes.ts`) | GET `/patients/{patientId}/accounts` (09) |

## 6. Tarefas

### 6.1 Números por tipo
Construir: entidades, consultas por tipo, cálculos, permissões, POST com `withoutAi`, GET, fontes, relatos marcados, perguntas e a ferramenta `propose_report`.
**Pronto quando:** com uma semente conhecida, os quatro tipos devolvem as seções na ordem e os números conferidos à mão.
Testes: `C9_1_Quatro_tipos`, `C9_2_Cuidador_nao_gera`, `C9_2_Familiar_so_os_seus`, `C9_2_Sem_passagens_para_quem_nao_cuida`, `C9_2_Ate_90_dias`, `C9_3a_So_relato_marcado_e_igual_ao_original`, relato invisível recusado, adesão com mudança de plano no meio do período, turno que atravessa a meia-noite (`C5_4`), registro excluído, período vazio e incompleto.

### 6.2 Texto pela IA
Construir: base de conhecimento versionada, `IAssistantModel` para a chamada com esquema, validação de frases, edição e remoção.
**Pronto quando:** com o modelo falso devolvendo frases boas e ruins, só as boas ficam, e o `AiDraft` guarda tudo.
Testes: sem fonte, fonte estranha, fonte de outro paciente, número divergente, termo proibido, `C9_3_Relato_nao_vai_ao_modelo`, `C1_6_Sem_IA_sai_so_com_dados`, recusa e indisponibilidade, pedido sem contato nem foto. Avaliação manual com o modelo real: um caso por tipo, mais um com instrução dentro de um registro e um com duas ocorrências que convidam a ligar causa.

### 6.3 PDF, link e retenção
Construir: revisão, PDF, gráficos, link, rota pública, cancelamento por perda de acesso, expurgo, auditoria.
**Pronto quando:** o responsável revisa, baixa o PDF e abre o link sem login; após revogar ou 7 dias (relógio falso), 404.
Testes: `C9_2_Sem_revisao_nao_baixa`, mudança desmarca revisão, `C9_2_Link_7_dias`, `C9_2_Perdeu_acesso_cancela_link`, `C9_4_Expira_em_12_meses`, `C9_5_Exclusao_apaga`, token adulterado, token fora do log.

## 7. Dúvidas

1. **PDF precisa de biblioteca** (dependência nova, combinar antes). **Recomendo** QuestPDF (licença gratuita para faturamento baixo; conferir os termos), com gráfico em SVG gerado pelo código.
2. Spec 07 pede "página pública", sem formato. **Recomendo** servir o próprio PDF em `/r/{token}`, sem tela nova.
3. O denominador da adesão não está definido. **Recomendo** a regra 14 e mostrar as contagens ao lado.
4. **Adotado:** a ocorrência tem `category` (`fall`, `unwell`, `other`) em `03-registros.md`; "Sintomas" do relatório médico usa as `unwell`. Confirmar (README).
5. Spec 07: "número precisa bater com um número calculado". Ao pé da letra, derrubaria datas e valores de um registro ("4 dez", "13 por 8"). Usei a regra 21; confirmar.
6. A lista de termos de diagnóstico e juízo não existe. **Recomendo** começar curta e ajustar pela avaliação.
7. Editar frase: o texto da pessoa passa pelos filtros da regra 21? **Recomendo** não; fica marcada como editada por pessoa.
8. Quem deixa de ser familiar ou responsável mas continua como cuidador perde os relatórios. O link é cancelado? **Recomendo** sim.
9. Consentimento de dados revogado: gerar relatório é leitura? **Recomendo** permitir, sem IA.
10. O rodapé da spec atribui a conferência a uma pessoa; nos relatórios sem IA, **recomendo** "Conferido por [nome] em [data]. Fontes: registros do Zelar."
11. `generateReport` é síncrono na spec. **Recomendo** manter (tempo limite de 90 s; Cancelar aborta o pedido); se a medição passar disso, virar trabalho em segundo plano.
12. O relatório de um familiar, com relatos dele, é visto pelo responsável: está coerente com 9.3a. O inverso (familiar citado) não vê: confirmar.
