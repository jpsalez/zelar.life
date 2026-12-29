export type LegalDocument = 'terms' | 'privacy'

type LegalText = {
  title: string
  sections: { heading: string; text: string }[]
}

// Só promete o que o sistema faz: mudou a regra no código, muda aqui.
export const LEGAL_TEXTS: Record<LegalDocument, LegalText> = {
  terms: {
    title: 'Termos de Uso',
    sections: [
      {
        heading: 'Para que serve',
        text: 'O Zelar organiza o cuidado de uma pessoa: remédios, rotinas, turnos, recados e relatórios, divididos entre a família e os cuidadores.',
      },
      {
        heading: 'O que ele não faz',
        text: 'O Zelar não dá diagnóstico, não receita e não substitui médico, enfermeiro ou farmacêutico. O assistente usa Inteligência Artificial e pode errar: confira a receita antes de dar um remédio.',
      },
      {
        heading: 'Emergência',
        text: 'O botão Emergência avisa a equipe do cuidado, mas não chama o socorro. Em risco de vida, ligue para o SAMU, no 192.',
      },
      {
        heading: 'Sua conta',
        text: 'Use seus próprios dados e não divida a senha. O que é registrado com a sua conta fica no seu nome.',
      },
      {
        heading: 'Quem cadastra e quem convida',
        text: 'Só cadastre alguém se você puder consentir por essa pessoa ou se ela mesma consentir. Quem organiza o cuidado escolhe quem entra e pode tirar o acesso a qualquer momento.',
      },
      {
        heading: 'Uso correto',
        text: 'Registre o que aconteceu de verdade e use as informações só para cuidar. Não divulgue dados da pessoa cuidada fora da equipe sem autorização.',
      },
    ],
  },
  privacy: {
    title: 'Política de Privacidade',
    sections: [
      {
        heading: 'O que guardamos',
        text: 'De você: nome, e-mail, celular e senha embaralhada, que ninguém consegue ler. Da pessoa cuidada: ficha, dados de saúde, remédios, rotinas, registros do dia, contatos, conversas com o assistente e, se for autorizado, fotos.',
      },
      {
        heading: 'Para que usamos',
        text: 'Para organizar o cuidado, avisar a equipe e gerar os relatórios que você pedir. Dados de saúde são sensíveis pela LGPD (Lei nº 13.709/2018) e só são registrados com consentimento, dado no cadastro do paciente. Não vendemos dados nem mostramos anúncios.',
      },
      {
        heading: 'Quem vê',
        text: 'Quem participa do cuidado daquele paciente, conforme o papel de cada um. Quem recebe um convite vê como a pessoa cuidada é chamada e quem convidou. Quem recebe o link de um relatório também vê aquele relatório enquanto o link valer, por até 7 dias.',
      },
      {
        heading: 'Inteligência Artificial',
        text: 'Se você autorizar, as mensagens e os dados do cuidado necessários para responder são enviados ao Claude, da empresa Anthropic, que os processa fora do Brasil. Sem essa autorização, o assistente, o ditado por voz e os textos feitos por IA ficam desligados, e o resto funciona.',
      },
      {
        heading: 'Voz',
        text: 'O que você fala para o assistente vira texto no nosso servidor, e o áudio não é guardado. O recado de voz da passagem de turno fica guardado para a equipe ouvir.',
      },
      {
        heading: 'Seus direitos',
        text: 'Quem organiza o cuidado pode ver e corrigir os dados, baixar os dados em um arquivo (sem as fotos e os áudios), mudar as autorizações de IA e de fotos e excluir o paciente, em Ficha, Privacidade e dados. Desmarcar Fotos apaga as fotos já enviadas.',
      },
      {
        heading: 'Por quanto tempo',
        text: 'Enquanto o paciente estiver cadastrado. Ao pedir a exclusão, há 7 dias para desistir. Depois tudo é apagado, e as cópias de segurança somem em até 30 dias. A exclusão da sua conta ainda não está disponível no app.',
      },
      {
        heading: 'Segurança',
        text: 'A conexão é criptografada, o acesso é conferido a cada pedido e você pode ligar a verificação em duas etapas. As mudanças ficam registradas com o autor e a hora.',
      },
    ],
  },
}
