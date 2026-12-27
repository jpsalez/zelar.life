import InlineNotice from '../../../components/InlineNotice.tsx'
import Sheet from '../../../components/Sheet.tsx'
import {
  type RecordContentProps,
  useRecordContent,
} from './useRecordContent.tsx'

type RecordSheetProps = RecordContentProps & { choosingType: boolean }

export default function RecordSheet({
  choosingType,
  ...contentProps
}: RecordSheetProps) {
  const { selection, onClose } = contentProps
  const { eyebrow, title, content } = useRecordContent(contentProps)

  return (
    <Sheet
      open={selection !== null || choosingType}
      eyebrow={eyebrow}
      title={title}
      onClose={onClose}
    >
      <InlineNotice message={selection?.notice ?? ''} />
      {content}
    </Sheet>
  )
}
