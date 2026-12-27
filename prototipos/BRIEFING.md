# Protótipos de direção visual (20/12/2026)

O usuário rejeitou as telas internas construídas até aqui. Palavras dele: "a interface deve ser adaptável
tanto para desktop quanto mobile, pra desktop tá ficando uma bosta e não tem aquela vibe premium, eu quero
que tenha uma vibe sofisticada e ao mesmo tempo simples de manusear" e "siga algum modelo de software com
o mesmo intuito". Antes ele já tinha rejeitado: muita informação na tela, elementos desalinhados ("mal
indentado"), espaço mal dividido.

O que deu errado: as telas eram uma coluna estreita de celular centralizada no computador, com linhas
finas e texto solto, sem composição própria para tela grande e sem acabamento.

## O que cada protótipo entrega

Um arquivo `index.html` estático, autossuficiente (CSS e JS dentro, sem build e sem dependências; fonte
Manrope pelo Google Fonts e ícones em SVG inline), que mostra **o aplicativo inteiro em volta de duas
telas**, navegáveis entre si:

1. **Tarefas**: o que o cuidador precisa fazer hoje, com registro em um toque.
2. **Diário**: como foi o dia, para a família.

Com a casca do aplicativo (navegação, paciente atual, turno). Tem que funcionar de verdade nos dois
extremos, com composições diferentes, não a mesma coluna esticada:

- **Computador (1280px ou mais):** usa a largura. A tela tem zonas com papéis claros.
- **Celular (até 480px):** uma mão, polegar, ação principal embaixo.
- E não quebra no meio (768px, 1024px).

Interações mínimas que precisam funcionar no protótipo: trocar entre Tarefas e Diário; marcar uma tarefa
como feita (ela sai da lista de pendentes e aparece no Diário ou em "Feitas"); abrir o detalhe de uma
tarefa. O resto pode ser estático.

## Regras que não mudam

- **Paleta do projeto:** fundo branco; preto `#1D1D1F` (cerca de 30%: painéis, menu, botões principais,
  títulos); cinzas `#AAAAAA`, `#F5F5F7`, `#6E6E73` (cerca de 20%); azul `#007AFF` só em destaques (cerca
  de 10%). Vermelho `#C62828` só emergência; verde `#2E7D4F` e âmbar `#B7791F` só para estados.
- **Fonte Manrope.** A tela de entrar do projeto, que o usuário aprovou como "sofisticada", é editorial e
  sóbria: painel preto, título grande com entrelinha apertada e letter-spacing negativo, botões em
  pílula pretos, campos de linha fina, sem sombras brilhantes. As telas internas pertencem a essa família.
- **Quem usa:** familiares e cuidadores de idosos, leigos. Simples de manusear: uma ação principal
  óbvia, alvos de toque de 44px ou mais, texto de 16px ou mais para leitura, linguagem do dia a dia.
- **Pouca informação por tela**, bem agrupada, tudo alinhado numa grade visível: mesmas margens, mesmas
  colunas, ritmo vertical regular.
- **Sofisticado não é enfeitado:** nada de gradientes, brilhos, sombras coloridas, grades de cartões
  iguais, selos em pílula espalhados, ícones decorativos, emoji, caixas tracejadas, 3D. O acabamento vem
  de tipografia, proporção, espaço em branco, alinhamento e detalhes de interação (hover, foco,
  pressionar, transições curtas).
- Textos da interface em português do Brasil.

## Dados de exemplo (iguais nos três, para comparar)

Paciente: **Dona Maria**, 84 anos. Usuária: **Carla Souza**, filha e familiar responsável, em turno
desde 14:00. Cuidadora da manhã: Joana. Agora são 16:20 de domingo, 20 de dezembro.

Pendentes: 14:00 Mudança de posição (atrasada) · 16:00 Lanche · 18:00 Caminhada · 19:30 Jantar ·
20:00 Losartana 50 mg · 21:00 Sinvastatina 20 mg. Se necessário: Dipirona 500 mg (1 de 4 hoje, pode dar
a partir de 14:30).

Feitas: 07:05 Losartana 50 mg (Joana) · 07:35 Café da manhã, aceitou 3/4, 200 ml (Joana) · 09:10 Banho
de chuveiro (Joana) · 10:05 Sinais vitais, pressão 13 por 8, glicemia 110 (Joana) · 12:05 Almoço, aceitou
tudo (Joana) · 12:10 Metformina 850 mg (Joana).

Diário: resumo "Manhã tranquila. Tomou os remédios no horário e comeu bem no almoço. A mudança de
posição das 14:00 ainda não foi feita." Eventos além dos registros: 06:00 Joana iniciou o turno ·
14:00 Joana encerrou o turno e Carla assumiu · 11:20 Visita do Pedro (neto).

Menu do aplicativo: Assistente, Tarefas, Diário, Escala, Caixa de entrada (2 não lidas), Plano de
cuidados, Relatório, Pessoas, Paciente.
