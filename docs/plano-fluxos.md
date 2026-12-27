# Fluxos fechados em 27/12/2026: contrato entre servidor e tela

Pedido do usuário. Prevalece sobre o contrato de regras, as specs e as docs de módulo no que divergir. `P` = `/api/v1/patients/{patientId}`.

## 1. Pessoas: todo familiar é cuidador

- Papéis guardados: `responsible`, `caregiver`, `family`. O servidor **completa** o que recebe (convite, troca de papel, criação do paciente): `family` ou `responsible` sempre trazem `caregiver`. Quem cria o paciente fica com os três. Migração completa vínculos e convites pendentes (responsável sem `family` e sem `caregiver` ganha os dois).
- Quem tem `family` é da família; quem só tem `caregiver` é profissional; `responsible` organiza. Todos podem entrar na escala, iniciar turno e se oferecer; todos veem passagens recebidas e fotos.
- Regras que olhavam "só familiar" (`roles is [Role.Family]`) somem. `ByFamily` = tem `family` e não tem `responsible`.
- Não aumentar ruído: dose atrasada sem ninguém em turno avisa os profissionais e, sem profissional, o responsável (como hoje). Aviso de horário vago não existe quando o paciente só tem uma pessoa. Avisos de jornada só para profissional.
- Tela: convite pergunta "Quem é?" (Da família | Profissional), parentesco, contato e "Também organiza o cuidado". A lista separa Família e Profissionais.

## 2. Adicionar tarefa

- `Days` ganha `{ "kind": "once", "date": "AAAA-MM-DD" }`: rotina de um dia só. Só em rotina, nunca em remédio; data de hoje (no fuso do paciente) em diante.
- Qualquer membro cria uma rotina `once` por `POST P/plan/items` (a rota e o corpo de hoje); muda ou apaga quem criou ou o responsável. O resto do plano continua só do responsável.
- `GET P/plan` não traz `once` de dia passado. Histórico e tarefas do dia continuam corretos.
- Tela: botão "Adicionar tarefa" com ícone de +. Escolhido o tipo, "Para fazer" (nome, hora, observação; grava a rotina `once` de hoje) ou "Já foi feita" (o formulário de registro). Ocorrência, sono e remédio só "Já foi feita".

## 3. Registro

- `reason` passa a valer também em `done`: é o motivo do atraso, opcional. Os outros estados continuam exigindo.
- Tarefa de ontem sem registro pode ser registrada na tela até 24 h depois (o responsável, sempre); o servidor já aceita. A hora proposta é a prevista.
- "Hoje" muda sozinho à meia-noite do fuso do paciente.

## 4. Passagem com observações e áudio

- `HandoffAudio`: `id` (do aparelho), paciente, turno, autor, tipo, tamanho, `seconds` (1 a 120), `createdAt`, arquivo no `IFileStore`, na pasta do paciente. Até 5 por turno, 10 MB cada. Exige consentimento ativo; não exige o de IA nem o de fotos.
- `PUT P/shifts/{shiftId}/audios/{audioId}`: multipart `audio`, `seconds`, `createdAt`. Só o dono, com o turno em andamento. 201, ou 200 no reenvio. Tipo pela assinatura do conteúdo (WebM, Ogg, MP4), a mesma checagem da transcrição.
- `DELETE P/shifts/{shiftId}/audios/{audioId}`: idem; 204, também ao repetir.
- `GET P/handoff-audios/{audioId}`: o autor, e quem pode ver a passagem do turno. `no-store`, `nosniff`.
- `Handoff.audios: { id, seconds, createdAt }[]` em todas as respostas, inclusive `draft` e `POST .../end`. O encerramento automático leva os áudios já enviados. Erros: `audio_limit` (409), `payload_too_large` (413), `shift_not_active` (409).
- Entra em exportação e expurgo, como as fotos.
- Tela: "Observações" é o primeiro bloco de quem entrega (texto e "Gravar áudio") e de quem recebe. Pode ser preenchido durante o turno; só chega à outra pessoa ao encerrar.

## 5. Emergência

- `EmergencyView.notified: { name, seenAt? }[]`: quem foi avisado e quando viu (abriu o app e recebeu a emergência, ou respondeu). A tela mostra "Ainda não viu".

## 6. Agente que aprende

- `PatientFact` substitui `PatientMemory` (a migração leva cada linha do texto antigo para um fato): `id`, paciente, `text` (até 300), autor, `via`, `createdAt`, `replacedById?`, `deletedAt?`, `version`. Busca de texto do PostgreSQL em português, sempre filtrada por paciente.
- `GET P/facts` (qualquer membro): `{ id, text, by, via, createdAt, version, canEdit }[]`, do mais novo ao mais antigo, só os vigentes. `POST P/facts` `{ id, text }`. `PUT P/facts/{id}` `{ text, version }`. `DELETE P/facts/{id}`. Muda e apaga: autor ou responsável. Saem as rotas `/memory` e `propose_memory_change`.
- Ferramentas: `remember_fact` (grava na hora, com Desfazer; pode substituir outro), `search_knowledge` (fatos, observações e motivos de registros, recados de passagem que a pessoa pode ver; nunca relatos nem conversas) e `add_delay_reason`.
- O código recusa fato com dose ou com nome de remédio do plano ou de alergia.
- A cada mensagem, os fatos que combinam com ela (e os mais recentes, até 12) entram no contexto.
- `record_care` devolve o atraso quando passa da tolerância; o agente grava e depois pergunta o motivo.
- Cartão do que aprendeu: `saved.kind = "fact"`, título "Aprendi".

## 7. Entregas de verdade, sem fornecedor fixo

- E-mail por SMTP quando `Email:Host` estiver configurado; sem ele, simulado.
- Notificação com o app fechado por Web Push (VAPID) quando as chaves estiverem configuradas.
- Transcrição por um servidor próprio do Whisper (`Transcription:Url`, multipart `file`, `language=pt`, `response_format=json`, resposta `{ text }`), sem fornecedor externo; sem a URL, simulada.
- SMS continua simulado: depende de contratar um fornecedor.

## 8. Falar em cada tela

Pedido do usuário em 27/12/2026: em cada funcionalidade, um botão para falar; o agente transcreve, entende e, ali mesmo, grava, tira a dúvida ou busca.

- `POST P/assistant/messages` aceita `screen?`: `tasks`, `schedule`, `inbox`, `handoff`, `plan`, `supplies`, `report`, `file`, `care`. Vai em "tela" no Contexto do app; serve para entender o pedido ("quem fica amanhã?" na Escala), nunca para limitar o que a pessoa pode pedir nem como permissão. Valor desconhecido é erro de validação.
- Tela: botão "Falar" (ícone de microfone) ao lado da ação principal, em todas as telas do paciente, no computador e no celular. Um toque começa a gravar; ao parar, transcreve e envia sozinho. Um painel na própria tela mostra o que foi entendido, a resposta e os cartões de sempre (Desfazer, Confirmar, opções), e aceita continuar por voz ou texto. Nada navega. O que o agente gravou aparece na tela sem recarregar.
- É a mesma conversa do Assistente, com as mesmas regras de privacidade. Sem consentimento de IA, o botão não aparece.
- Na Passagem, `add_handoff_note` guarda uma observação de texto do turno em andamento: `Handoff.notes: { id, text, createdAt }[]`, junto dos áudios, com Desfazer; `DELETE P/shifts/{shiftId}/notes/{noteId}` antes de encerrar. O campo `note`, escrito à mão, continua.
