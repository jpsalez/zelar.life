// "Carla Souza" vira "CS".
export const initials = (name: string) =>
  name
    .split(' ')
    .filter((_, index, words) => index === 0 || index === words.length - 1)
    .map((word) => word[0])
    .join('')

// Inicial do nome sem o tratamento: "Dona Maria" vira "M".
export const initial = (name: string) => name.split(' ').at(-1)?.[0] ?? ''
