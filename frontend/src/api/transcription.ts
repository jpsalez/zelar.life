// Simulado até o back-end existir: a assinatura é a da API real, que recebe o
// áudio e devolve o texto. O áudio não é guardado.
export async function transcribeAudio(_audio: Blob): Promise<string> {
  await new Promise((resolve) => setTimeout(resolve, 1000))
  return 'Não quis comer e pediu para deitar.'
}
