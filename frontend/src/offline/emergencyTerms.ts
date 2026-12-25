// Espelho de backend/src/Zelar.Api/Modules/Emergency/EmergencyTerms.cs: o que mudar lá muda aqui.
const TERMS = [
  ...['queda', 'quedas', 'caí', 'caiu', 'caíram', 'caímos'],
  ...['falta de ar', 'falta do ar', 'falta ar', 'faltando ar', 'sem ar'],
  ...['não respira', 'não respirava', 'não está respirando'],
  ...['não tá respirando', 'não consegue respirar'],
  ...['não está conseguindo respirar', 'não tá conseguindo respirar'],
  ...['sem respirar', 'parou de respirar'],
  ...['desmaio', 'desmaia', 'desmaiei', 'desmaiou', 'desmaiamos'],
  ...['desmaiaram', 'desmaiando', 'desmaiada', 'desmaiado'],
]

// As palavras do texto, em minúsculas, sem acentos nem pontuação.
const wordsOf = (text: string) =>
  text
    .normalize('NFD')
    .replace(/\p{Mn}/gu, '')
    .toLowerCase()
    .split(/[^\p{L}\p{N}]+/u)
    .filter(Boolean)
    .join(' ')

const PHRASES = TERMS.map((term) => ` ${wordsOf(term)} `)

// "Dor no peito", com até duas palavras entre "dor" e "peito", ou até quatro
// antes de "no peito", "do peito".
const CHEST_PAIN =
  / dor(es)?(( [^ ]+){0,2}|( [^ ]+){0,4} (no|do|de)( seu| meu)?) peitos? /

// Regra fixa, sem IA (contrato 7.1): vale a palavra inteira. Só é usada sem
// internet; com ela, quem dispara é o servidor ao receber a mensagem.
export function isEmergencyText(text: string) {
  // "ñ" perde o til: ele e "n" são o "não" de quem escreve com pressa.
  const words = ` ${wordsOf(text)} `.replaceAll(' n ', ' nao ')
  return (
    PHRASES.some((phrase) => words.includes(phrase)) || CHEST_PAIN.test(words)
  )
}
