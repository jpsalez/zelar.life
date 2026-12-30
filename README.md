# Zelar AI

Aplicação web e móvel que organiza o cuidado de pessoas idosas em casa. Familiares e cuidadores compartilham o plano de cuidados, a escala, os registros do dia e a passagem de turno, com um assistente de Inteligência Artificial que entende relatos por voz ou por texto.

**Site:** https://zelar.life · **App Android:** https://zelar.life/zelar.apk

<img src="frontend/src/assets/screen-tasks.webp" alt="Tela de tarefas do dia no celular, com horários de remédios e rotinas" width="260">

Projeto Integrador (Desafio da Sprint 08) do curso Ford Enter, SENAI CIMATEC. Autor: João Pedro de Almeida Sales.

## O problema

Quando várias pessoas se revezam no cuidado, a informação se perde em cadernos e conversas de aplicativo: uma dose não anotada pode ser repetida, e um sintoma pode não chegar à consulta médica. O Zelar reúne tudo em um só lugar e facilita o registro no momento em que o cuidado acontece.

## O que faz

- **Tarefas do dia:** remédios e rotinas gerados pelo plano, com o que está atrasado, o que é para agora e quem fez.
- **Assistente:** registra, consulta o histórico, propõe mudanças no plano e na escala e lê receitas fotografadas.
- **Escala e passagem de turno:** horários sem cobertura, troca de turnos e resumo para quem chega.
- **Relatório em PDF** para consultas médicas e lista de reposição de itens.
- **Emergência:** avisa a equipe por regra fixa, sem depender da IA, e orienta a ligar para o 192.
- **Sem internet:** os registros ficam guardados no aparelho e são enviados depois.

O Zelar não dá diagnóstico, não indica doses e não substitui profissionais de saúde.

## Como a IA é usada

| Tarefa | Modelo | Onde roda |
|---|---|---|
| Conversa e relatório | Claude Sonnet 5.6 | API da Anthropic |
| Leitura de receitas | Claude Opus 5.6 | API da Anthropic |
| Resumo da passagem de turno | Claude Haiku 5.5 | API da Anthropic |
| Transcrição de voz | Whisper | servidor próprio |
| Busca por significado | EmbeddingGemma e pgvector | servidor próprio |

O modelo não acessa o banco: ele pede uma operação, e a API confere a permissão e os dados antes de executar. Mudanças no plano, na escala e nos acessos só são gravadas depois da confirmação da pessoa. O uso da IA depende de consentimento e tem limite diário de gasto.

## Arquitetura

Monólito modular: uma API serve o site e concentra as regras de negócio.

```mermaid
flowchart LR
    U[Navegador ou app Android] -->|HTTPS| C[Caddy]
    C --> A[API ASP.NET Core]
    A --> P[(PostgreSQL + pgvector)]
    A --> W[Whisper]
    A --> E[EmbeddingGemma]
    A -->|HTTPS| M[Claude]
```

| Pasta | Conteúdo |
|---|---|
| `frontend/` | React 19, TypeScript e Vite |
| `backend/` | C# com ASP.NET Core 11, Entity Framework Core e testes |
| `mobile/` | App Android com Capacitor |
| `deploy/` | Docker Compose e roteiro de publicação |
| `docs/` | Regras de negócio, especificações e desenho do back-end |

## Como rodar

É preciso ter Docker, .NET SDK 11 e Node.js 22 ou mais novo.

```bash
# banco de dados
cd backend
docker compose up --detach --wait
dotnet restore
dotnet tool restore
dotnet ef database update --project src/Zelar.Api

# API, em http://localhost:5080
dotnet run --project src/Zelar.Api
```

Em outro terminal:

```bash
# site, em http://localhost:5173
cd frontend
npm ci
npm run dev
```

Com a API no ar, `node backend/tests/semear-dev.mjs` cria pacientes e contas fictícias e mostra como entrar.

O assistente precisa de uma chave da Anthropic na variável `Ai__ApiKey` da API. Sem ela, as demais telas funcionam normalmente.

## Testes

```bash
dotnet run --project backend/tests/Zelar.Tests
```

Os testes do servidor usam um PostgreSQL real, o mesmo do `docker compose` acima. A execução de 29/12/2026 teve 1.765 testes, sem falhas e com dois não executados. O assistente também foi avaliado com o modelo real em 81 casos de uso.

Cada envio à `main` passa pelo GitHub Actions, que confere a formatação, compila, testa e publica. Se a versão nova não responder, a anterior volta ao ar.

## Documentação

- [Contrato de regras de negócio](docs/contrato-de-regras.md)
- [Arquitetura do back-end](docs/backend/00-arquitetura.md)
- [Assistente](docs/backend/09-assistente.md)
- [Publicação](deploy/README.md)
