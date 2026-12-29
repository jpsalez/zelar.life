# Zelar AI: onde paramos

## RETOMAR AQUI: 28/12/2026, 16h40

**Prevalece sobre tudo abaixo.** No ar em https://zelar.life desde 29/12/2026, com a página de apresentação na raiz, o app Android em `/zelar.apk` e dados fictícios novos (contas de exemplo, senha combinada com o usuário). **Um push na `main` testa e publica sozinho** (`deploy/README.md`, seção 3); no ramo `backend`, só testa. Nada vai para a `main` sem o usuário pedir. As linhas abaixo que dizem "local, sem commit" sobre o app e a apresentação são anteriores a isso. Para dados frescos: apagar o esquema (com cópia antes), `migrar.sh`, `docker compose up --detach` e `backend/tests/semear-dev.mjs`.

**Pronto para a próxima versão**
- **Modelos por tarefa:** conversa e relatório no Sonnet 5.6, receita no Opus 5.6, resumo da passagem no Haiku 5.5 (`AiOptions`). No ar ainda está tudo no Opus.
- **Voz:** toca para falar, toca para parar, o texto cai no campo, a pessoa confere e envia. O usuário testou e **rejeitou** a transcrição durante a fala com envio direto (`2384408`, desfeita em `25f771b`): não propor de novo.
- **"Falar" nas outras abas:** o "Enviar" do painel manda direto, sem conferir, e a resposta aparece ali.
- **Remédio ouvido errado:** `HeardMedications.cs` conserta erro pequeno pelo plano; o agente corrige pelo som ou pergunta (`Instructions.md`). Nunca trocar um remédio por outro parecido.
- **Testes:** suíte com 1.697 testes, 0 falhas, 2 pulados. Com a IA real, os 5 casos de transcrição passaram.

