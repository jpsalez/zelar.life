import type { InboxItem } from '../../../api/inbox.ts'
import { SCREENS } from '../navigation.ts'

// Um grupo só fica fechado quando tocar nele leva a uma tela onde se vê cada um;
// o que tem botão ou só se abre aqui aparece um a um.
export const openGroups = (items: InboxItem[]) =>
  items.flatMap((item) => {
    const onlyHere = item.children?.some(
      ({ link, actions }) =>
        link === '/caixa-de-entrada' ||
        actions.some((action) => action !== 'view'),
    )
    return onlyHere ? (item.children ?? []) : [item]
  })

const WITH_DETAIL = ['question', 'question_answered', 'private_note']

export const hasDetail = ({ kind }: InboxItem) => WITH_DETAIL.includes(kind)

// Há mais do que a linha mostra: a dúvida, o relato ou as outras ações.
export const needsDetail = (item: InboxItem) =>
  hasDetail(item) || item.actions.length > (item.kind === 'emergency' ? 0 : 1)

// Para onde o aviso leva; a emergência se resolve em Tarefas.
export const destinationOf = ({ kind, link }: InboxItem) =>
  kind === 'emergency' ? SCREENS.tasks.to : link

// O assunto do aviso de dose é a tarefa: "item|AAAA-MM-DD|HH:mm". Os outros
// assuntos não têm data.
export const doseDateOf = ({ subjectId }: InboxItem): string | undefined =>
  subjectId.split('|')[1]

// Tocar no corpo leva a algum lugar.
export const opensSomething = (item: InboxItem) =>
  hasDetail(item) ||
  item.kind === 'emergency' ||
  item.link !== '/caixa-de-entrada'
