import { nativeApp } from './nativeApp.ts'

// Entrega um arquivo já baixado, sem abrir endereço com credencial.
export async function saveFile(blob: Blob, name: string) {
  if (nativeApp) {
    const data = await toBase64(blob)
    await nativeApp.nativePromise('Files', 'save', {
      name,
      type: blob.type,
      data,
    })
    return
  }
  const link = document.createElement('a')
  link.href = URL.createObjectURL(blob)
  link.download = name
  link.click()
  URL.revokeObjectURL(link.href)
}

function toBase64(blob: Blob) {
  return new Promise<string>((resolve, reject) => {
    const reader = new FileReader()
    reader.onload = () => resolve((reader.result as string).split(',')[1])
    reader.onerror = () => reject(reader.error)
    reader.readAsDataURL(blob)
  })
}
