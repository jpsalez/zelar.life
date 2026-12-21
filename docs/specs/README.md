# Specs de construção das telas

O que cada tela tem e faz: `docs/planejamento-telas.md`. Aqui está como construir, tela a tela. Comece por `00-fundacao.md`; `_modelo.md` é o formato de toda spec.

## Ordem e andamento

| # | Spec | Por que nesta ordem | Estado |
|---|---|---|---|
| — | Entrar e cadastro | | pronta (17/12) |
| — | Início / Assistente | | pronta (17/12), faltam estados (spec 11) |
| 01 | `01-tarefas-e-registros.md` | A tela mais usada pelo cuidador e a mais "celular". Cria as peças compartilhadas e os dados de plano e registros que as outras reutilizam. | pronta (20/12) |
| 02 | `02-diario.md` | Mostra o que aconteceu no dia, a partir dos registros que as Tarefas acabaram de criar; é a tela dos familiares. | a fazer |
| 03 | `03-plano-de-cuidados.md` | Edita o que as Tarefas já leem; os formulários maiores do sistema. | a fazer |
| 04 | `04-escala.md` | Calendário; define quem está em turno. | a fazer |
| 05 | `05-caixa-de-entrada.md` | Reúne avisos que as telas anteriores geram (turnos, atrasos, plano). | a fazer |
| 06 | `06-passagem-de-turno.md` | Junta turno, registros e pendências; liga o "Iniciar/Encerrar turno" do topo. | a fazer |
| 07 | `07-relatorio.md` | Só leitura dos dados que já existem; gráficos e impressão. | a fazer |
| 08 | `08-pessoas-e-acesso.md` | Administração; independente das demais. | a fazer |
| 09 | `09-paciente-e-consentimento.md` | Administração; independente das demais. | a fazer |
| 10 | `10-emergencia-e-sons.md` | Atravessa todas as telas; entra quando elas existem. | a fazer |
| 11 | `11-assistente-estados.md` | Completa o chat com os cartões que dependem das outras telas. | a fazer |

## Ciclo de cada tela

Uma tela por vez. O orquestrador (modelo principal) só combina, delega e confere; quem executa são os agentes de `.claude/agents/`, todos em modelo mais barato.

1. **Designer** (`ui-ux-designer`) lê a spec e o código vizinho e fecha os detalhes visuais. Escolha em aberto volta para o usuário.
2. **Front** (`frontend-engineer`) constrói, com dados simulados em `src/api/`.
3. **Qualidade** (`code-quality`), obrigatória, lê o diff; o front corrige e ele roda de novo até aprovar. Repete depois de cada rodada de ajustes do usuário.
4. **Conferência** do orquestrador: `format:check`, `lint`, `build`, e capturas da tela em 375, 768 e 1440px.
5. **Revisão** do designer na tela rodando; o front corrige.
6. **Usuário** vê a tela e passa o feedback; os ajustes voltam ao passo 2.
7. Tela aprovada: estado "pronta" na tabela acima, e as decisões novas vão para a spec.

O `test-engineer` entra quando houver executor de testes; o `backend-engineer` e o `fullstack-engineer`, quando o back-end começar.
