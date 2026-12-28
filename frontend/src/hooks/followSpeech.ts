const TICK_MS = 100
const PAUSE_MS = 600
const MIN_PART_MS = 4000
// O volume da voz: acima do ruído de fundo e de uma fração do mais alto do trecho.
const MIN_VOICE = 0.01
const VOICE_RATIO = 0.2
// Abaixo disto, ou perto do ruído do lugar, não houve fala, nem baixinha.
const SILENCE = 0.003
const QUIET_RATIO = 2
const VOICE_NOISE_RATIO = 3
const MIN_VOICE_TICKS = 3

export type Speech = ReturnType<typeof followSpeech>

function startPart(stream: MediaStream) {
  const recorder = new MediaRecorder(stream)
  const chunks: Blob[] = []
  recorder.ondataavailable = (event) => chunks.push(event.data)
  const startedAt = Date.now()
  const audio = new Promise<[Blob, number]>((resolve) => {
    recorder.onstop = () =>
      resolve([
        new Blob(chunks, { type: recorder.mimeType }),
        Math.ceil((Date.now() - startedAt) / 1000),
      ])
  })
  recorder.start()
  return { recorder, audio, startedAt, loudest: 0, voiceAt: 0, voiceTicks: 0 }
}

// Transcreve por trechos, a cada pausa, enquanto a pessoa ainda fala. Um por vez:
// com o servidor ocupado, o trecho só fica maior.
export function followSpeech(
  stream: MediaStream,
  transcribe: (audio: Blob, seconds: number) => Promise<string>,
  onText: (text: string) => void,
) {
  const context = new AudioContext()
  // No iPhone, pode nascer suspenso.
  void context.resume()
  const analyser = context.createAnalyser()
  context.createMediaStreamSource(stream).connect(analyser)
  const samples = new Float32Array(analyser.fftSize)

  let part = startPart(stream)
  let text = ''
  let failed = false
  let measured = true
  let noise = Infinity
  let pending: Promise<void> | null = null

  async function hear({ recorder, audio }: typeof part) {
    if (recorder.state === 'recording') recorder.stop()
    try {
      const heard = await transcribe(...(await audio))
      text = `${text} ${heard}`.trim()
      onText(text)
    } catch {
      failed = true
    }
  }

  const timer = setInterval(() => {
    analyser.getFloatTimeDomainData(samples)
    const level = Math.sqrt(
      samples.reduce((sum, sample) => sum + sample * sample, 0) /
        samples.length,
    )
    const now = Date.now()
    part.loudest = Math.max(part.loudest, level)
    if (level > 0) noise = Math.min(noise, level)
    if (
      level >
      Math.max(MIN_VOICE, part.loudest * VOICE_RATIO, noise * VOICE_NOISE_RATIO)
    ) {
      part.voiceAt = now
      part.voiceTicks++
    }
    const paused = part.voiceAt > 0 && now - part.voiceAt >= PAUSE_MS
    if (pending || failed || !paused || now - part.startedAt < MIN_PART_MS)
      return
    const spoken = part
    // O próximo começa antes de este parar, para nenhuma palavra cair no meio.
    part = startPart(stream)
    pending = hear(spoken).finally(() => {
      pending = null
    })
  }, TICK_MS)

  return {
    stop() {
      clearInterval(timer)
      measured = context.state === 'running'
      void context.close()
    },
    // Vazio se algum trecho falhou ou se o fim deixou dúvida: aí vale a gravação
    // inteira. Sozinhos, um ruído ou um sussurro viram palavras inventadas.
    async finish() {
      await pending
      const quiet = Math.max(SILENCE, noise * QUIET_RATIO)
      const silent = measured && part.loudest < quiet
      if (!failed && !silent) {
        if (!measured || part.voiceTicks < MIN_VOICE_TICKS) return ''
        await hear(part)
      }
      return failed ? '' : text
    },
  }
}
