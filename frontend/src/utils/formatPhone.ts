export function formatPhone(value: string) {
  const digits = value.replace(/\D/g, '').slice(0, 11)
  const areaCode = digits.slice(0, 2)
  const number = digits.slice(2)

  if (!number) return digits && `(${areaCode}`

  const splitAt = number.length > 8 ? 5 : 4
  if (number.length <= splitAt) return `(${areaCode}) ${number}`

  return `(${areaCode}) ${number.slice(0, splitAt)}-${number.slice(splitAt)}`
}
