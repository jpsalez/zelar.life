// O app Android mostra o site numa janela própria e põe aqui a ponte com o
// aparelho (`mobile/`). No navegador ela não existe.
type NativeBridge = {
  nativePromise: (
    plugin: string,
    method: string,
    options: Record<string, unknown>,
  ) => Promise<unknown>
}

export const nativeApp = (window as { Capacitor?: NativeBridge }).Capacitor
