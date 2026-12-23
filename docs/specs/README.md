# Specs de construção das telas

> **23/12/2026:** `docs/contrato-de-regras.md` (versão 1, aprovada) é a base do back-end e **prevalece sobre as specs e o planejamento** no que divergir.
> Fonte da verdade visual: `prototipos/a/index.html` (direção A, 20/12/2026).
> A fundação (`00-fundacao.md`) a descreve; toda tela segue os dois.

O que cada tela tem e faz: `docs/planejamento-telas.md`. Aqui está como construir, tela a tela. Comece por `00-fundacao.md`; `_modelo.md` é o formato de toda spec.

## Ordem e andamento

**Decisão de 23/12/2026:** o front agora tem só as telas que já existem. Caixa de entrada, Passagem de turno, Relatório e Reposição são implementados **depois que o back-end estiver pronto**. Consultas e agenda, tarefas avulsas, mural, documentos e a tela "Aconteceu algo" saíram do produto.

### Front agora

| # | Spec | Estado |
|---|---|---|
| — | Entrar e cadastro | pronta (17/12) |
| — | Escolher paciente (spec 09) | construída |
| — | Assistente (spec 11) | construído, faltam estados |
| 01 | `01-tarefas-e-registros.md`, tarefas do dia e registros | construída |
| 03 | `03-plano-de-cuidados.md` | construído |
| 04 | `04-escala.md` | construída |
| 09 | `09-paciente-e-consentimento.md`, "Escolher paciente", "Ficha" e "Família e cuidadores" | construída em parte |
| 10 | `10-emergencia-e-sons.md`, Emergência | construída em parte |
| 11 | `11-assistente-estados.md` | em construção |

### Depois do back-end

| # | Spec | O que é |
|---|---|---|
| 05 | `05-caixa-de-entrada.md` | Avisos num lugar só |
| 06 | `06-passagem-de-turno.md` | Recado, resumo e pendências na troca de turno |
| 07 | `07-relatorio.md` | Quatro tipos de relatório em PDF, montados por agente |
| 13 | `13-tarefas-avulsas-e-reposicao.md` | Só a lista de Reposição de insumos |
| 15 | `15-offline-e-android.md` | Offline e app Android (depende da API real) |

### Sem tela própria ou retiradas

- 02 (Diário, retirado em 22/12) e 08 (unida à 09): os números ficam vazios.
- 12 (Consultas) e 14 (Mural e Documentos): retiradas em 23/12.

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
