import type { InboxItem } from '../../../api/inbox.ts'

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

// Tocar no corpo leva a algum lugar.
export const opensSomething = (item: InboxItem) =>
  hasDetail(item) ||
  item.kind === 'emergency' ||
  item.link !== '/caixa-de-entrada'
