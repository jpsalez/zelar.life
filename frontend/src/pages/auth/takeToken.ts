// O link do e-mail traz o código depois do "#", que não vai ao servidor nem ao
// histórico de quem hospeda: é lido uma vez e sai do endereço.
export function takeToken() {
  const token = new URLSearchParams(location.hash.slice(1)).get('token') ?? ''
  history.replaceState(history.state, '', location.pathname)
  return token
}
