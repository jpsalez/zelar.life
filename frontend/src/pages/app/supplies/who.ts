// "Você" ou o primeiro nome de quem pediu, assumiu ou concluiu.
export const whoOf = (
  { id, name }: { id: string; name: string },
  userId: string,
) => (id === userId ? 'Você' : name.split(' ')[0])
