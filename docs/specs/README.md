# Specs de construção das telas

> **23/12/2026:** `docs/contrato-de-regras.md` (versão 1, aprovada) é a base do back-end e **prevalece sobre as specs e o planejamento** no que divergir.
> Fonte da verdade visual: `prototipos/a/index.html` (direção A, 20/12/2026).
> A fundação (`00-fundacao.md`) a descreve; toda tela segue os dois.

O que cada tela tem e faz: `docs/planejamento-telas.md`. Aqui está como construir, tela a tela. Comece por `00-fundacao.md`; `_modelo.md` é o formato de toda spec.

## Ordem e andamento

| # | Spec | Por que nesta ordem | Estado |
|---|---|---|---|
| — | Entrar e cadastro | | pronta (17/12) |
| — | Início / Assistente | | pronta (17/12), faltam estados (spec 11) |
| 01 | `01-tarefas-e-registros.md` | A tela mais usada pelo cuidador e a mais "celular". Cria as peças compartilhadas e os dados de plano e registros que as outras reutilizam. | em refação (direção A); falta o "Não fiz" |
| 02 | — | Diário retirado em 22/12/2026: repetia as Tarefas. O número fica vazio para os arquivos não mudarem de nome. | removida |
| 03 | `03-plano-de-cuidados.md` | Edita o que as Tarefas já leem; os formulários maiores do sistema. | em construção (direção A) |
| 04 | `04-escala.md` | Calendário; define quem está em turno. | a fazer |
| 05 | `05-caixa-de-entrada.md` | Reúne avisos que as telas anteriores geram (turnos, atrasos, plano). | a fazer |
| 06 | `06-passagem-de-turno.md` | Junta turno, registros e pendências; liga o "Iniciar/Encerrar turno" do topo. | a fazer |
| 07 | `07-relatorio.md` | Só leitura dos dados que já existem; gráficos e impressão. | a fazer |
| 08 | `08-pessoas-e-acesso.md` | Administração; independente das demais. | a fazer |
| 09 | `09-paciente-e-consentimento.md` | Administração; independente das demais. | a fazer |
| 10 | `10-emergencia-e-sons.md` | Atravessa todas as telas; entra quando elas existem. | a fazer |
| 11 | `11-assistente-estados.md` | Completa o chat com os cartões que dependem das outras telas. | a fazer |
| 12 | `12-consultas-e-agenda.md` | Tela nova; gera lembretes que a Caixa de entrada mostra. | a fazer |
| 13 | `13-tarefas-avulsas-e-reposicao.md` | Tela nova; reutiliza lista e avisos já prontos. | a fazer |
| 14 | `14-mural-e-documentos.md` | Tela nova; anexos e recados do grupo. | a fazer |
| 15 | `15-offline-e-android.md` | Atravessa os registros das telas anteriores; entra quando existirem, junto do app Android. | a fazer |

## Ciclo de cada tela

Uma tela por vez. O orquestrador (modelo principal) só combina, delega e confere; quem executa são os agentes de `.claude/agents/`, todos em modelo mais barato.

1. **Modelo:** o usuário escolhe o modelo vendo um protótipo, não uma descrição.
2. **Designer** (`ui-ux-designer`) lê a spec e o código vizinho e fecha os detalhes visuais. Escolha em aberto volta para o usuário.
3. **Front** (`frontend-engineer`) constrói, com dados simulados em `src/api/`.
4. **Qualidade** (`code-quality`), obrigatória, lê o diff; o front corrige e ele roda de novo até aprovar. Repete depois de cada rodada de ajustes do usuário.
5. **Conferência** do orquestrador: `format:check`, `lint`, `build`, e capturas da tela em 375, 768 e 1440px.
6. **Revisão** do designer na tela rodando; o front corrige.
7. **Usuário** vê a tela e passa o feedback; os ajustes voltam ao passo 3.
8. Tela aprovada: estado "pronta" na tabela acima, e as decisões novas vão para a spec.

O `test-engineer` entra quando houver executor de testes; o `backend-engineer` e o `fullstack-engineer`, quando o back-end começar.
