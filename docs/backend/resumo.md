# Zelar AI: back-end em resumo

23/12/2026, para revisão. Detalhes nos demais arquivos de `docs/backend/`.

## Arquitetura

```
Site e app Android (React)
          │  HTTPS, JSON, token
          ▼
API ASP.NET Core (um processo só)
  ├─ módulos ──► PostgreSQL
  ├─ tarefas agendadas (avisos, prazos, limpeza)
  ├─ arquivos (fotos, PDFs)
  └─ IA: Claude, com ferramentas executadas no nosso servidor
          │
          └─► e-mail, push, SMS, voz (simulados até contratar)
```

| Decisão | Escolha |
|---|---|
| Base | .NET 11, EF Core, PostgreSQL 17 no Docker |
| Forma | Monólito, uma pasta por módulo, sem camadas extras |
| Permissão | Conferida no servidor em toda operação e ferramenta da IA |
| Sem internet | O aparelho cria o identificador; reenviar não duplica |
| Tarefas do dia | Calculadas do plano e dos registros, não gravadas |
| IA | Grava com desfazer ou propõe e espera confirmação; emergência é regra fixa, sem IA |
| Testes | xUnit com PostgreSQL real; cada regra do contrato tem teste |

## O que construir e o que você recebe

| Fase | Construir | Entrega: o que dá para testar |
|---|---|---|
| 0. Base | Projeto, banco, erros, relógio, auditoria | API no ar com um teste passando |
| 1. Acesso | Cadastro, login, pacientes, ficha, consentimento, papéis, convites, exportar e excluir | Criar conta, cadastrar um idoso e convidar a família; cada papel só faz o que pode |
| 2. Cuidado | Plano e medicação, tarefas do dia, registros, correção, fotos, envio sem internet | Montar o plano, ver o dia e registrar doses sem duplicar |
| 3. Turnos | Turno, escala, "me prontifico", passagem, avisos de carga | Escalar, assumir o turno e passar o recado |
| 4. Avisos | Caixa de entrada, lembretes, atrasos, resumo do dia, emergência, push, SMS | Dose atrasada avisa; emergência chega a todos até alguém responder |
| 5. Assistente | Conversa, consultas, ações com confirmação, foto da receita, voz | Perguntar "como foi ontem?" e registrar falando |
| 6. Relatórios | Médico, família, cuidado e ocorrências | Gerar o PDF e o link de 7 dias |
| 7. Publicação | Ligar o front, telas que faltam, hospedagem, APK | Usar o produto de verdade no celular |
| 8. Reposição | Lista de insumos faltando | Avisar que acabou a fralda |

## Como é construído

Uma tarefa por vez, um agente novo para cada: **construir → testar → revisar → commit local**. Paro no fim de cada fase para você testar. Sem push.

## O que preciso de você

| Quando | Decisão |
|---|---|
| Para começar | Aprovar .NET 11, PostgreSQL e as regras da seção 14 do contrato, menos o convite por e-mail ou telefone |
| Já | Procurar um advogado (LGPD e quem consente pelo idoso) |
| Fase 4 | Fornecedor de SMS e conta no Firebase |
| Fase 5 | Chave do Claude. Estimativa por paciente: US$ 23 por mês (Opus) ou US$ 12 (Sonnet) |
| Fase 7 | Onde hospedar |