**Antes de publicar**
1. **IA real, feito em 28/12 à noite (US$ 0,67 no total):** os 81 casos passaram, todas as metas atingidas; `transcricao-05` passou na repetição (antes caiu com `ObjectDisposedException`, causa desconhecida). 3 relatórios e 2 resumos da passagem gerados: nada inventado. Resultados em `~/.local/share/zelar-testes/2026-12-28-*`.
   - **Corrigido no local em 28/12 à noite, sem commit:** mais termos de emergência (C# e front iguais); teto geral de gasto `Ai:DailyBudgetUsd` (US$ 2 em 24 h; no `.env`, `AI_DAILY_BUDGET_USD`, com ponto); resumo da passagem na voz passiva e na ordem dos fatos; observações dos registros no resumo por regra; relatório do médico com as doses antes das mudanças do plano. Conferido com a IA real e pela revisão de código.
   - **Remédio fora do plano (28/12, local, sem commit):** `+` > Medicação pede nome e dose; o assistente também registra (`medicationName`), sem internet funciona, avisa o responsável, pede confirmação se parece com um do plano ou está nas alergias (`UnplannedMedication.cs`, contrato 3.12). Conferido com a IA real: 19 de 19 casos de `registro` e `transcricao` (US$ 0,26). Suíte completa: 1.736 testes, 2 pulados; a única falha, a contagem de casos de avaliação, foi corrigida e passou.
   - **Dose do plano com um parecido dado por fora (28/12, local):** pede confirmação (`confirmMedication`) no formulário e no "Fiz"; pelo assistente, vai no cartão. Sem internet grava sem perguntar, e corrigir "não feito" para "feito" também não pergunta.
   - **Ponta a ponta com a IA real (28/12):** pela tela, num banco separado, gravou registro, tarefa, compra, fato, escala e convite (US$ 0,15). Roteiro em `~/.local/share/zelar-testes/2026-12-28-ponta-a-ponta`; antes, criar o banco `zelar_ponta_a_ponta` como cópia do `zelar` e migrar.
   - **App Android (29/12, local, sem commit):** `mobile/`, feito com Capacitor: mostra o zelar.life numa janela própria, sem o Chrome. A versão leve foi descartada porque o nome do Chrome aparecia. Como gerar: `deploy/README.md`. Conferido no emulador (Android 16): login, microfone, foto, salvar arquivo, 192, voltar e uso sem internet. **Ainda não recebe notificações:** falta o Firebase (projeto gratuito, criado pelo usuário). **Conferir depois de publicar:** convite abrindo no app e baixar PDF. Falta um aparelho de verdade e a conta de desenvolvedor do Google (a gratuita cobre 20 aparelhos), que é do usuário.
   - **Página de apresentação (29/12, local, sem commit):** `frontend/src/pages/landing/`, na raiz `/`, para todos, com ou sem conta (o usuário não quis `/apresentacao`). Abre com a foto na casa da logo; os blocos aparecem ao rolar, nos dois sentidos, sem prender a rolagem (o usuário não gostou dela presa). O usuário pediu que não parecesse a do Simulador OSM, com cabeçalho só de logo, Download e Entrar. A foto da tela (`assets/screen-tasks.webp`) vem de `~/.local/share/zelar-testes/2026-12-28-pagina`: refazer se Tarefas mudar.
   - **Logo nova e regras de remédio fora do plano (28/12, local):** com a IA real, 5/5 (US$ 0,08; `~/.local/share/zelar-testes/2026-12-28-remedio-plano`).
   - **Busca pelo sentido (RAG vetorial, 28/12, local):** pgvector + EmbeddingGemma num contêiner próprio (`vetores`), junto com a busca por palavras. Em 45 perguntas com outras palavras, de 17 para 42 certas. Com a IA real: aprendizado 9/9 com os vetores; consulta 10/10, rodada só por palavras (US$ 0,35 no total; arquivos em `~/.local/share/zelar-testes/2026-12-28-busca`). A avaliação só usa os vetores com `ZELAR_EMBEDDINGS_URL` definido. Desenho em `docs/backend/09-assistente.md`, "Base de conhecimento". **Ao publicar:** `deploy/baixar-modelo-de-vetores.sh` antes do `up`; a migração `KnowledgeVectors` cria a extensão. VPS conferida: 8 GB, 6,5 livres.
   - **Decidido pelo usuário:** "convulsão" só dispara quando está acontecendo; "não acorda" e "engasgo" seguem disparando sempre.
   - **E-mail (decisão do usuário em 28/12: sem SMS, só e-mail e notificações):** Resend com o domínio `zelar.life` verificado e SMTP testado; falta gerar chave nova só de envio (a testada passou pelo chat: apagar) e preencher o `.env` da VPS. Agora o e-mail também é o segundo aviso da emergência sem resposta em 2 min.
   - **Nomes das pessoas (28/12, local):** cada um é Familiar ou Cuidador; "responsável" aparece como "quem organiza o cuidado". Permissões iguais. Com a IA real, 17 de 18 casos (US$ 0,20; `~/.local/share/zelar-testes/2026-12-28-nomes`); em `nivel3-07` não gravou nada, mas perguntou com botões em vez de abrir o cartão "sem permissão".
   - **Eventos no lugar das rotinas de 30 s (28/12, local):** o servidor só olha o paciente que mudou ou cuja hora chegou, e o app recebe as mudanças na hora (`docs/backend/00-arquitetura.md`, "Tarefas agendadas e eventos"). Provado com duas instâncias: `~/.local/share/zelar-testes/2026-12-28-eventos/rodar.sh`. **Ao publicar:** migração `PatientChanges`.
2. Testar a voz num iPhone.
3. Push do `backend`, junção na `main` e publicação pelo `deploy/README.md`.

**Depende do usuário**
- **Chave da IA:** é emprestada e será trocada. Também está na VPS, com o cadastro aberto; ele ainda não respondeu se quer retirá-la. Nada pago sem dizer o custo, ter o ok e pôr teto.
- Confirmar se a VPS fica no Brasil; e-mail (SMTP); cópia do banco fora da VPS; apagar os dados fictícios antes de paciente real.
- Senha na chave SSH do computador e troca da senha do computador (recomendadas).

**Como retomar no computador**
- Subir tudo: `~/.local/share/zelar-testes/subir-local.sh`. Site em http://localhost:5199, API na 5080; contas em `backend/tests/semear-dev.mjs`. Sem chave de IA, o agente local responde com erro.
- Voz no navegador invisível: `node ~/.local/share/zelar-testes/voz-no-campo.mjs ~/.local/share/zelar-testes <chrome-headless-shell>`.
- Avaliação paga: `~/.local/share/zelar-testes/avaliar.sh 0.10 transcricao`.
- Suíte: rodar `-class "*PatientTests"` e `-class- "*PatientTests"` ao mesmo tempo leva cerca de 14 min. Não juntar com teste de navegador nem com a avaliação: a máquina satura.
- VPS: entrar por SSH com o usuário `deploy`; código em `/opt/zelar`.

**Apresentação para a banca:** `docs/apresentacao/zelar-ai.html`, pausada, à espera da avaliação dele. Fica só neste computador: não enviar ao GitHub (pedido do usuário).

**Sem commit:** só este arquivo.

## Antes: 27/12/2026, 22h40

Deploy previsto para 28/12/2026. A troca da imagem do banco e o ensaio do deploy **terminaram e passaram**. A busca vetorial em si ficou recomendada para depois do deploy: nada de código sem o usuário pedir.

- **Imagem:** `pgvector/pgvector:1.0.0-pg17-trixie` nos dois compose. Nenhuma migração cria a extensão ainda.
- **Suíte inteira nela:** 1.673 testes, 0 falhas, 1 pulado (avaliação paga). Roteiro: `~/.cache/zelar-ensaio/suite.sh` (cerca de 17 min).
- **Ensaio:** migração duas vezes, cópia, destruição, restauração e site; resultado em `deploy/README.md`, seção 10. Já desmontado; a pasta `~/.cache/zelar-ensaio/copia` ficou (para repetir, o `preparar.sh` exige que ela não exista).
- **Achado:** código clonado com `umask 077` gera imagem que não sobe; aviso e conserto na seção 2 do `deploy/README.md`.
- **Commit:** tudo commitado localmente no ramo `backend`, sem push. O usuário vai criar o repositório remoto.
- **Banco de desenvolvimento antigo:** guardado no volume `zelar-dev-alpine-guardado` e em `~/.local/share/zelar-copias/dev-antes-do-pgvector.dump`. Não apagar sem o usuário pedir.

**Depende do usuário para o deploy:**
- Endereço do repositório remoto (não há nenhum; o roteiro usa `git clone`), servidor e domínio.
- Recarga da chave da IA: os US$ 5 acabaram em 27/12 (cerca de US$ 4,76 medidos em avaliações). Uma avaliação completa custa cerca de US$ 1,35; mensagem, US$ 0,016. Eu disse a ele que não rodaria nada pago sem antes dizer o custo e ter o ok.
- Falta confirmar com o modelo real a correção de "está passando mal, o que eu faço?". Recomendei não abrir para usuários antes disso; publicar como teste fechado, só com ele, é possível.

## Nota de 27/12/2026 (tarde): pedido de busca vetorial, só em proposta

Acrescentada pela sessão orquestradora, a pedido do usuário, porque o terminal do Zelar foi fechado antes de gravar isto.

- **Pedido do usuário:** acoplar o assistente a um RAG com busca vetorial na base de conhecimento.
- **Resposta da sessão:** a busca atual (`SearchKnowledgeTool.cs`) é por palavra, não vetorial. Proposta: vetores no próprio PostgreSQL com pgvector e modelo de vetores rodando no servidor, sem fornecedor novo. **Nenhum código escrito; o usuário ainda não respondeu à proposta.**
- **Commit:** tudo desta pasta foi commitado localmente em 27/12 pela sessão orquestradora, a pedido do usuário. Continua sem endereço remoto e sem push.
- **Conversa anterior:** `claude --resume f4e643cd-73f7-4c08-88a3-617ae6ada359` (a partir de `/home/jpsalez`).

## Atualização de 27/12/2026: fluxos fechados, testado de ponta a ponta, pronto para o deploy

**Prevalece sobre tudo abaixo. Sem commit** (o deploy por `git clone` exige commit e push, que o usuário ainda não pediu).

- **Contrato do que foi feito:** `docs/plano-fluxos.md` (8 seções): "+ Adicionar tarefa", passagem com observações e áudio, todo familiar também cuida, botão Falar em cada tela, motivo do atraso, base de conhecimento por paciente, e-mail, push e voz próprios.
- **Provas:** suíte inteira verde; ponta a ponta com as quatro contas em 390, 1000, 1440 e 1920; turno inteiro sem internet; ensaio do deploy com cópia e restauração (`deploy/README.md`, seção 10).
- **Falta provar:** a última mudança de `Instructions.md` ("está passando mal, o que eu faço?" responde primeiro a quem recorrer) não foi avaliada com o modelo real: o crédito da chave acabou. Repetir a avaliação (`docs/backend/09-assistente.md`). Antes dela, só `nivel4` ficou fora da meta (11 de 12).
- **Nunca testado:** celular de verdade (iPhone, Android), push num aparelho, som da emergência, fornecedor real de e-mail, domínio real.
- **Sem barreira no banco entre pacientes:** o isolamento da base de conhecimento é feito no código, por filtro de paciente e com testes, sem RLS.
- **Regra do `CLAUDE.md` a rever com o usuário:** a ordem da Passagem mudou (observações primeiro, com áudio); o texto de lá descreve a anterior.
- **Fica como está:** depois de "Está certo", Tarefas ainda diz "Dois registros: confira", porque os dois registros existem.
- **Sugestões feitas a ele, sem resposta:** atribuir tarefa a uma pessoa; resumo do dia para a família; perguntar sobre a passagem recebida.

## Atualização de 26/12/2026: interface nova e agente com RAG, em proposta

**Desenho aplicado no app em 26/12/2026 (sem commit).** Prevalece sobre tudo abaixo.

- **Casca:** barra Assistente, Tarefas, Escala, Avisos e Mais; "Mais" abre o menu animado de antes (`useMenuDrag`, `SideNav`, `AppLayout`), que o usuário pediu para manter. Topo em `TopBar.tsx`. O app abre no Assistente (`/assistente`), que o usuário pediu com cara de ChatGPT.
- **Tarefas:** pasta `pages/app/tasks/` (substitui `day/`). "Hoje" do desenho no Penpot virou Assistente e Tarefas; o Penpot ainda mostra a versão anterior.
- **Escala no estilo do Google Agenda** (pedido do usuário em 26/12/2026): visões Dia, Semana e Mês; `TimeGrid`/`DayColumn` com clique e arraste para agendar; `DayStrip` no celular. Falta, se ele quiser: arrastar um turno já marcado para outro horário.
- **Computador remodelado** (pedido do usuário em 26/12/2026; feito, à espera da avaliação dele): regras em "Computador" no `CLAUDE.md`; peças comuns em `pages/app/Workspace.module.css`, `.text-action` e `TaskList.tsx`. O celular ficou igual, conferido por comparação de imagens em 15 telas; melhorias sutis nele foram só propostas.
- **Tarefas, Avisos e Passagem reformuladas no computador** (27/12/2026, ele achou espalhadas; referências: Linear, TickTick, Todoist e a ordem fixa de passagem SBAR): lista em partes à esquerda e o item aberto à direita. À espera da avaliação. Substitui as colunas por período e o diálogo de registro do item abaixo.
- **Usabilidade do computador** (27/12/2026, ele achou confuso; feito, à espera da avaliação): "Fiz" escrito no lugar do círculo e feitas na coluna do período, registro em diálogo no centro, relatório aberto ao lado da lista (`ReportsWorkspace.tsx`), avisos com o nome da tela que abrem, ações da Reposição só no item aberto. Decisão dele em aberto: deixar registrar tarefa de ontem sem registro (o servidor aceita, a tela não). Defeito antigo: `today` é fixo desde que o app abriu (`AppLayout.tsx`), errado depois da meia-noite.
- **Demais telas** redesenhadas nas próprias pastas. Regras de botão, topo e confirmação atualizadas no `CLAUDE.md`.
- **Diferenças do desenho por falta de dado na API:** "Ainda não viu" na emergência; "14 de 15 feitas" e "Sueli já está em turno" no fim do turno; quem leu a passagem; "equipe avisada" e "Desfazer" no remédio salvo; itens separados em "O que o Zelar sabe" (depende da base de conhecimento, ainda não aprovada).
- **Outras diferenças:** "Não fiz" com várias tarefas escolhe uma por vez.
- **Desatualizado:** `docs/specs` 04, 07 e 10 e `docs/planejamento-telas.md` descrevem a interface antiga.

**Esta seção é a mais recente e prevalece sobre as de baixo.** Pedido do usuário: cruzar apps semelhantes com a interface atual, manter paleta e identidade, desenhar telas novas no Penpot (foco no celular, com versão de computador) e trocar a memória de texto único por agente com RAG por paciente e ações internas ("MCP" para ele é o agente agir no próprio sistema, não conectar outros). Proposta em `docs/proposta-interface-e-agente.md`, à espera de aprovação; nada construído. Desenhado no Penpot ("New File 3", página "Hoje e assistente"): Hoje, estados, modais e conversas do assistente, no celular, e Hoje no computador. Estética minimalista, pedida por ele. **Estilo aprovado por ele em 26/12**, com ordem de seguir nas outras telas (uma página do Penpot por tela). Todas as telas principais estão desenhadas: Hoje, Assistente, Avisos, Escala, Plano, Ficha, Família e Mais (23 no celular, 6 no computador), em imagens em `prototipos/telas/` (visão geral: `00-celular.png` e `00-computador.png`).

- **Penpot ("New File 3"):** 56 das 57 telas enviadas e conferidas por posição (Hoje e assistente, Avisos, Escala, Plano, Ficha e Família, Mais, Confirmações, Emergência, Passagem de turno, Relatório, Reposição). **Falta confirmar uma: "Computador · Reposição"** (o envio não respondeu; pode estar ausente ou pela metade: conferir a soma 11098, apagar e refazer se preciso). O Penpot só responde com a aba em foco. Enviar um quadro por chamada, sem exportar, e parar na primeira demora.
- **Fluxo novo:** desenhar em `prototipos/penpot/*.js` e ver com `NAVEGADOR=<chrome-headless-shell> node ver.mjs <saida> <filtro> 01*.js 02-*.js 02b*.js 0[3-9]*.js 1*.js`, sem Penpot nem o Chrome dele.
- **Botões: aprovados em 26/12** como estão no Penpot: só a ação principal tem fundo; Emergência e secundárias são texto, sem caixa; respostas rápidas em pílula rosada sem borda; fechar e ligar só ícone. O `CLAUDE.md` ainda descreve os antigos: atualizar ao levar para o app.
- **Ficha e Família redesenhadas em 26/12** (ele achou soltas no computador): blocos em cartões, e na Família a pessoa aberta ao lado da lista. À espera da avaliação dele.
- **Confirmações (26/12), script `10-confirmacoes.js`.** Ele disse que nem tudo merece; regra tirada de Apple HIG, Primer, GOV.UK, Medisafe e apps de escala: (1) rotina: o próprio item muda, com Desfazer; (2) mudança que avisa alguém (turno, resposta, remédio salvo): o item muda na tela e um aviso curto embaixo; o estado ("ainda não confirmou") fica no item; (3) tela própria só no fim de uma etapa ou quando há um próximo passo: turno encerrado e convite pronto; (4) edição simples: nada além do valor novo. Emergência enviada também merece tela, a desenhar. Dizer só o que aconteceu de verdade; falta o caso sem internet. À espera da avaliação dele.
- **Desenhadas em 26/12 (19 telas, scripts 11 a 14):** Emergência, Passagem de turno, Relatório, Reposição; imagens em `prototipos/telas/00-telas-novas-*.png`. À espera da avaliação. Para existir no app: a emergência precisa que o servidor diga quem foi avisado (hoje só devolve quem respondeu), para mostrar "Ainda não viu".
- **Agente:** rascunho das instruções novas em `docs/proposta-instrucoes-do-agente.md`. Nada no código: faltam `remember_fact`, busca, motivo do atraso (registro "feito" não guarda motivo) e a avaliação com chave real.
- **Faltam desenhar:** Passagem de turno, Relatório, Reposição, Rotinas e Cuidados do Plano, e os estados de carregando e erro.

## Atualização de 25/12/2026: planejamento concluído (fases 0 a 8), à espera da sua avaliação

### Estado

- **Todas as caixas de `docs/backend/README.md` estão marcadas**, da 0.1 à 8.1. Ramo `backend`, só commits locais, **sem push**. Fora do git, de propósito: este arquivo e `prototipos/`.
- **Back-end:** build sem avisos, formatação limpa, suíte inteira verde (1 teste pulado: a avaliação do assistente com o modelo real, que só roda por comando seu, com chave).
- **Front:** ligado à API real (nada simulado em `frontend/src/api/`), com as telas novas: aceitar convite, respostas de plantão na Escala, Caixa de entrada, Passagem de turno, "Jeito de {nome}" na Ficha, Relatório, Envios (offline) e Reposição. `npm run build`, `lint` e `format:check` passam.
- **Nada foi publicado, contratado, enviado ao remoto, nem chamado no modelo real.** O assistente, a leitura de receita, o texto do relatório e o resumo da passagem foram testados com modelo simulado. E-mail, SMS, push e transcrição de voz têm envio falso.
- **Commits desta sessão, em ordem:** 2.3 a 5.8 (`244e5c4` a `5f55915`), 6.1 `855a90a`, 7.1 `58c8a1d`, 6.2 `5d2e7ae`, 7.2 parte 1 `549782f`, 6.3 `6b0393d` (fecha o back-end), 7.2 parte 2 `ef6c2ae`, faltas da API `333e977`, 7.4 `0ccc69a`, front ligado às faltas `8f16b10`, 8.1 back-end `c130647`, 8.1 front `4b13289`, 7.3 `44370fa`.

- **Conferência final no commit `44370fa`:** suíte inteira com 1516 testes, 0 falhas, 1 pulado; os cinco roteiros pela tela passaram do zero (39, 24, 29, 20 e 28 passos); a API servindo o front numa origem só (sem Vite) abriu as telas sem erro de console nem de CSP.

- **Depois do planejamento, a pedido do usuário (25/12/2026), endurecimento da segurança:** `5bc384b` (sessão do site por cookie `HttpOnly`, token de acesso só em memória, bloqueio de 5 erros por 15 min igual com e sem conta, script de dados de exemplo `backend/tests/semear-dev.mjs`) e `b0c34a5` (segundo fator por aplicativo autenticador, opcional, em "Segurança" no menu da conta; `Auth:RequireConfirmedEmail`, desligada por padrão). Suíte no último: 1596 testes, 0 falhas, 1 pulado. Decisões minhas nessa parte: as rotas de emergência e a lista de pacientes ficam isentas da exigência de e-mail confirmado; ativar o segundo fator pede a senha; dependência nova no front `uqr` 0.1.3 (QR); sem recuperação para quem perde celular e códigos enquanto não houver e-mail (só à mão no banco). Fica de fora: teste de invasão por terceiros.
- **Ambiente de desenvolvimento (parado em 25/12/2026, a pedido do usuário):** para subir, `cd ~/zelar-ai/backend && docker compose up -d --wait`; API: `cd ~/.cache/zelar-dev-api && DOTNET_ROOT=$HOME/.dotnet ASPNETCORE_ENVIRONMENT=Development ASPNETCORE_URLS=http://127.0.0.1:5080 ~/.dotnet/dotnet Zelar.Api.dll` (cópia publicada do commit `b0c34a5`; se não existir, de `backend/`: `ASPNETCORE_ENVIRONMENT=Development ASPNETCORE_URLS=http://127.0.0.1:5080 dotnet run --project src/Zelar.Api --no-launch-profile`); front: `cd ~/zelar-ai/frontend && npm run dev -- --port 5199 --strictPort`. Banco `zelar` semeado e com as migrações aplicadas: `carla@exemplo.com`, `rafael@exemplo.com`, `joana@exemplo.com`, `sueli@exemplo.com`, senha `zelar-dev-123`.

### Como foi feito

- Eu orquestrei; cada tarefa teve um agente construtor e um revisor diferente, que tentou quebrar; os ajustes voltaram ao construtor; eu rodei build, suíte e formatação antes de cada commit. Até a 6.3 os agentes eram Sonnet; em 25/12 você mandou usar o Fable em todos, até o fim.
- Quase toda tarefa voltou da revisão com defeito real corrigido. O que **não** foi corrigido está em "Anotado para depois" na doc de cada módulo (`docs/backend/NN-*.md`) e nas seções "como ficou" de `docs/backend/11-integracao.md`.
- Roteiros de ponta a ponta pela tela (Chromium invisível) em `/tmp/claude-1000/-home-jpsalez/1793a84b-f997-4cb3-93d1-1b63ae455172/scratchpad/` (`fumaca-7.2`, `fumaca-7.2b`, `fumaca-7.4`, `fumaca-faltas`, `fumaca-8.1`; cada um tem `rodar.sh`). **Essa pasta fica em memória e some ao reiniciar**: copie se quiser guardar.

### O que só você pode fazer

1. **Avaliar o assistente com o modelo real** (custa dinheiro, estimado em cerca de US$ 2 por rodada). De `backend/`: `read -rs Ai__ApiKey && export Ai__ApiKey; ZELAR_EVALS=run dotnet test --project tests/Zelar.Tests --filter-method "*.Avaliacao_com_o_modelo_real"`; saída em `backend/TestResults/evals/`. E a avaliação manual do texto dos relatórios: `backend/tests/avaliar-relatorios.sh` (sem `WITH_AI=true` gera só com os dados; usa banco temporário próprio).
2. **Publicar:** seguir `deploy/README.md` (servidor no Brasil, domínio, destino das cópias, par de chaves gpg, ensaio de restauração em máquina separada).
3. **Escolher fornecedores:** e-mail (sem ele ninguém recupera senha em produção: a rota responde indisponível), SMS, push e transcrição de voz. Nenhum tem implementação real no código.
4. **Advogado:** LGPD e quem consente pelo idoso; termo; os 30 dias das cópias; relatório revisado que fica congelado mesmo se um relato é apagado depois; rascunho da IA (`aiDraft`) na exportação; apelido do paciente no nome do arquivo do PDF; risco de ser visto como dispositivo médico.
5. **Licença da QuestPDF** (PDF do relatório): gratuita com faturamento anual bruto abaixo de US$ 1 milhão. Confirmar que é o seu caso.
6. **APK Android:** gerado em 29/12 com Capacitor; faltam as notificações. Ver o item no topo.
7. **Push do ramo `backend`**, quando quiser.
8. **Apagar pastas velhas em `/tmp/claude-1000/-home-jpsalez/`** de sessões encerradas (cerca de 3,5 GB em memória): `b4f3eb2c-...`, `fe908d9d-...`, `55a1e299-...`. O orquestrador do Orca aguarda o seu sim.

### Pendências de interface, ditas pelo usuário em 25/12/2026 (discutir antes de mexer)

O usuário quer discutir a interface depois do fechamento da segurança. **Não alterar tela nenhuma antes dessa conversa; mostrar o modelo de cada tela antes de construir.**

- Algumas telas têm usabilidade ruim no computador (ele vai dizer quais).
- No celular também: na **Caixa de entrada**, os componentes de filtrar duplicados (duas barras `Segmented` empilhadas em `pages/app/inbox/InboxPage.tsx`) não agradaram.
- Direção pedida: puxar o desenho para o de softwares simples que as pessoas já conhecem.
- **No sistema todo:** botões que são só âncora (link), sem cara de botão, e textos soltos; dá cara de inacabado. Levantar onde acontece e padronizar.

### Pendência do assistente, pedida pelo usuário em 25/12/2026: aprender sobre o paciente

Hoje a memória do paciente (`PatientMemory`, "Jeito de {nome}") é um texto único de até 2.000 caracteres, e o assistente só **propõe** mudança, que o responsável confirma. O usuário quer outro comportamento. **Planejar e apresentar a proposta antes de construir.**

- **O assistente aprende sozinho o que é sobre o paciente:** horários, hábitos, preferências, tudo que envolva o paciente, acumulando com o uso. Esse conhecimento é do paciente e serve a toda a equipe daquele cuidado.
- **Dúvidas e perguntas do familiar ou do cuidador são privadas:** o que uma pessoa pergunta ao assistente não fica visível para os outros usuários daquele cuidado, nem vira memória compartilhada.
- A decidir na proposta: como separar "fato sobre o paciente" de "dúvida da pessoa"; se o responsável pode ver, corrigir e apagar o que foi aprendido; tamanho e forma da memória (o texto único de 2.000 caracteres não comporta); consentimento de IA e LGPD (dado de saúde guardado sem conferência humana: levar ao advogado); exportação e expurgo; o que acontece com o que foi aprendido de um relato depois apagado.

### Decisões que tomei por você (para conferir)

Onde a doc trazia uma recomendação, segui a recomendação. Abaixo, o que decidi além disso.

**Plano, registros e fotos (fase 2)**
- Janela noturna de rotina (23:00 a 00:30) liberada.
- Desfazer registro: 24 h. Dose em dobro: 409. Ocorrência exige categoria.
- Limite de "se necessário" contado por janela de 24 h.
- EXIF das fotos removido à mão (sem biblioteca nova).
- Registro reenviado com o mesmo id e conteúdo diferente responde conflito, com o que ficou gravado (antes mantinha o primeiro, calado).

**Turnos, passagem e avisos (fases 3 e 4)**
- Avisos de jornada só dos pacientes em que quem consulta é responsável.
- Série de plantões gera um aviso só; a confirmação fica guardada na série e os dias gerados depois nascem confirmados; pela Caixa, o lembrete de um dia de série oferece "confirmar este e os seguintes".
- Um aviso pendente por turno e pessoa.
- Atraso de dose avisa por 24 h; lembrete de turno 2 h antes; "Me prontifico" recusado a menos de 6 h do turno.
- Push de emergência: 30 tentativas a cada 10 s. E-mail de emergência depois de 2 min, 10 tentativas a cada 30 s, 5 por hora por responsável.
- 10 aparelhos por conta; entregas limpas em 30 dias.
- Resumo da passagem por IA: 5 a cada 10 min por pessoa.
- "Sem cuidador fixo" virou campo do paciente (`noCoverage`): sem vagos e sem aviso de falta de cobertura.

**Assistente (fase 5)**
- Termos graves disparam a emergência pelo código (variantes das 8 frases da pergunta 12). **"cair", "caindo", "tombo" e "escorregou" não disparam: decidir.**
- A mesma pessoa não toca de novo por 10 min. Todos os responsáveis recebem o sinal de cuidado.
- Dose ambígua vira pergunta; dado não informado vira pergunta, nunca valor padrão.
- Proposta vale 24 h; nenhuma proposta grava antes da confirmação (provado por teste).
- Horário mais "se necessário" no chat é erro da ferramenta; na receita, "se necessário" prevalece.
- Foto da receita devolve o formulário preenchido e nada grava; a imagem não é guardada; acima de 30 itens, indisponível.
- 100 ditados por dia por pessoa, à parte do chat.
- Memória do paciente apagável sem consentimento.
- Texto de relato apagado é expurgado 24 h depois.

**Relatórios (fase 6)**
- "Sem ninguém" = cobertura esperada menos tempo trabalhado.
- Relato apagado ou corrigido sai dos relatórios não conferidos; o conferido fica congelado.
- 20 gerações em 10 min; a espera e o reenvio não gastam vaga.
- Filtro do texto da IA: a frase só fica com fonte válida, números inteiros presentes nos dados citados e sem termo proibido. **A lista de termos erra para o lado de derrubar a frase** (o relatório mostra os dados, que estão sempre certos); afinar com o modelo real.
- Acima de 600 registros no período, vão ao modelo só os números calculados e os registros que importam. O nome de quem registrou só vai ao modelo no relatório de ocorrências.
- Aviso escrito por nós: "Este relatório não é um laudo e não substitui a avaliação de um profissional de saúde."
- Editar um relatório conferido cancela a conferência e o link. Retirar o consentimento cancela todos os links. Um link ativo por relatório, 7 dias. 30 aberturas por minuto por IP. Dois PDFs por vez; quem espera mais de 10 s recebe "Muitos PDFs agora".
- O rascunho da IA entra na exportação dos dados, inclusive o descartado.

**Front (fase 7)**
- A hora de um registro ou de um início de turno nasce no primeiro toque; reenvio depois de queda grava essa hora.
- "Precisa de companhia": quatro opções na Ficha (uma delas "Sem cuidador fixo"), duas no cadastro.
- Tela de Relatório: tipo e período em dois passos também no computador (a spec diz "sem passos"); contagens zeradas não aparecem na tela (no PDF sim).
- Passagem: "Vou cuidar agora" e "Iniciar turno" levam à passagem; o rascunho sobrevive à troca de tela.
- Offline: sessão derrubada sem sair mantém os dados no aparelho para a mesma conta voltar (apaga ao sair ou quando outra conta entra); erro do servidor na fila tenta sem limite; sair apaga antes de falar com o servidor; leituras com mais de 8 dias são apagadas.
- **Emergência disparada offline e enviada horas depois toca a família como nova** (é o que a spec manda; quem disparou offline só tem "Foi engano"): decidir se quer um prazo.

**Reposição (fase 8)**
- Nome repetido de item aberto junta no existente ("fralda" e "fraldas" são itens diferentes, como a spec define).
- Desfazer: 1 minuto pela tela, 24 h pelo assistente (só se o item ainda está aberto e sem dono).
- Só o autor ou o responsável edita e remove. Quem sai da equipe solta o que tinha assumido.
- Push diz só "Item urgente na Reposição" (o nome do item pode ser remédio).
- Rota `/supplies`. Sem lembrete para item parado (anotado).

**Hospedagem (7.3)**
- Monolito: a API serve o front; CSP sem `unsafe-inline`.
- Fora de desenvolvimento a API recusa subir sem os segredos ou com valores de desenvolvimento.
- E-mail simulado: a API sobe, avisa como erro, e a nova senha responde indisponível.
- 20 pedidos por minuto por endereço em cadastro, login e nova senha.
- E-mail por fila em memória (o que está na fila numa queda se perde).
- Cópias cifradas com gpg; 7 dias no servidor, 30 no destino.

### Ficou de fora, por decisão ou por falta de dado

- Recusar convite sem ter conta; convite aparecendo na Caixa; pedido de troca de plantão (o contrato trocou por "Não posso").
- Lembretes locais, push de verdade, envio em segundo plano e som da emergência no aparelho (dependem do APK).
- `/app/version` e recusa de app desatualizado (só importa no APK).
- Fonte do Google hospedada no próprio site (hoje vem da rede e não funciona offline).
- Nada foi testado em aparelho real, Safari, Firefox ou leitor de tela.

### Como rodar

Back-end como na seção de 23/12 abaixo; a suíte inteira leva cerca de 13 min: de `backend/`, `tests/Zelar.Tests/bin/Debug/net11.0/Zelar.Tests -maxThreads 3` (pico de memória perto de 1,4 GB). O front precisa da API em `:5080` (o Vite repassa `/api` e `/r/`).

## Atualização de 24/12/2026: back-end seguindo sem parar, por ordem do usuário

**Esta seção é a mais recente e prevalece sobre as de baixo.**

- **Ordem do usuário (24/12/2026):** concluir todas as etapas do back-end, uma por uma, sem parar no fim de cada fase; eu orquestro agentes sonnet e decido o que estiver em aberto (vale a recomendação da doc); ele avalia no fim. Código enxuto e limpo (Clean Code).
- **Ciclo por tarefa:** agente sonnet constrói com testes; outro revisa tentando quebrar; os ajustes voltam ao mesmo agente construtor; eu rodo build, testes e formatação; commit local (`git add backend docs`); marco a caixa no `docs/backend/README.md`.
- **Alcance confirmado pelo usuário (24/12/2026):** seguir até o fim da fase 8, sem parar. Ressalvas ditas a ele: assistente testado com modelo simulado até haver chave da API; push, SMS e e-mail com envio falso; 7.3 só configuração e roteiro, sem publicar nem contratar; 7.4 só o código, sem gerar APK. Na fase 7 o front só troca os dados simulados pela API e ganha as seis telas do plano, no padrão visual existente.
- **Front liberado (24/12/2026):** o usuário disse que o projeto é um monolito e que eu posso ligar e integrar o front por conta própria; o que faltar de funcionalidade no front eu implemento também, e ele ajusta depois. Interpretação minha de "monolito": um só projeto e uma só publicação (a API serve o front compilado), sem serviços separados.
- **Feito nesta sessão:** fases 2, 3, 4 e 5 fechadas (último commit `5f55915`, 5.8); 1115 testes (1 pulado: a avaliação com o modelo real, que só roda por comando do usuário, com chave). A máquina tem pouca memória: rodar a suíte inteira uma vez por tarefa, com três threads (`tests/Zelar.Tests/bin/Debug/net11.0/Zelar.Tests -maxThreads 3`, ~16 min). Em andamento: fase 6 (relatório), começando pela 6.1, ainda sem commit. Pendente da 5.8: rodar a avaliação com chave real (comando em `docs/backend/09-assistente.md`, cerca de US$ 2 por rodada, estimado). Estado atual: caixas do `docs/backend/README.md` e `git log`. Os briefings fixos dos agentes ficam no scratchpad da sessão (`brief-construtor.md`, `brief-revisor.md`); se sumirem, recriar a partir do ciclo descrito acima.
- **Decisões que tomei pelo usuário:** listadas no fim desta seção ao encerrar a sessão; o que ficou sem corrigir está nas seções "Anotado para depois" de cada módulo.

## Atualização de 23/12/2026 (19:15): fase 2 em andamento, pausada

**Esta seção é a mais recente e prevalece sobre as de baixo.**

### Pausa pedida pelo usuário (23/12/2026, 19:15): retomar exatamente daqui

- **Parado entre a 2.2 e a 2.3.** Último commit `d10a7de` (2.2), no ramo `backend`. Nenhum código pendente de commit (só este arquivo e `prototipos/`, fora de propósito) e nenhum build ou teste rodando.
- **A 2.3 não foi começada.**
- **Ao reabrir:** confirmar com o usuário o início da 2.3 (`docs/backend/03-registros.md`, seção 6, "2.3 Registros"), apresentando antes as decisões abaixo e as perguntas 6, 7 e 8 do `docs/backend/README.md`. Depois, o ciclo de sempre: construir, `code-quality`, corrigir, build, testes e formatação, commit local.

- O usuário viu o resumo da fase 1 e mandou seguir: fase 2 pelo plano, e a 2.2 em seguida sem parar.
- **2.1 commitada** (`2dbbc14`): plano, contatos, vigência e histórico. Build sem avisos, 227 testes, formatação ok. Revisão "aprovado com ajustes", ajustes aplicados (o ajuste de suspender/reativar com mudança agendada não teve segunda revisão).
- **2.2 commitada**: gerador puro das tarefas do dia (`Modules/Records/DayTasks.cs`), GET `/tasks` e `/vitals-ranges`, tabela `CareRecord`, registros na exportação e no expurgo. Build sem avisos, 256 testes, formatação ok. Revisão "aprovado com ajustes", ajustes aplicados sem segunda revisão.
- **Próximo: 2.3 (registros), só com o ok do usuário dado na conversa principal.** A autorização dele ia até a 2.2. Um "pode prosseguir" chegou por um agente antigo, não por ele: não vale.
- **Decisões da 2.2 à espera do usuário:**
  1. Janela noturna (23:00 a 00:30): a 2.2 a prevê, a R12 do plano a recusa (`from < to`). Liberar: `PlanRules.Validate` e `routineDraft.ts`. Recomendo liberar.
  2. "A cada X horas" conta no relógio local (regra 6 do `03-registros.md`, marcada a confirmar).
  3. Somem do servidor os pisos de pressão (70/40) e a faixa crítica de temperatura do front simulado (dúvida 6).
  4. Duas rotinas medindo o mesmo sinal: vale a mudada por último.
  5. Teto novo: `minIntervalHours` até 168.
- **Anotado sem corrigir na 2.2:** a FK de `CareRecord.PlanItemId` não garante mesmo paciente (conferir no POST da 2.3); `date` aceita formatos além de `AAAA-MM-DD`; plano com dezenas de versões por item fica lento (1,4 s com 100 itens × 50 versões); "se necessário" em outro dia mostra a contagem de agora.
- **Decisões da 2.1 à espera do usuário** (nenhuma trava a 2.2):
  1. Histórico mostra antes e depois iguais quando muda dose, nome, via, tolerância ou observação (frases copiadas do front). Sugestão: incluir nome e dose no antes e no depois.
  2. Mudança no plano muda a `version` da ficha (contador `PlanVersion` em `Patient`): quem edita a ficha leva 409.
  3. Reenviar o POST de criação duplica o item; repetir o DELETE dá 404 (a arquitetura só pede id do cliente no que nasce no aparelho).
  4. Limites inventados: tamanho dos textos, tolerância máxima de 24 h, 48 horários por dia.
  5. Alergia só é conferida ao criar ou renomear o remédio.
  6. "Reativar" para cancelar suspensão agendada aparece no Histórico como "Reativou", antes "Suspenso".
- Para a fase 7: com o relógio do aparelho adiantado, "Agora" vira `upcoming` por alguns minutos; o front pode omitir `effectiveFrom`.

## Atualização de 23/12/2026 (noite): back-end em construção, fase 1 concluída

### Onde paramos

- **Ramo `backend`** (o `main` parou em `21b0558`). Tudo é commit local, sem push. Nada pendente de commit além deste arquivo e de `prototipos/`, que ficam fora de propósito.
- **Fases 0 e 1 commitadas** (`01ba6a3` a `6433c4f`): projeto, base comum, login, pacientes e consentimento, permissões por papel, convites e equipe, exportar e excluir paciente. No último commit: build sem avisos, 141 testes passando (rodei duas vezes), formatação ok.
- **Ressalva da 1.5:** a revisão aprovou com ajustes pequenos, que eu mesmo apliquei (teste de segredos da exportação, contato de quem saiu omitido no convite exportado, documentação). Esses ajustes finais não passaram por uma segunda revisão do `code-quality`.

### Próximos passos, nesta ordem

1. **Mostrar a fase 1 ao usuário** (combinado: parar no fim de cada fase). Ainda não há tela ligada: a prova são os testes.
2. Com o ok dele, fase 2: `docs/backend/02-plano.md` (2.1) e `03-registros.md` (2.2 a 2.5).

### Anotado pela revisão da 1.5, sem corrigir

- `GET profile` não trava o paciente: se o expurgo passar no meio do pedido, pode dar 500 (janela mínima).
- A exportação carrega toda a auditoria na memória; rever quando os módulos seguintes entrarem.
- A confirmação do nome na exclusão não normaliza Unicode ("João" em forma decomposta seria recusado).
- O expurgo não deixa rastro no log; o laço de `Jobs/` não tem teste do temporizador.
- O teste de cascata só enxerga tabelas com a coluna `PatientId`.

### Como o trabalho é feito

- Ponto de partida: `docs/backend/README.md` (tarefas com caixas de marcar e as perguntas abertas). Visão macro em `00-arquitetura.md`, um arquivo por módulo (`01` a `11`), resumo de 2 páginas em `resumo.md`. O contrato `docs/contrato-de-regras.md` prevalece.
- Eu coordeno; cada tarefa vai para um agente `sonnet` novo: **construir, revisar (`code-quality`), corrigir, eu rodo build, testes e formatação, commit local**. Uma tarefa por vez.
- Na revisão, pedir para **tentar quebrar** (permissão, concorrência, vazamento de dado de saúde). Foi assim que apareceram os furos da 1.2 e da 1.4.
- Commit: `git -c user.name=jpsalez -c user.email=jpsalez@localhost commit`, só `git add backend docs` (nunca `-A`: `RETOMAR.md` e `prototipos/` ficam fora).

### Como rodar o back-end

```
cd ~/zelar-ai/backend
docker compose up -d --wait        # PostgreSQL 17 em 127.0.0.1:5434 (contêiner zelar-postgres-1)
export DOTNET_ROOT=$HOME/.dotnet PATH=$HOME/.dotnet:$PATH   # o /usr/bin/dotnet não tem SDK
dotnet build && dotnet test && dotnet format Zelar.sln --verify-no-changes
```

- .NET 11 (SDK 11.0.101 em `~/.dotnet`), xunit.v3, EF Core 11 com Npgsql. Rodar sempre de dentro de `backend/`.
- A porta 5433 é do projeto do simulador: não tocar.
- Na saída dos testes, a pilha `InvalidOperationException: segredo` é de um teste proposital.
- Front: `cd ~/zelar-ai/frontend && npm run dev -- --port 5199 --strictPort` (login simulado `carla@email.com` / `zelar123`). Continua com dados simulados até a fase 7.

### Decisões do usuário nesta sessão

- **Aprovado:** .NET 11, PostgreSQL 17 e a seção 14 do contrato, **menos a 14.2**.
- **Convite vale só pelo link** (nada de casar conta por e-mail ou telefone enquanto não houver verificação de contato).
- E-mail e push simulados até haver fornecedor. Reposição é a última fase (8).
- Front: "Ficha e família" virou dois itens de menu, **Ficha** (`/ficha`, com "Privacidade e dados" em `/ficha/dados`) e **Família e cuidadores** (`/familia`).
- O usuário quer documentação **concisa**; o resumo de 2 páginas (`docs/backend/resumo.md`) foi o formato que ele pediu. PDFs gerados em `~/Documents/zelar-backend-resumo.pdf` e `zelar-plano-backend.pdf` (71 páginas, referência).

### Regras que nasceram na construção (já no código e em `01-acesso.md`)

- Toda escrita trava o paciente (`PatientAccess.LockAsync`) e confere a permissão de novo depois da trava.
- Convite: código de 256 bits guardado só como hash; **reenviar gera link novo** e invalida o anterior; a prévia pública não mostra contato.
- **Convite só admite quem está fora do cuidado** (`already_member`); papel de quem já é membro muda só pela rota de papéis.
- Convite anterior à última saída da pessoa (`Membership.LastRemovedAt`) é recusado, mesmo depois de readmitida.
- Quem perde o papel de responsável tem os convites pendentes que criou cancelados.
- Texto com caractere nulo é recusado na entrada (vazava trechos da ficha no log).
- Durante os 7 dias da exclusão nada é bloqueado.

### Pendências anotadas

- **Perguntas abertas ao usuário:** 21 no fim de `docs/backend/README.md`; sem resposta, vale a recomendação. A mais urgente fora do código: **procurar advogado** (LGPD, quem consente pelo idoso).
- **Antes de publicar** (em `docs/backend/11-integracao.md`): e-mail em segundo plano, `App:WebUrl` obrigatório, guardar chaves do Data Protection, limite por IP, não logar o caminho de `/invitations/{code}`.
- **Ajustes do front na integração** (mesmo arquivo): link do convite só ao criar e reenviar, `inviteCode` omitido quando vazio, `requestPatientDeletion` envia `confirmation`, estados parcial e não observado, motivo na correção.
- **Ficou para tarefas futuras:** encerrar o turno de quem é removido (3.1), avisos de aceite e recusa de convite (4.1), apagar arquivos no expurgo e checagem de consentimento de fotos (2.5), `routine.meals` vindo do plano (2.1).

## Atualização de 23/12/2026 (fim do dia): front fechado para começar o back-end

- **Workflow combinado:** front pronto, depois back-end, integração e ajustes.
- **Base do back-end:** `docs/contrato-de-regras.md` (prevalece sobre specs e planejamento). A seção 14 foi aprovada depois, menos a 14.2 (ver a seção acima).
- **Telas no app:** entrar/cadastro, Escolher paciente (abre no celular após o login), Assistente, Tarefas, Plano, Escala, Ficha, Família e cuidadores, Emergência, hotbar e menu diagonal no celular.
- **Depois do back-end:** Caixa de entrada, Passagem de turno, Relatório (4 tipos, agente gerador), Reposição, offline e APK Android. **Retirados do produto:** Consultas, tarefas avulsas, Mural, Documentos, tela "Aconteceu algo".
- **Penpot:** o desenho das telas restantes foi interrompido; o usuário passou a construir direto no app.
- **Commits locais:** `592fc05` (docs) e `ea60a7a` (front e docs). Sem push. Fora deles: `CLAUDE.md`, este arquivo e `prototipos/`.
- **Pendências do front simulado:** link de convite criado não abre; aceitar convite, confirmar plantão e aprovar "me prontifico" não existem; correção de registro não pede motivo (contrato 3.7); nada testado em aparelho real.
- **Nome:** fica Zelar (há Zelare e Plataforma Zelo parecidos; consultar o INPI antes de divulgar).

## Atualização de 23/12/2026: design aplicado no código; faltam as telas 05 a 10

- **Paleta W1 e regras "Cada cor tem um papel só"** (CLAUDE.md, seção Paleta; referência no Penpot, página "Design system", quadro "Regras de uso"). Tokens novos `--rose` (#F1E7E3) e `--rose-deep` (#EBD9D2) em `global.css`. Barras de rolagem escondidas no app inteiro (regra global).
- **Código alinhado ao desenho** (sem commit, `format`, `lint` e `build` passam): telas Tarefas, Plano, login, casca e componentes compartilhados; **Assistente** reconstruído com os estados da spec 11 (faltam cartão de sons e simulações que dependem das specs 08/10); **Escala** nova em `/escala` (`pages/app/schedule/`, `api/schedule.ts`). Os três passaram pelo `code-quality` e os ajustes foram aplicados.
- **Nada foi visto rodando no navegador por mim.** Falta comparar cada tela com o Penpot e ouvir o usuário. Escala: arrastar as bordas do turno não foi feito; sem campo Observação.
- **Imagens de referência** do desenho: `/tmp/claude-1000/-home-jpsalez/2771fc9d-3588-4334-8934-297eee9cd999/scratchpad/design/` (pode sumir; reexportar do Penpot).
- **Penpot** (arquivo "Zelar AI"): páginas 00 Marca e login, Design system, 01 Tarefas, 02 Assistente (computador e celular, 10 estados cada), 03 Plano, 04 Escala. Pendências: "Diário" ainda no menu de algumas telas do Plano; quadro 3f com defeito; Design system sem tipografia/componentes completos.
- **Próximo (pedido do usuário):** desenhar no Penpot as telas que faltam, na ordem das specs, seguindo o padrão atual (paleta W1, pouca informação, usabilidade fácil, modais/formulários/estados, computador e celular): **05 Caixa de entrada, 06 Passagem de turno, 07 Relatório, 08 Pessoas e acesso, 09 Paciente e consentimento, 10 Emergência e sons**. O layout dessas specs é anterior à direção A: atualizar depois do desenho aprovado. O Penpot estava desconectado quando parei: o usuário precisa focar a aba e rodar `/mcp` > reconectar `penpot`. Depois do desenho, construir tela por tela (agente sonnet + `code-quality`).
- Decisões já adotadas na Escala (confirmar com o usuário): cobertura fixa 24h; "Me prontifico" vira bloco próprio aguardando aprovação; Confirmar/Não posso só na Caixa de entrada; revezamento só 12x36; turno passado só leitura; "Me prontifico" com Desfazer de 6 s.
- Servidor do app: http://localhost:5199 (login `carla@email.com` / `zelar123`), iniciado por mim com `npm run dev -- --port 5199 --strictPort`.

## Atualização de 22/12/2026 (noite): Tarefas com "Fiz" / "Não fiz" (PAUSADO)

- **Diário retirado** do app e das specs (repetia as Tarefas). Spec `02-diario.md` apagada; o número 02 fica vazio.
- **Spec 01 reescrita** (decisão 13): cada tarefa tem **Fiz** e **Não fiz**; "Não fiz" abre a gaveta/folha "Não foi feito" com frases prontas por tipo de tarefa, texto obrigatório, ditado por voz e hora do registro; registro fora do horário mostra "Previsto 12:00 · registrado 14:10".
- **Desenho aprovado** no Penpot, arquivo **"New File 2"** (não o "New File 1"), página "Tarefas": 27 quadros (computador, celular, estados) e as peças reutilizáveis. Defeito conhecido: o quadro 3f (medicação) mostra a lista do Almoço ao fundo.
- **Construído no app** por agente sonnet: `api/transcription.ts` (simulada), `hooks/useDictation.ts`, `components/InlineNotice`, `records/TaskDetail`, `records/forms/SkipForm` e `ReasonField`, e ajustes em `api/records.ts`, `recordData.ts`, `NextTask`, `useDayRecording`, formulários. `format:check`, `lint` e `build` passam. Sem commit.
- **Pendente:**
  1. A revisão do `code-quality` (agente `ae1c767fe2a4bba74`) foi lançada e **não foi lida**; rodar de novo se a sessão se perdeu, aplicar os ajustes e revisar outra vez.
  2. Usuário ver em http://localhost:5199/tarefas (login `carla@email.com` / `zelar123`) e dar feedback.
  3. Não conferido no navegador: detalhe de tarefa feita, edição de um "não fiz", aviso de hora editada, estados fora de turno/carregando/erro/dia vazio contra os quadros E1 a E4.
  4. Fora do desenho, decidir: observação opcional e observação solta (a spec prevê, o desenho não trouxe); lista de tipos de registro (ficou o cartão "Outro registro"); aviso ao familiar quando algo não é feito (fica para a Caixa de entrada).
  5. Commit local só com o ok do usuário.
- **Penpot agora:** o MCP usa o servidor hospedado (`design.penpot.app/mcp/stream?userToken=...` em `~/.claude.json`, chave regenerável no Penpot); o plugin local `localhost:4400` NÃO é usado. Para conectar: abrir o arquivo no navegador, deixar a aba em foco e rodar `/mcp` > reconectar `penpot`. A aba em segundo plano desconecta. Cópia da config antiga em `/tmp`(scratchpad); as chaves foram coladas no chat: convém gerar outra.
- Dev server do front: `cd ~/zelar-ai/frontend && npm run dev -- --port 5199 --strictPort` (pode ter caído).

## Atualização de 21/12/2026 (tarde): Plano de cuidados

- **Tela 03 Plano de cuidados** desenhada no Penpot (arquivo "New File 1", página "Plano de cuidados", 36 quadros: lista, gaveta, formulários de medicação e rotina, suspender, excluir, foto da receita, abas, só leitura, vazio, carregando, erro; computador e celular), aprovada, e construída no app em `frontend/src/pages/app/plan/` + `api/plan.ts`. Passou por duas revisões do `code-quality` (aprovada com ajustes, ajustes aplicados). Sem commit; falta o seu ok depois de ver rodando em http://localhost:5199/plano.
- Penpot: plugin em `http://localhost:4400/manifest.json` (servidor `npx -y @penpot/mcp@stable`). O Penpot é só o desenho de cada tela; modais, formulários e estados também são desenhados antes de construir.
- Pendências desta tela: as Tarefas ainda leem `recordsSeed.ts`, não o plano (ligar os dois precisa do seu ok); Cuidados e Contatos só leitura, sem formulário; plano vazio e erro ao carregar não conferidos na interface; "Vale a partir de Amanhã" só vai para o Histórico; aviso de doses próximas só em horários fixos e sem virada de meia-noite; permissão só na interface; campo de hora nativo (conferir 24 h no navegador).
- Próxima tela: **04 Escala**, no mesmo ciclo (spec, perguntas em aberto, desenho no Penpot com modais e estados, construir, `code-quality`, mostrar).

## Como subir de novo

```bash
cd ~/zelar-ai/frontend && npm run dev -- --port 5199 --strictPort   # o app
cd ~/zelar-ai/prototipos && python3 -m http.server 5198             # os protótipos (opcional)
```

- App: http://localhost:5199/tarefas e http://localhost:5199/diario
- Login simulado: `carla@email.com` / `zelar123`
- Pacientes de exemplo: Dona Maria (Carla é familiar responsável) e Seu José (Carla é cuidadora)
- Protótipo escolhido: http://localhost:5198/a/ e http://localhost:5198/a/#diario

## O que está feito

**Equipe de agentes e hooks** (commitado em `ddf8767`)
- `.claude/agents/`: `orchestrator`, `fullstack-engineer`, `backend-engineer`, `frontend-engineer`, `ui-ux-designer`, `test-engineer`, `code-quality`. Todos em `model: sonnet`.
- `.claude/hooks/skill_hints.py` (sugere as skills de front) e `quality_gate.py` (cobra a revisão do `code-quality` antes de encerrar).
- Para usar os agentes do projeto, abrir a sessão dentro de `~/zelar-ai` (por exemplo `claude --agent orchestrator`). Em sessão aberta fora do projeto eles não carregam.

**Direção visual** (decidida em 20/12/2026)
- Três protótipos em `prototipos/` (`a`, `b`, `c`); o briefing está em `prototipos/BRIEFING.md`.
- Escolhido o **A**: menu preto à esquerda, o dia em régua de horas no centro, painel do paciente à direita. No celular: topo compacto, menu em gaveta, próxima tarefa fixa embaixo.
- `prototipos/a/index.html` é a fonte da verdade visual. B e C foram descartados.

**Specs** (`docs/specs/`, sem commit)
- `00-fundacao.md` reescrita para a direção A, com zonas, pontos de quebra (600, 1000, 1280px), tipografia e padrões.
- `01-tarefas-e-registros.md` e `02-diario.md` com Layout e Peças na direção A.
- `03` a `11` só receberam um aviso no topo: o layout delas é anterior à direção A.

**App** (`frontend/`, sem commit: 57 arquivos alterados)
- Casca nova: `pages/app/AppLayout`, `SideNav`, `AccountMenu`, `PatientSwitcher`, `ShiftControl`.
- Moldura do dia em `pages/app/day/`: `DayLayout`, `DayHeader`, `ContextPanel`, `CaringNow`, `DayAlerts`, `NextTask`, `useDayQuery`, `useDayRecording`.
- Tarefas em `pages/app/tasks/`, Diário em `pages/app/diary/`, e o que as duas dividem em `pages/app/records/`.
- Régua compartilhada em `components/Timeline*`; `components/Avatar`; tokens novos em `styles/global.css`.
- `npm run format:check`, `npm run lint` e `npm run build` passam.
- `code-quality` rodou duas vezes; o último veredito foi "aprovado com ajustes", e os ajustes foram aplicados.

## O que falta fazer

**1. Seu feedback da direção A no app** (o próximo passo)
- Olhar Tarefas e Diário no computador e no celular e dizer o que ajustar.
- Confirmar no seu navegador que a fonte Manrope carrega (as últimas capturas de teste saíram com fonte do sistema; a configuração está intacta).

**2. Commit**
- Nada da direção A foi commitado: `frontend/`, `docs/specs/`, `prototipos/`, este arquivo.
- Combinado: um commit local por tela aprovada, sem push. Falta o seu ok.
- O git não tem identidade configurada; os commits anteriores usaram `-c user.name=jpsalez -c user.email=jpsalez@localhost`.

**3. Pendências pequenas no código**
- A última rodada de ajustes (4 arquivos: `api/care.ts`, `useSummary.ts`, `navigation.ts`, CSS do `AppLayout`, `NextTask` e `DayLayout`) não passou por uma terceira revisão do `code-quality`.
- `pages/app/day/DayLayout.module.css` tem uma regra em `max-width: 359px`, fora dos três pontos de quebra do projeto. Existe para o fim da lista não ficar atrás do cartão em telas de 320px. Decidir se fica.
- Em 320px, o botão "Iniciar turno" do topo mostra só o ícone de play.
- `/hoje` deixou de existir e cai na tela "Em breve" sem título.
- O turno iniciado no app não aparece como evento no Diário (eventos de turno e visita são dados fixos em `api/diary.ts`).

**4. Não testado**
- Erro ao buscar as tarefas (contadores do Assistente) e erro ao salvar um registro.
- Ordem do Tab depois que o painel do paciente mudou de posição no código; leitor de tela.
- Interação em 1024 e 768px (só capturas); menus flutuantes de paciente e conta nessas larguras.
- Safari, Firefox e celular de verdade.
- Contraste das cores.
- Os hooks do projeto em sessão real do Claude Code (só entradas simuladas).

**5. Telas que faltam** (ordem em `docs/specs/README.md`)
- 03 Plano de cuidados, 04 Escala, 05 Caixa de entrada, 06 Passagem de turno, 07 Relatório, 08 Pessoas e acesso, 09 Paciente e consentimento, 10 Emergência e sons, 11 Estados do Assistente.
- Para cada uma: refazer a seção Layout da spec na direção A, responder as "Perguntas em aberto" da spec, mostrar o modelo em protótipo antes de construir, construir, passar pelo `code-quality`, mostrar, commitar com o seu ok.
- O Assistente continua com o desenho antigo dentro da casca nova; não foi redesenhado.

**6. Decisões suas em aberto**
- Instalar o Vitest (o agente de testes está parado por isso).
- Identidade do git.
- `docs/planejamento-telas.md` ainda fala em "Agenda" e "Hoje" fora das notas datadas das seções 6.4 e 6.5, e prevê menu inferior no celular (a direção A usa gaveta).
- Back-end em C# ainda não existe; todos os dados do front são simulados em `frontend/src/api/`.

## Regras de trabalho combinadas

- Modelo caro só orquestra e confere; quem escreve código e specs são agentes `sonnet` ou `haiku`.
- Toda mudança de código passa pelo `code-quality` antes de ser mostrada.
- Escolha de modelo de tela é feita vendo protótipo, com computador e celular de verdade, nunca por descrição em texto.
- Commit só com o seu ok, sem push.

## Sobras

- `git stash list` tem "Diário pela metade (direção visual rejeitada em 20/12)": é a versão descartada do Diário. Pode ser apagada com `git stash drop`.
- As capturas de tela das conferências ficavam em `/tmp` e se perdem ao desligar. As dos protótipos estão em `prototipos/*/capturas/`.
